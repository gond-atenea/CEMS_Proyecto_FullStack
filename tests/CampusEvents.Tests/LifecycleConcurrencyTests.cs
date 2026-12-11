using System.Net;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static CampusEvents.Tests.CemsTestHost;

namespace CampusEvents.Tests;

/// <summary>
/// Lesson 9 controlled cross-workflow interleavings on a real, isolated SQL Server database.
///
/// Arrangement (no elapsed-time guessing):
///   1. Holder context A opens a transaction and takes the Event row lock through EventWriteLock.
///   2. The real HTTP command B is sent; the test waits until SQL Server REPORTS that B's session is
///      blocked by A (sys.dm_exec_requests.blocking_session_id = A's session).
///   3a. "Edit first": A applies a competing Edit (start moved into the past, or status cancelled) and commits.
///   3b. "Command first": A releases the lock without changes; B commits; then the real Edit runs after it.
///   4. A fresh context reads the committed state.
/// These cover SELECTED schedules, not every possible interleaving.
/// </summary>
public class LifecycleConcurrencyTests
{
	private const string OwnerEmail = "owner@lock.test";
	private const string OtherOwnerEmail = "other@lock.test";
	private const string AdminEmail = "admin@lock.test";
	private const string ParticipantEmail = "participant@lock.test";
	private static readonly TimeSpan Bound = TimeSpan.FromSeconds(20);

	// Clock: 2026-04-15 12:00 application time. "Past" start used by the competing Edit:
	private static readonly DateTime PastStart = new(2026, 4, 15, 11, 0, 0);

	private sealed record Scenario(
		WebApplicationFactory<Program> Host,
		int CategoryId,
		string OwnerId,
		string OtherOwnerId,
		string ParticipantId);

	private static async Task<Scenario> ArrangeAsync(IsolatedSqlServerDatabase database)
	{
		var host = Create(database, FixedClock());
		var ownerId = await CreateUserAsync(host, OwnerEmail, RoleNames.Organizer);
		var otherId = await CreateUserAsync(host, OtherOwnerEmail, RoleNames.Organizer);
		await CreateUserAsync(host, AdminEmail, RoleNames.Administrator);
		var participantId = await CreateUserAsync(host, ParticipantEmail);
		var categoryId = await CategoryAsync(database);
		return new Scenario(host, categoryId, ownerId, otherId, participantId);
	}

	/// <summary>Runs <paramref name="command"/> while a holder transaction owns the Event lock.</summary>
	private static async Task<HttpResponseMessage> RunAgainstHolderAsync(
		IsolatedSqlServerDatabase database, int eventId, Func<Task<HttpResponseMessage>> command,
		Action<Event>? competingEdit)
	{
		await using var holder = database.CreateContext();
		var transaction = await holder.Database.BeginTransactionAsync();
		var locked = await EventWriteLock.LoadAsync(holder, eventId);
		Assert.NotNull(locked);
		var holderSession = await holder.Database.SqlQueryRaw<short>("SELECT @@SPID AS [Value]").SingleAsync();

		var pending = Task.Run(command);
		try
		{
			await WaitUntilBlockedAsync(database.ConnectionString, holderSession, pending);

			if (competingEdit is not null)
			{
				competingEdit(locked!);
				await holder.SaveChangesAsync();
				await transaction.CommitAsync();
			}
			else
			{
				await transaction.RollbackAsync(); // No-op release: the command decides first.
			}
		}
		finally
		{
			// If anything failed above, disposing the transaction rolls back and releases the lock.
			await transaction.DisposeAsync();
		}

		return await pending.WaitAsync(Bound);
	}

	private static async Task WaitUntilBlockedAsync(string connectionString, short holderSession, Task pending)
	{
		var deadline = DateTime.UtcNow + Bound;
		await using var observer = new SqlConnection(connectionString);
		await observer.OpenAsync();
		while (DateTime.UtcNow < deadline)
		{
			if (pending.IsCompleted)
			{
				await pending; // surface the command's own exception, if any
				Assert.Fail("INCONCLUSIVE: the command finished without waiting for the Event lock.");
			}

			await using var probe = new SqlCommand(
				"SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @holder", observer);
			probe.Parameters.AddWithValue("@holder", holderSession);
			if ((int)(await probe.ExecuteScalarAsync())! > 0)
			{
				return; // SQL Server observed the command waiting on the holder's lock.
			}

			await Task.Delay(25);
		}

		Assert.Fail("INCONCLUSIVE: no blocked request was observed on the Event lock within the bound.");
	}

	private static void MoveStartIntoPast(Event item)
	{
		item.StartDateTime = PastStart;
		item.EndDateTime = PastStart.AddHours(2);
	}

	private static async Task<string> ManageMessagesAsync(HttpClient browser)
	{
		var page = await browser.GetAsync("/Events/Manage");
		Assert.Equal(HttpStatusCode.OK, page.StatusCode);
		return await page.Content.ReadAsStringAsync();
	}

