using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

public class DevelopmentSeedTests
{
	private const string SeedOrganizerId = "seed-organizer-001";
	private const string OtherOrganizerId = "unrelated-organizer";

	private static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		var zone = TimeZoneInfo.CreateCustomTimeZone(
			"CemsFixedUtcMinus4", TimeSpan.FromHours(-4), "CEMS fixed UTC-04 test zone",
			"CEMS fixed UTC-04 test zone");
		clock.SetLocalTimeZone(zone);
		return clock;
	}

	/// <summary>
	/// Seeds an empty or partially populated database twice and checks that the
	/// sample dataset is complete, has no duplicates, and keeps existing rows unchanged.
	/// </summary>
	[Theory]
	[InlineData("empty")]
	[InlineData("unrelated-event-and-academic-first")]
	[InlineData("one-sample-event-first")]
	public async Task SeedAsync_IsIdempotentWithEmptyAndPartialDevelopmentData(string scenario)
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		int expectedOtherOwnerEvents = 0;
		int? preexistingSampleId = null;

		// Arrange: create the partial data for this scenario.
		await using (var arrange = database.CreateContext())
		{
			if (scenario == "unrelated-event-and-academic-first")
			{
				var academic = new Category { Name = "Academic" };
				var other = new ApplicationUser { Id = OtherOrganizerId, DisplayName = "Other Office" };
				arrange.Categories.Add(academic);
				arrange.Users.Add(other);
				await arrange.SaveChangesAsync();

				arrange.Events.Add(new Event
				{
					Title = "Unrelated Club Meeting",
					Description = "An Event that belongs to another organizer.",
					Location = "Room 101",
					StartDateTime = now.AddDays(5),
					EndDateTime = now.AddDays(5).AddHours(1),
					Capacity = 10,
					Status = EventStatus.Published,
					CreatedAt = now,
					CategoryId = academic.Id,
					OrganizerId = other.Id
				});
				await arrange.SaveChangesAsync();
				expectedOtherOwnerEvents = 1;
			}
			else if (scenario == "one-sample-event-first")
			{
				var academic = new Category { Name = "Academic" };
				var seedOwner = new ApplicationUser { Id = SeedOrganizerId, DisplayName = "Campus Events Office" };
				arrange.Categories.Add(academic);
				arrange.Users.Add(seedOwner);
				await arrange.SaveChangesAsync();

				var sample = new Event
				{
					Title = "Library Research Night",
					Description = "Pre-existing sample row that must not be overwritten.",
					Location = "Main Library, Room 204",
					StartDateTime = now.AddDays(1),
					EndDateTime = now.AddDays(1).AddHours(2),
					Capacity = 33,
					Status = EventStatus.Published,
					CreatedAt = now,
					CategoryId = academic.Id,
					OrganizerId = seedOwner.Id
				};
				arrange.Events.Add(sample);
				await arrange.SaveChangesAsync();
				preexistingSampleId = sample.Id;
			}
		}

		// Act: run the initializer twice, each time with a fresh context.
		for (int run = 0; run < 2; run++)
		{
			await using var seedContext = database.CreateContext();
			await DbInitializer.SeedAsync(seedContext, clock);
		}

		// Assert: complete sample dataset, no duplicates, existing rows retained.
		await using var verify = database.CreateContext();

		var categoryNames = await verify.Categories.Select(c => c.Name).OrderBy(n => n).ToListAsync();
		Assert.Equal(new[] { "Academic", "Career", "Social" }, categoryNames);

		var seedTitles = await verify.Events
			.Where(e => e.OrganizerId == SeedOrganizerId)
			.Select(e => e.Title)
			.ToListAsync();
		Assert.Equal(5, seedTitles.Count);
		Assert.Equal(5, seedTitles.Distinct().Count());

		var otherOwnerCount = await verify.Events.CountAsync(e => e.OrganizerId != SeedOrganizerId);
		Assert.Equal(expectedOtherOwnerEvents, otherOwnerCount);

		Assert.Equal(1, await verify.Users.CountAsync(u => u.Id == SeedOrganizerId));

		if (preexistingSampleId is int sampleId)
		{
			var retained = await verify.Events.SingleAsync(e => e.Id == sampleId);
			Assert.Equal(33, retained.Capacity);
			Assert.Equal("Pre-existing sample row that must not be overwritten.", retained.Description);
		}
	}
}
