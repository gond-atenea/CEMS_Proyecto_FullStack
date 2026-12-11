using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

/// <summary>
/// Lesson 9 application-time policy: eligibility is evaluated in the CONFIGURED application zone,
/// never in the host machine's zone. Security-event timestamps stay in UTC.
/// </summary>
public class ApplicationTimePolicyTests
{
	private static readonly TimeZoneInfo ApplicationZone = TimeZoneInfo.CreateCustomTimeZone(
		"CemsApplicationUtcMinus4", TimeSpan.FromHours(-4), "CEMS application zone", "CEMS application zone");

	// A host deliberately configured to a DIFFERENT zone from the application (UTC+09).
	private static FakeTimeProvider HostClock(DateTimeOffset utcNow)
	{
		var host = new FakeTimeProvider(utcNow);
		host.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("HostUtcPlus9", TimeSpan.FromHours(9),
			"Host UTC+09", "Host UTC+09"));
		return host;
	}

	[Fact]
	public void LocalNow_UsesApplicationZone_NotHostZone()
	{
		var host = HostClock(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		var application = new ApplicationTimeProvider(host, ApplicationZone);

		Assert.Equal(new DateTime(2026, 4, 16, 1, 0, 0), host.GetLocalNow().DateTime);        // what the host would say
		Assert.Equal(new DateTime(2026, 4, 15, 12, 0, 0), application.GetLocalNow().DateTime); // what CEMS uses
		Assert.Equal(host.GetUtcNow(), application.GetUtcNow());                               // UTC is unchanged
	}

	[Fact]
	public void ConfiguredZone_IsValid_AndHasNoDaylightSavingShift()
	{
		// Reads the committed, non-secret application configuration.
		string solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
		var configuration = new ConfigurationBuilder()
			.AddJsonFile(Path.Combine(solutionRoot, "src", "CampusEvents", "appsettings.json"))
			.Build();
		var zoneId = configuration["Application:TimeZoneId"];
		Assert.False(string.IsNullOrWhiteSpace(zoneId));

		var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId!);

		// Policy: Atlantic Standard Time all year (UTC−04, no DST), so a wall-clock time never
		// repeats or disappears. If the approved zone changes, this test must change with it.
		Assert.Equal(TimeSpan.FromHours(-4), zone.GetUtcOffset(new DateTime(2026, 1, 15, 12, 0, 0)));
		Assert.Equal(TimeSpan.FromHours(-4), zone.GetUtcOffset(new DateTime(2026, 7, 15, 12, 0, 0)));
		Assert.Equal(TimeSpan.FromHours(-4), zone.GetUtcOffset(new DateTime(2026, 3, 8, 2, 30, 0)));
		Assert.Equal(TimeSpan.FromHours(-4), zone.GetUtcOffset(new DateTime(2026, 11, 1, 1, 30, 0)));
	}

	[Theory]
	[InlineData(-1, RegistrationAttemptStatus.Success)]     // one minute before start: eligible
	[InlineData(0, RegistrationAttemptStatus.Unavailable)]  // exactly at start: StartDateTime <= now → refused
	[InlineData(1, RegistrationAttemptStatus.Unavailable)]  // one minute after start
	public async Task Registration_AtExactStartBoundary_UsesApplicationZone(int minutesFromStart, RegistrationAttemptStatus expected)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		// Event starts 2026-04-15 12:00 application time (= 16:00 UTC = 01:00 next day on the host).
		var start = new DateTime(2026, 4, 15, 12, 0, 0);
		string participantId;
		int eventId;
		await using (var setup = database.CreateContext())
		{
			var organizer = new ApplicationUser { Id = Guid.NewGuid().ToString("N"), UserName = "o@time.test",
				Email = "o@time.test", DisplayName = "Time Organizer" };
			var participant = new ApplicationUser { Id = Guid.NewGuid().ToString("N"), UserName = "p@time.test",
				Email = "p@time.test", DisplayName = "Time Participant" };
			setup.Users.AddRange(organizer, participant);
			var category = new Category { Name = "Time Policy" };
			setup.Categories.Add(category);
			await setup.SaveChangesAsync();
			var item = new Event { Title = "Boundary Event", Description = "Exact start", Location = "Room 1",
				CategoryId = category.Id, OrganizerId = organizer.Id, Status = EventStatus.Published,
				StartDateTime = start, EndDateTime = start.AddHours(1), Capacity = 5,
				CreatedAt = start.AddDays(-7) };
			setup.Events.Add(item);
			await setup.SaveChangesAsync();
			participantId = participant.Id;
			eventId = item.Id;
		}

		var utcNow = new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero).AddMinutes(minutesFromStart);
		var clock = new ApplicationTimeProvider(HostClock(utcNow), ApplicationZone);
		await using var context = database.CreateContext();
		var service = new RegistrationService(context, clock);

		Assert.Equal(expected, await service.TryRegisterAsync(participantId, eventId));

		await using var verify = database.CreateContext();
		Assert.Equal(expected == RegistrationAttemptStatus.Success ? 1 : 0,
			await verify.Registrations.CountAsync(registration => registration.EventId == eventId));
	}
}
