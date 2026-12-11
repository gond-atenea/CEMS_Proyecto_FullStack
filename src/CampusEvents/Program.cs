using System.Threading.RateLimiting;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Application-time policy (Lesson 9): eligibility uses ONE configured zone, never the server's zone.
// The identifier is validated at startup so a wrong host setting fails fast instead of silently shifting times.
var timeZoneId = builder.Configuration["Application:TimeZoneId"];
if (string.IsNullOrWhiteSpace(timeZoneId))
{
	throw new InvalidOperationException("Configuration value 'Application:TimeZoneId' is required (for example 'America/Puerto_Rico').");
}

TimeZoneInfo applicationZone;
try
{
	applicationZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
}
catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
{
	throw new InvalidOperationException($"Configured application time zone '{timeZoneId}' is not available on this host.", exception);
}

builder.Services.AddSingleton<TimeProvider>(new ApplicationTimeProvider(TimeProvider.System, applicationZone));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
	?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
	options.User.RequireUniqueEmail = true;
	options.Password.RequiredLength = 8;
	options.Password.RequireDigit = true;
	options.Password.RequireLowercase = true;
	options.Password.RequireUppercase = true;
	options.Password.RequireNonAlphanumeric = false;
	options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
	options.LoginPath = "/Account/Login";
	options.AccessDeniedPath = "/Account/AccessDenied";

	// Session cookie policy: script cannot read it, it is not sent on cross-site POSTs,
	// and outside Development it travels only over HTTPS.
	options.Cookie.HttpOnly = true;
	options.Cookie.SameSite = SameSiteMode.Lax;
	options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
		? CookieSecurePolicy.SameAsRequest
		: CookieSecurePolicy.Always;
	options.ExpireTimeSpan = TimeSpan.FromHours(8);
	options.SlidingExpiration = true;
});

// Data Protection keys protect the authentication cookie. If the host provides a protected,
// persistent folder, keep the key ring there so sign-ins survive restarts (see docs/Production-Readiness.md).
var keyRingPath = builder.Configuration["DataProtection:KeyRingPath"];
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("CampusEvents");
if (!string.IsNullOrWhiteSpace(keyRingPath))
{
	dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
}

builder.Services.AddScoped<RegistrationService>();

// Bounded abuse prevention for the two anonymous account forms (lab values; see appsettings.json).
// Options are read when a partition is first created, so test hosts can supply their own budget.
builder.Services.Configure<AccountRateLimitOptions>(builder.Configuration.GetSection(AccountRateLimitOptions.SectionName));
builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

	options.AddPolicy(AccountRateLimitOptions.PolicyName, context =>
	{
		var limits = context.RequestServices.GetRequiredService<IOptions<AccountRateLimitOptions>>().Value;

		// Path gives Login and account creation separate budgets. The remote address comes from the
		// connection, never from a client-supplied X-Forwarded-For header.
		var partitionKey = $"{context.Request.Path.Value?.ToLowerInvariant()}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

		return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
		{
			PermitLimit = limits.PermitLimit,
			Window = TimeSpan.FromSeconds(limits.WindowSeconds),
			QueueLimit = 0,
			AutoReplenishment = true
		});
	});

	options.OnRejected = async (context, cancellationToken) =>
	{
		context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
		if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
		{
			context.HttpContext.Response.Headers.RetryAfter =
				Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
		}

		await context.HttpContext.Response.WriteAsync("Too many attempts. Please try again later.", cancellationToken);
	};
});

// Metadata-only HTTP logging: an explicit allowlist. No query string, headers, cookies or bodies.
builder.Services.AddHttpLogging(options =>
{
	options.LoggingFields =
		HttpLoggingFields.RequestMethod |
		HttpLoggingFields.RequestPath |
		HttpLoggingFields.ResponseStatusCode |
		HttpLoggingFields.Duration;
	options.CombineLogs = true;
});

var app = builder.Build();

// Before the exception handler so it records the FINAL status of handled faults (500) and refusals (429).
app.UseHttpLogging();

if (!app.Environment.IsDevelopment())
{
	app.UseExceptionHandler("/Home/Error");
	app.UseHsts();
}

app.UseHttpsRedirection();

// Conservative browser security headers that do not interfere with server-rendered Razor forms.
app.Use(async (context, next) =>
{
	context.Response.Headers.XContentTypeOptions = "nosniff";
	context.Response.Headers.XFrameOptions = "DENY";
	context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
	await next();
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();

if (!app.Environment.IsDevelopment())
{
	// Production Administrator bootstrap: runs only while the operator has set Bootstrap__AdministratorEmail.
	var bootstrapEmail = app.Configuration[ProductionBootstrap.SettingName];
	if (!string.IsNullOrWhiteSpace(bootstrapEmail))
	{
		using var bootstrapScope = app.Services.CreateScope();
		await ProductionBootstrap.RunAsync(bootstrapScope.ServiceProvider, bootstrapEmail,
			app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("CampusEvents.Bootstrap"));
	}
}

if (app.Environment.IsDevelopment())
{
	using var scope = app.Services.CreateScope();
	var services = scope.ServiceProvider;
	var context = services.GetRequiredService<ApplicationDbContext>();
	await DbInitializer.SeedAsync(context, services.GetRequiredService<TimeProvider>());
	await IdentitySeedData.SeedAsync(services, builder.Configuration);
}

app.Run();

// Allows the existing integration-test project to host the real application.
public partial class Program { }
