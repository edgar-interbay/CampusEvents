using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

/// <summary>
/// The single Event-row lock protocol. Callers must already hold an open transaction.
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
