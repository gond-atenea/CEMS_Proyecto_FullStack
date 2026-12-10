using CampusEvents.Controllers;
using CampusEvents.Models;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

/// <summary>
/// Optional Lesson 2 extension tests: positive Details retrieval and the
/// SQL Server positive-capacity check constraint.
/// </summary>
public class EventDetailsAndIntegrityTests
{
	private static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		var zone = TimeZoneInfo.CreateCustomTimeZone(
			"CemsFixedUtcMinus4", TimeSpan.FromHours(-4), "CEMS fixed UTC-04 test zone",
			"CEMS fixed UTC-04 test zone");
		clock.SetLocalTimeZone(zone);
		return clock;
	}

	[Fact]
	public async Task Details_PublishedEvent_ReturnsViewWithCategoryAndOrganizer()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		int publishedId;

		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Career" };
			var organizer = new ApplicationUser { Id = "published-details-organizer", DisplayName = "Career Center" };
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();

			var published = new Event
			{
				Title = "Resume Review Clinic",
				Description = "Bring your resume for feedback.",
				Location = "Career Center",
				StartDateTime = now.AddDays(6),
				EndDateTime = now.AddDays(6).AddHours(2),
				Capacity = 25,
				Status = EventStatus.Published,
				CreatedAt = now,
				CategoryId = category.Id,
				OrganizerId = organizer.Id
			};
			arrange.Events.Add(published);
			await arrange.SaveChangesAsync();
			publishedId = published.Id;
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock, null!)
		{
			ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
		};

		var result = Assert.IsType<ViewResult>(await controller.Details(publishedId));
		var model = Assert.IsType<EventDetailsViewModel>(result.Model);

		Assert.Null(result.ViewName);
		Assert.Equal(publishedId, model.EventItem.Id);
		Assert.Equal("Career", model.EventItem.Category.Name);
		Assert.Equal("Career Center", model.EventItem.Organizer.DisplayName);
		Assert.Equal(0, model.CurrentRegistrationCount);
		Assert.Equal(25, model.RemainingCapacity);
		Assert.Equal(StatusCodes.Status200OK, controller.Response.StatusCode);
	}

	[Fact]
	public async Task SaveChanges_ZeroCapacity_IsRejectedBySqlServer()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Academic" };
			var organizer = new ApplicationUser { Id = "integrity-organizer", DisplayName = "Integrity Office" };
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();

			arrange.Events.Add(new Event
			{
				Title = "Invalid Capacity Event",
				Description = "Capacity zero must be rejected.",
				Location = "Nowhere",
				StartDateTime = now.AddDays(3),
				EndDateTime = now.AddDays(3).AddHours(1),
				Capacity = 0,
				Status = EventStatus.Draft,
				CreatedAt = now,
				CategoryId = category.Id,
				OrganizerId = organizer.Id
			});

			await Assert.ThrowsAsync<DbUpdateException>(() => arrange.SaveChangesAsync());
		}

		await using var verify = database.CreateContext();
		Assert.False(await verify.Events.AnyAsync(e => e.Title == "Invalid Capacity Event"));
	}
}