	// ---------------------------------------------------------------------
	// Edit (start) vs Publish
	// ---------------------------------------------------------------------

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task EditAndPublish_BothOrders_NeverPublishStale(bool editFirst)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var scenario = await ArrangeAsync(database);
		using var host = scenario.Host;
		var eventId = await EventAsync(database, scenario.CategoryId, scenario.OwnerId, "Lock Draft", EventStatus.Draft);
		using var owner = Browser(host);
		await SignInAsync(owner, OwnerEmail);
		var token = await FormTokenAsync(owner, "/Events/Manage");
		var fields = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };

		var response = await RunAgainstHolderAsync(database, eventId,
			() => PostFormAsync(owner, $"/Events/Publish/{eventId}", fields),
			editFirst ? MoveStartIntoPast : (Action<Event>?)null);

		Assert.Equal("/Events/Manage", Location(response).AbsolutePath);
		var saved = await ReadEventAsync(database, eventId);
		if (editFirst)
		{
			Assert.Equal(EventStatus.Draft, saved.Status);
			Assert.Equal(PastStart, saved.StartDateTime);
			Assert.Contains("A Draft Event can be published only before its start date and time.", await ManageMessagesAsync(owner));
		}
		else
		{
			Assert.Equal(EventStatus.Published, saved.Status);

			// The later real Edit sees Published and applies only Published rules (status stays Published).
			var editToken = await FormTokenAsync(owner, $"/Events/Edit/{eventId}");
			var edit = await PostFormAsync(owner, $"/Events/Edit/{eventId}",
				ValidEventFields(scenario.CategoryId, editToken, "Edited After Publish"));
			Assert.Equal("/Events/Manage", Location(edit).AbsolutePath);
			var edited = await ReadEventAsync(database, eventId);
			Assert.Equal(EventStatus.Published, edited.Status);
			Assert.Equal("Edited After Publish", edited.Title);
		}
	}

	// ---------------------------------------------------------------------
	// Edit (start) vs Organizer Cancel
	// ---------------------------------------------------------------------

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task EditAndOrganizerCancel_BothOrders_RespectLockedState(bool editFirst)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var scenario = await ArrangeAsync(database);
		using var host = scenario.Host;
		var eventId = await EventAsync(database, scenario.CategoryId, scenario.OwnerId, "Lock Published", EventStatus.Published);
		using var owner = Browser(host);
		await SignInAsync(owner, OwnerEmail);
		var token = await FormTokenAsync(owner, "/Events/Manage");
		var fields = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };

		var response = await RunAgainstHolderAsync(database, eventId,
			() => PostFormAsync(owner, $"/Events/Cancel/{eventId}", fields),
			editFirst ? MoveStartIntoPast : (Action<Event>?)null);

		Assert.Equal("/Events/Manage", Location(response).AbsolutePath);
		var saved = await ReadEventAsync(database, eventId);
		Assert.Equal(scenario.OwnerId, saved.OrganizerId);
		if (editFirst)
		{
			Assert.Equal(EventStatus.Published, saved.Status);
			Assert.Contains("A Published Event can be cancelled only before it starts.", await ManageMessagesAsync(owner));
		}
		else
		{
			Assert.Equal(EventStatus.Cancelled, saved.Status);
			var editToken = await FormTokenAsync(owner, "/Events/Manage");
			var edit = await PostFormAsync(owner, $"/Events/Edit/{eventId}",
				ValidEventFields(scenario.CategoryId, editToken, "Must Not Apply"));
			Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
			var after = await ReadEventAsync(database, eventId);
			Assert.Equal(EventStatus.Cancelled, after.Status);
			Assert.Equal("Lock Published", after.Title);
		}
	}

	// ---------------------------------------------------------------------
	// Edit (start) vs Administrator CancelEvent
	// ---------------------------------------------------------------------

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task EditAndAdministratorCancel_BothOrders_KeepOwnerAndPageState(bool editFirst)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var scenario = await ArrangeAsync(database);
		using var host = scenario.Host;
		var eventId = await EventAsync(database, scenario.CategoryId, scenario.OtherOwnerId, "Admin Lock", EventStatus.Published);
		using var admin = Browser(host);
		await SignInAsync(admin, AdminEmail);
		var token = await FormTokenAsync(admin, "/Admin/Events");
		var fields = new Dictionary<string, string>
		{
			["__RequestVerificationToken"] = token,
			["page"] = "2",
			["pageSize"] = "25"
		};

		var response = await RunAgainstHolderAsync(database, eventId,
			() => PostFormAsync(admin, $"/Admin/CancelEvent/{eventId}", fields),
			editFirst ? MoveStartIntoPast : (Action<Event>?)null);

		var destination = Location(response);
		Assert.Equal("/Admin/Events", destination.AbsolutePath);
		Assert.Contains("page=2", destination.Query);
		Assert.Contains("pageSize=25", destination.Query);
		var saved = await ReadEventAsync(database, eventId);
		Assert.Equal(scenario.OtherOwnerId, saved.OrganizerId);
		Assert.Equal(editFirst ? EventStatus.Published : EventStatus.Cancelled, saved.Status);

		if (!editFirst)
		{
			// The owner's later Edit observes the Administrator's committed cancellation.
			using var owner = Browser(host);
			await SignInAsync(owner, OtherOwnerEmail);
			var editToken = await FormTokenAsync(owner, "/Events/Manage");
			await PostFormAsync(owner, $"/Events/Edit/{eventId}",
				ValidEventFields(scenario.CategoryId, editToken, "Must Not Apply"));
			Assert.Equal("Admin Lock", (await ReadEventAsync(database, eventId)).Title);
		}
	}

	// ---------------------------------------------------------------------
	// Edit (start) vs Participant Registration Cancel
	// ---------------------------------------------------------------------

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task EditAndRegistrationCancel_BothOrders_CheckLockedStart(bool editFirst)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var scenario = await ArrangeAsync(database);
		using var host = scenario.Host;
		var eventId = await EventAsync(database, scenario.CategoryId, scenario.OwnerId, "Cancel Lock", EventStatus.Published);
		int registrationId;
		await using (var setup = database.CreateContext())
		{
			var registration = new Registration { UserId = scenario.ParticipantId, EventId = eventId,
				CreatedAt = new DateTime(2026, 4, 10, 9, 0, 0) };
			setup.Registrations.Add(registration);
			await setup.SaveChangesAsync();
			registrationId = registration.Id;
		}

		using var participant = Browser(host);
		await SignInAsync(participant, ParticipantEmail);
		var token = await FormTokenAsync(participant, "/Registrations/Mine");
		var fields = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };

		var response = await RunAgainstHolderAsync(database, eventId,
			() => PostFormAsync(participant, $"/Registrations/Cancel/{registrationId}", fields),
			editFirst ? MoveStartIntoPast : (Action<Event>?)null);

		Assert.Equal("/Registrations/Mine", Location(response).AbsolutePath);
		await using var verify = database.CreateContext();
		var stillPresent = await verify.Registrations.AnyAsync(registration => registration.Id == registrationId);
		if (editFirst)
		{
			Assert.True(stillPresent, "A refused cancellation must leave the Registration row in place.");
		}
		else
		{
			Assert.False(stillPresent);

			// The later Edit observes the reduced count: lowering capacity to 1 is now allowed.
			using var owner = Browser(host);
			await SignInAsync(owner, OwnerEmail);
			var editToken = await FormTokenAsync(owner, $"/Events/Edit/{eventId}");
			var editFields = ValidEventFields(scenario.CategoryId, editToken, "Cancel Lock");
			editFields["Capacity"] = "1";
			Assert.Equal("/Events/Manage", Location(await PostFormAsync(owner, $"/Events/Edit/{eventId}", editFields)).AbsolutePath);
			Assert.Equal(1, (await ReadEventAsync(database, eventId)).Capacity);
		}
	}

	// ---------------------------------------------------------------------
	// Register vs eligible lifecycle status change (cancellation)
	// ---------------------------------------------------------------------

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task RegisterAndLifecycleCancel_BothOrders_PreserveEligibilityAndCapacity(bool cancelFirst)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var scenario = await ArrangeAsync(database);
		using var host = scenario.Host;
		var eventId = await EventAsync(database, scenario.CategoryId, scenario.OwnerId, "Last Seat Lock",
			EventStatus.Published, capacity: 1);
		using var participant = Browser(host);
		await SignInAsync(participant, ParticipantEmail);
		var token = await FormTokenAsync(participant, $"/Events/Details/{eventId}");
		var fields = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };

		var response = await RunAgainstHolderAsync(database, eventId,
			() => PostFormAsync(participant, $"/Registrations/Register/{eventId}", fields),
			cancelFirst ? item => item.Status = EventStatus.Cancelled : (Action<Event>?)null);

		await using var verify = database.CreateContext();
		var count = await verify.Registrations.CountAsync(registration => registration.EventId == eventId);
		if (cancelFirst)
		{
			Assert.Equal("/Events", Location(response).AbsolutePath); // Unavailable → catalog
			Assert.Equal(0, count);
			Assert.Equal(EventStatus.Cancelled, (await ReadEventAsync(database, eventId)).Status);
		}
		else
		{
			Assert.Equal($"/Events/Details/{eventId}", Location(response).AbsolutePath);
			Assert.Equal(1, count);

			// The owner's later cancellation keeps the current Registration within capacity.
			using var owner = Browser(host);
			await SignInAsync(owner, OwnerEmail);
			var ownerToken = await FormTokenAsync(owner, "/Events/Manage");
			await PostFormAsync(owner, $"/Events/Cancel/{eventId}",
				new Dictionary<string, string> { ["__RequestVerificationToken"] = ownerToken });
			var saved = await ReadEventAsync(database, eventId);
			Assert.Equal(EventStatus.Cancelled, saved.Status);
			await using var final = database.CreateContext();
			Assert.True(await final.Registrations.CountAsync(registration => registration.EventId == eventId) <= saved.Capacity);
		}
	}
}
