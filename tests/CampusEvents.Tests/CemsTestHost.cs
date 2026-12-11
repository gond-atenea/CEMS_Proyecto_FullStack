using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

/// <summary>One captured log entry from the restricted test sink.</summary>
public sealed record CapturedLog(string Category, LogLevel Level, string Message);

/// <summary>
/// Restricted, in-memory diagnostic sink for Lesson 9 evidence tests. Nothing is written to disk.
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
	public ConcurrentQueue<CapturedLog> Entries { get; } = new();

	public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, this);

	public void Dispose()
	{
	}

	public IReadOnlyList<CapturedLog> HttpLogs() => Entries
		.Where(entry => entry.Category == "Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware")
		.ToList();

	public IReadOnlyList<CapturedLog> SecurityEvents() => Entries
		.Where(entry => entry.Message.StartsWith("Security action ", StringComparison.Ordinal))
		.ToList();

	public string AllText() => string.Join("\n", Entries.Select(entry => entry.Message));

	private sealed class CapturingLogger : ILogger
	{
		private readonly string _category;
		private readonly CapturingLoggerProvider _owner;

		public CapturingLogger(string category, CapturingLoggerProvider owner)
		{
			_category = category;
			_owner = owner;
		}

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter)
		{
			if (!IsEnabled(logLevel))
			{
				return;
			}

			// Exception text is deliberately NOT captured with the message: the tests check what the
			// structured message itself would disclose.
			_owner.Entries.Enqueue(new CapturedLog(_category, logLevel, formatter(state, null)));
		}
	}
}

/// <summary>Shared host and browser helpers for the Lesson 9 regression tests.</summary>
public static class CemsTestHost
{
	public const string Password = "CampusTestPassword1!";

	public static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("CemsFixedUtcMinus4", TimeSpan.FromHours(-4),
			"CEMS fixed UTC-04 test zone", "CEMS fixed UTC-04 test zone"));
		return clock;
	}

	public static WebApplicationFactory<Program> Create(
		IsolatedSqlServerDatabase database,
		TimeProvider clock,
		CapturingLoggerProvider? logs = null,
		Action<IServiceCollection>? configureServices = null)
	{
		return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			// Non-Development: the production exception handler, HSTS and secure cookies are active.
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
			builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware", "Information");

			string solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
			builder.UseContentRoot(Path.Combine(solutionRoot, "src", "CampusEvents"));
			builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["ConnectionStrings:DefaultConnection"] = database.ConnectionString
			}));

			if (logs is not null)
			{
				builder.ConfigureLogging(logging =>
				{
					logging.AddProvider(logs);
					// Provider-specific rule: wins over "Microsoft.AspNetCore": "Warning" for this sink only.
					logging.AddFilter<CapturingLoggerProvider>(null, LogLevel.Information);
				});
			}

			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
				services.RemoveAll<ApplicationDbContext>();
				services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(database.ConnectionString));
				services.RemoveAll<TimeProvider>();
				services.AddSingleton(clock);

				// Test-only controllers (controlled fault, Organizer probe) live in the TEST assembly only.
				services.AddControllersWithViews().AddApplicationPart(typeof(TestOnlyFaultController).Assembly);

				configureServices?.Invoke(services);
			});
		});
	}

	public static HttpClient Browser(WebApplicationFactory<Program> host)
	{
		return host.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			HandleCookies = true,
			BaseAddress = new Uri("https://localhost")
		});
	}

	public static Uri Location(HttpResponseMessage response)
	{
		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		var raw = Assert.IsType<Uri>(response.Headers.Location);
		return raw.IsAbsoluteUri ? raw : new Uri(new Uri("https://localhost"), raw);
	}

	public static async Task<string> FormTokenAsync(HttpClient browser, string path)
	{
		var response = await browser.GetAsync(path);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
		Assert.True(match.Success, "Expected the server-rendered antiforgery token.");
		return WebUtility.HtmlDecode(match.Groups[1].Value);
	}

	public static Task<HttpResponseMessage> PostFormAsync(HttpClient browser, string path, Dictionary<string, string> fields)
	{
		return browser.PostAsync(path, new FormUrlEncodedContent(fields));
	}

	public static async Task SignInAsync(HttpClient browser, string email)
	{
		var token = await FormTokenAsync(browser, "/Account/Login");
		var response = await PostFormAsync(browser, "/Account/Login", new Dictionary<string, string>
		{
			["Email"] = email,
			["Password"] = Password,
			["__RequestVerificationToken"] = token
		});
		Assert.Equal("/Events", Location(response).AbsolutePath);
	}

	public static async Task<string> CreateUserAsync(WebApplicationFactory<Program> host, string email, params string[] roles)
	{
		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		foreach (var role in roles)
		{
			if (!await roleManager.RoleExistsAsync(role))
			{
				Assert.True((await roleManager.CreateAsync(new IdentityRole(role))).Succeeded);
			}
		}

		var user = new ApplicationUser { UserName = email, Email = email, DisplayName = "Display " + email };
		Assert.True((await users.CreateAsync(user, Password)).Succeeded);
		foreach (var role in roles)
		{
			Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
		}

		return user.Id;
	}

	public static async Task<int> CategoryAsync(IsolatedSqlServerDatabase database, string name = "Academic")
	{
		await using var db = database.CreateContext();
		var category = new Category { Name = name };
		db.Categories.Add(category);
		await db.SaveChangesAsync();
		return category.Id;
	}

	public static async Task<int> EventAsync(IsolatedSqlServerDatabase database, int categoryId, string ownerId,
		string title, EventStatus status, int capacity = 30)
	{
		await using var db = database.CreateContext();
		var item = new Event
		{
			Title = title, Description = "Lesson 9 regression Event", Location = "Library Room 7",
			CategoryId = categoryId, OrganizerId = ownerId, Status = status, Capacity = capacity,
			StartDateTime = new DateTime(2026, 5, 1, 10, 0, 0),
			EndDateTime = new DateTime(2026, 5, 1, 12, 0, 0),
			CreatedAt = new DateTime(2026, 4, 1, 9, 0, 0)
		};
		db.Events.Add(item);
		await db.SaveChangesAsync();
		return item.Id;
	}

	public static async Task<Event> ReadEventAsync(IsolatedSqlServerDatabase database, int id)
	{
		await using var db = database.CreateContext();
		return await db.Events.AsNoTracking().SingleAsync(item => item.Id == id);
	}

	public static Dictionary<string, string> ValidEventFields(int categoryId, string token, string title)
	{
		return new Dictionary<string, string>
		{
			["Title"] = title,
			["Description"] = "Hands-on lab",
			["CategoryId"] = categoryId.ToString(),
			["Location"] = "Engineering Hall",
			["StartDateTime"] = "2026-05-08T10:00",
			["EndDateTime"] = "2026-05-08T12:00",
			["Capacity"] = "40",
			["__RequestVerificationToken"] = token
		};
	}
}
