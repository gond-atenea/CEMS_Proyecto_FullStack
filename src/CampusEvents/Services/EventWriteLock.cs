using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

/// <summary>
/// The ONE documented Event-lock acquisition protocol. Every writer that decides on mutable
/// Event state (Register, Edit, Delete, Publish, Cancel, Administrator Cancel, Registration Cancel)
/// calls this first, inside an already-open transaction. UPDLOCK + HOLDLOCK keep the row locked
/// until that transaction commits or rolls back. The identifier is sent as a SQL parameter.
/// </summary>
public static class EventWriteLock
{
	public static Task<Event?> LoadAsync(ApplicationDbContext context, int eventId)
	{
		return context.Events.FromSqlInterpolated($@"
			SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK)
			WHERE [Id] = {eventId}").SingleOrDefaultAsync();
	}
}
