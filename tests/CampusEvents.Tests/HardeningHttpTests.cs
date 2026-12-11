using System.Net;
using System.Reflection;
using CampusEvents.Controllers;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CampusEvents.Tests.CemsTestHost;

namespace CampusEvents.Tests;

/// <summary>
/// Lesson 9 hardening regression: safe unexpected-error response, account-form rate limiting,
/// metadata-only HTTP logging, bounded security events and session/browser headers.
/// </summary>
public class HardeningHttpTests
{
	// ---------------------------------------------------------------------
	// NFR-SEC-005 / AC-009 — generic unexpected-error response
	// ---------------------------------------------------------------------

	[Theory]
	[InlineData("GET")]
	[InlineData("POST")]
	public async Task UnexpectedFault_NonDevelopment_ReturnsGeneric500WithoutDetails(string method)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());
		using var browser = Browser(host);

		var request = new HttpRequestMessage(new HttpMethod(method), "/__test-only/fault");
		if (method == "POST")
		{
			request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["probe"] = "value" });
		}

		var response = await browser.SendAsync(request);
		var html = await response.Content.ReadAsStringAsync();

		Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
		Assert.Contains("Something went wrong", html);
		Assert.Contains("Return to Events", html);
		Assert.Contains("Reference:", html);
		Assert.DoesNotContain("L9-FAULT-DETAIL", html);
		Assert.DoesNotContain("secret-sql", html);
		Assert.DoesNotContain("NotARealPassword9", html);
		Assert.DoesNotContain("InvalidOperationException", html);
		Assert.DoesNotContain("TestOnlyFaultController", html);
		Assert.True(response.Headers.CacheControl?.NoStore ?? false, "The error response must not be cached.");
	}

	[Fact]
	public async Task ErrorRoute_DirectRequest_IsGeneric500()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());
		using var browser = Browser(host);

		var response = await browser.GetAsync("/Home/Error");

		Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
		Assert.Contains("We could not complete your request.", await response.Content.ReadAsStringAsync());
	}

	[Fact]
	public async Task ExpectedRefusals_KeepTheirEstablishedResponses()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());
		await CreateUserAsync(host, "participant@example.test");
		using var browser = Browser(host);

		// Missing resource → 404 (not 500).
		Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Events/Details/999999")).StatusCode);

		// Invalid page size → 400 (not 500).
		Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync("/Events?pageSize=7")).StatusCode);

		// Insufficient role → Access Denied redirect (not 500).
		await SignInAsync(browser, "participant@example.test");
		var denied = await browser.GetAsync("/Admin");
		Assert.Equal("/Account/AccessDenied", Location(denied).AbsolutePath);

		// Field validation → 200 with the form and messages.
		var token = await FormTokenAsync(browser, "/Events");
		var invalidLogin = await PostFormAsync(browser, "/Account/Login", new Dictionary<string, string>
		{
			["Email"] = string.Empty,
			["Password"] = string.Empty,
			["__RequestVerificationToken"] = token
		});
		Assert.Equal(HttpStatusCode.OK, invalidLogin.StatusCode);
	}

	// ---------------------------------------------------------------------
	// OPS-ACCOUNT — account-form request budget (HTTP 429)
	// ---------------------------------------------------------------------

	[Fact]
	public async Task AccountPosts_RateLimit_AllowRefuseAndRecover()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock(), configureServices: services =>
			services.Configure<AccountRateLimitOptions>(options =>
			{
				options.PermitLimit = 2;      // Test-specific budget …
				options.WindowSeconds = 2;    // … and a short window instead of long sleeps.
			}));
		await CreateUserAsync(host, "known@example.test");
		using var browser = Browser(host);
		var token = await FormTokenAsync(browser, "/Account/Login");

		Dictionary<string, string> BadLogin() => new()
		{
			["Email"] = "known@example.test",
			["Password"] = "WrongPassword1",
			["__RequestVerificationToken"] = token
		};

		// Stage 1 — allowed requests receive the normal Identity response.
		for (var attempt = 0; attempt < 2; attempt++)
		{
			var allowed = await PostFormAsync(browser, "/Account/Login", BadLogin());
			Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
			Assert.Contains("Invalid login attempt.", await allowed.Content.ReadAsStringAsync());
		}

		// Stage 2 — budget exhausted: 429, safe message, retry metadata.
		var refused = await PostFormAsync(browser, "/Account/Login", BadLogin());
		Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
		Assert.Equal("Too many attempts. Please try again later.", await refused.Content.ReadAsStringAsync());
		Assert.True(refused.Headers.Contains("Retry-After"), "Expected Retry-After guidance.");

		// Stage 3 — account creation has its own path budget; exhaust it, then a valid create is refused.
		var registerToken = await FormTokenAsync(browser, "/Account/Register");
		Dictionary<string, string> Registration(string email, string confirm) => new()
		{
			["DisplayName"] = "Rate Limited Student",
			["Email"] = email,
			["Password"] = Password,
			["ConfirmPassword"] = confirm,
			["__RequestVerificationToken"] = registerToken
		};
		for (var attempt = 0; attempt < 2; attempt++)
		{
			var invalid = await PostFormAsync(browser, "/Account/Register", Registration("bad@example.test", "Mismatch1"));
			Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
		}

		var rejectedCreate = await PostFormAsync(browser, "/Account/Register",
			Registration("blocked@example.test", Password));
		Assert.Equal(HttpStatusCode.TooManyRequests, rejectedCreate.StatusCode);
		await using (var check = database.CreateContext())
		{
			Assert.False(await check.Users.AnyAsync(user => user.Email == "blocked@example.test"));
			Assert.False(await check.Users.AnyAsync(user => user.Email == "bad@example.test"));
		}

		// Stage 4 — after the window replenishes, normal behavior returns.
		await Task.Delay(TimeSpan.FromSeconds(2.5));
		var recoveredCreate = await PostFormAsync(browser, "/Account/Register",
			Registration("recovered@example.test", Password));
		Assert.Equal("/Events", Location(recoveredCreate).AbsolutePath);
		var recoveredLogin = await PostFormAsync(browser, "/Account/Login", new Dictionary<string, string>
		{
			["Email"] = "known@example.test",
			["Password"] = Password,
			["__RequestVerificationToken"] = token
		});
		Assert.Equal("/Events", Location(recoveredLogin).AbsolutePath);
		await using var verify = database.CreateContext();
		Assert.True(await verify.Users.AnyAsync(user => user.Email == "recovered@example.test"));
	}

	[Fact]
	public void RateLimitPolicy_AppliesOnlyToAccountFormPosts()
	{
		static string? Policy(MethodInfo method) => method.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName;

		var loginPost = typeof(AccountController).GetMethod(nameof(AccountController.Login), new[] { typeof(LoginViewModel) })!;
		var registerPost = typeof(AccountController).GetMethod(nameof(AccountController.Register), new[] { typeof(RegisterViewModel) })!;
		var loginGet = typeof(AccountController).GetMethod(nameof(AccountController.Login), new[] { typeof(string) })!;
		var registerGet = typeof(AccountController).GetMethod(nameof(AccountController.Register), Type.EmptyTypes)!;
		var eventRegistration = typeof(RegistrationsController).GetMethod(nameof(RegistrationsController.Register))!;

		Assert.Equal(AccountRateLimitOptions.PolicyName, Policy(loginPost));
		Assert.Equal(AccountRateLimitOptions.PolicyName, Policy(registerPost));
		Assert.Null(Policy(loginGet));
		Assert.Null(Policy(registerGet));
		Assert.Null(Policy(eventRegistration)); // Event registration is a different threat and contract.
		Assert.Null(typeof(RegistrationsController).GetCustomAttribute<EnableRateLimitingAttribute>());
	}

	[Fact]
	public async Task FailedLogin_IsGeneric_AndDoesNotEnumerateAccounts()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var logs = new CapturingLoggerProvider();
		using var host = Create(database, FixedClock(), logs);
		await CreateUserAsync(host, "real@example.test");
		using var browser = Browser(host);
		var token = await FormTokenAsync(browser, "/Account/Login");

		async Task<string> Attempt(string email)
		{
			var response = await PostFormAsync(browser, "/Account/Login", new Dictionary<string, string>
			{
				["Email"] = email,
				["Password"] = "WrongPassword1",
				["__RequestVerificationToken"] = token
			});
			Assert.Equal(HttpStatusCode.OK, response.StatusCode);
			return await response.Content.ReadAsStringAsync();
		}

		var existing = await Attempt("real@example.test");
		var unknown = await Attempt("nobody@example.test");
		Assert.Contains("Invalid login attempt.", existing);
		Assert.Contains("Invalid login attempt.", unknown);

		var events = logs.SecurityEvents().Where(entry => entry.Message.Contains("LoginFailed")).ToList();
		Assert.Equal(2, events.Count);
		Assert.All(events, entry =>
		{
			Assert.DoesNotContain("real@example.test", entry.Message);
			Assert.DoesNotContain("nobody@example.test", entry.Message);
			Assert.DoesNotContain("WrongPassword1", entry.Message);
		});
	}

	// ---------------------------------------------------------------------
	// OPS-HTTP-LOG — metadata-only HTTP logging for 200 / 429 / 500
	// ---------------------------------------------------------------------

	[Fact]
	public async Task HttpLogging_RecordsMetadataOnly_ForNormal429And500()
	{
		const string SecretPassword = "Sup3rSecretPassword9";
		const string SecretQuery = "QuerySecretValueL9";
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var logs = new CapturingLoggerProvider();
		using var host = Create(database, FixedClock(), logs, services =>
			services.Configure<AccountRateLimitOptions>(options =>
			{
				options.PermitLimit = 1;
				options.WindowSeconds = 60;
			}));
		var participantId = await CreateUserAsync(host, "roster.person@example.test");
		using var browser = Browser(host);

		// (1) normal public GET with a sensitive-looking query value
		var normal = await browser.GetAsync($"/Events?search={SecretQuery}");
		Assert.Equal(HttpStatusCode.OK, normal.StatusCode);

		// (2) rate-limited account POST carrying a valid antiforgery token and a fictional password
		var token = await FormTokenAsync(browser, "/Account/Login");
		var fields = new Dictionary<string, string>
		{
			["Email"] = "roster.person@example.test",
			["Password"] = SecretPassword,
			["__RequestVerificationToken"] = token
		};
		Assert.Equal(HttpStatusCode.OK, (await PostFormAsync(browser, "/Account/Login", fields)).StatusCode);
		Assert.Equal(HttpStatusCode.TooManyRequests, (await PostFormAsync(browser, "/Account/Login", fields)).StatusCode);

		// (3) controlled unexpected fault handled as 500
		Assert.Equal(HttpStatusCode.InternalServerError, (await browser.GetAsync("/__test-only/fault")).StatusCode);

		var httpLogs = logs.HttpLogs();
		Assert.NotEmpty(httpLogs); // A missing entry is NOT proof of redaction.
		var text = string.Join("\n", httpLogs.Select(entry => entry.Message));

		Assert.Contains(httpLogs, entry => entry.Message.Contains("Path: /Events") && entry.Message.Contains("StatusCode: 200"));
		Assert.Contains(httpLogs, entry => entry.Message.Contains("Method: POST") && entry.Message.Contains("Path: /Account/Login")
			&& entry.Message.Contains("StatusCode: 429"));
		Assert.Contains(httpLogs, entry => entry.Message.Contains("Path: /__test-only/fault") && entry.Message.Contains("StatusCode: 500"));
		Assert.Contains("Duration:", text);

		Assert.DoesNotContain(SecretPassword, text);
		Assert.DoesNotContain(SecretQuery, text);
		Assert.DoesNotContain(token, text);
		Assert.DoesNotContain("roster.person@example.test", text);
		Assert.DoesNotContain(participantId, text);
		Assert.DoesNotContain(".AspNetCore.", text);       // cookie names/values
		Assert.DoesNotContain("Cookie", text);
		Assert.DoesNotContain("__RequestVerificationToken", text);
		Assert.DoesNotContain("L9-FAULT-DETAIL", text);
		Assert.DoesNotContain("Server=", text);
	}

	// ---------------------------------------------------------------------
	// OPS-DATA — bounded security events and negative disclosure
	// ---------------------------------------------------------------------

	[Fact]
	public async Task SecurityEvents_RoleGrantAndForeignRoster_AreBoundedAndRedacted()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var logs = new CapturingLoggerProvider();
		using var host = Create(database, FixedClock(), logs);
		var adminId = await CreateUserAsync(host, "admin@example.test", RoleNames.Administrator);
		var ownerId = await CreateUserAsync(host, "owner@example.test", RoleNames.Organizer);
		var foreignId = await CreateUserAsync(host, "foreign@example.test", RoleNames.Organizer);
		var targetId = await CreateUserAsync(host, "target.person@example.test");
		var categoryId = await CategoryAsync(database);
		var eventId = await EventAsync(database, categoryId, ownerId, "Roster Event", EventStatus.Published);
		await using (var setup = database.CreateContext())
		{
			setup.Registrations.Add(new Registration { UserId = targetId, EventId = eventId,
				CreatedAt = new DateTime(2026, 4, 10, 9, 0, 0) });
			await setup.SaveChangesAsync();
		}

		// (a) ordinary foreign Organizer requests another owner's roster → 404, no roster data.
		using (var foreign = Browser(host))
		{
			await SignInAsync(foreign, "foreign@example.test");
			var denied = await foreign.GetAsync($"/Events/Registrations/{eventId}");
			Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
			var html = await denied.Content.ReadAsStringAsync();
			Assert.DoesNotContain("target.person@example.test", html);
		}

		// (b) Administrator grants Organizer membership (successful and refused attempts logged separately).
		using (var admin = Browser(host))
		{
			await SignInAsync(admin, "admin@example.test");
			var token = await FormTokenAsync(admin, "/AdminUsers");
			var fields = new Dictionary<string, string>
			{
				["__RequestVerificationToken"] = token,
				["ActorId"] = "forged-actor-id" // An untrusted body value must never become the actor.
			};
			Assert.Equal("/AdminUsers", Location(await PostFormAsync(admin, $"/AdminUsers/GrantOrganizer/{targetId}", fields)).AbsolutePath);
			Assert.Equal("/AdminUsers", Location(await PostFormAsync(admin, $"/AdminUsers/GrantOrganizer/{targetId}", fields)).AbsolutePath);
		}

		// (c) controlled unexpected fault.
		using (var anonymous = Browser(host))
		{
			Assert.Equal(HttpStatusCode.InternalServerError, (await anonymous.GetAsync("/__test-only/fault")).StatusCode);
		}

		var events = logs.SecurityEvents();
		Assert.Contains(events, entry => entry.Message.Contains($"Security action RosterRead by {foreignId} on Event/{eventId}: DeniedOrMissing"));
		Assert.Contains(events, entry => entry.Message.Contains($"Security action OrganizerGrant by {adminId} on User/{targetId}: Succeeded"));
		Assert.Contains(events, entry => entry.Message.Contains($"Security action OrganizerGrant by {adminId} on User/{targetId}: RefusedAlreadyOrganizer"));
		Assert.Single(events, entry => entry.Message.Contains("OrganizerGrant") && entry.Message.Contains(": Succeeded"));
		Assert.DoesNotContain(events, entry => entry.Message.Contains("forged-actor-id"));

		var securityText = string.Join("\n", events.Select(entry => entry.Message));
		Assert.Contains("trace ", securityText);
		Assert.DoesNotContain("target.person@example.test", securityText);
		Assert.DoesNotContain("Display target.person", securityText);
		Assert.DoesNotContain(Password, securityText);
		Assert.DoesNotContain("Server=", securityText);
		Assert.DoesNotContain("L9-FAULT-DETAIL", securityText);
	}

	[Fact]
	public async Task DualRoleForeignRosterRead_IsAllowedAndAudited()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var logs = new CapturingLoggerProvider();
		using var host = Create(database, FixedClock(), logs);
		var ownerId = await CreateUserAsync(host, "owner@example.test", RoleNames.Organizer);
		var dualId = await CreateUserAsync(host, "dual@example.test", RoleNames.Organizer, RoleNames.Administrator);
		var categoryId = await CategoryAsync(database);
		var eventId = await EventAsync(database, categoryId, ownerId, "Audited Roster", EventStatus.Published);

		using var dual = Browser(host);
		await SignInAsync(dual, "dual@example.test");
		Assert.Equal(HttpStatusCode.OK, (await dual.GetAsync($"/Events/Registrations/{eventId}")).StatusCode);

		Assert.Contains(logs.SecurityEvents(), entry =>
			entry.Message.Contains($"Security action ForeignRosterRead by {dualId} on Event/{eventId}: Succeeded"));
	}

	// ---------------------------------------------------------------------
	// OPS-SECRETS — session cookie and browser headers (non-Development host)
	// ---------------------------------------------------------------------

	[Fact]
	public async Task SessionCookieAndSecurityHeaders_MatchPolicy()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());
		await CreateUserAsync(host, "cookie@example.test");
		using var browser = Browser(host);

		var page = await browser.GetAsync("/Events");
		Assert.Equal("nosniff", string.Join(",", page.Headers.GetValues("X-Content-Type-Options")));
		Assert.Equal("DENY", string.Join(",", page.Headers.GetValues("X-Frame-Options")));
		Assert.True(page.Headers.Contains("Referrer-Policy"));

		var token = await FormTokenAsync(browser, "/Account/Login");
		var login = await PostFormAsync(browser, "/Account/Login", new Dictionary<string, string>
		{
			["Email"] = "cookie@example.test",
			["Password"] = Password,
			["__RequestVerificationToken"] = token
		});
		Assert.Equal("/Events", Location(login).AbsolutePath);
		var authCookie = login.Headers.GetValues("Set-Cookie")
			.Single(cookie => cookie.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal))
			.ToLowerInvariant();
		Assert.Contains("httponly", authCookie);
		Assert.Contains("secure", authCookie);
		Assert.Contains("samesite=lax", authCookie);
	}
}
