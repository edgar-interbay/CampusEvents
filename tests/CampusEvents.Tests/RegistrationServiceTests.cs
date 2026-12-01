using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

public class RegistrationServiceTests
{
	private static FakeTimeProvider Clock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone(
			"CemsFixedUtcMinus4", TimeSpan.FromHours(-4), "CEMS fixed UTC-04 test zone", "CEMS fixed UTC-04 test zone"));
		return clock;
	}

	private static async Task<(int eventId, string[] userIds)> ArrangeAsync(
		IsolatedSqlServerDatabase database, int capacity, EventStatus status, DateTime start, int userCount = 3)
	{
		await using var context = database.CreateContext();
		var category = new Category { Name = "Academic" };
		var organizer = new ApplicationUser { Id = "reg-organizer", UserName = "o@example.test", DisplayName = "Org" };
		context.Categories.Add(category);
		context.Users.Add(organizer);
		var users = Enumerable.Range(1, userCount)
			.Select(n => new ApplicationUser { Id = $"reg-user-{n}", UserName = $"u{n}@example.test", DisplayName = $"User {n}" })
			.ToArray();
		context.Users.AddRange(users);
		await context.SaveChangesAsync();
		var item = new Event
		{
			Title = "Registration Target", Description = "d", Location = "l", Capacity = capacity,
			StartDateTime = start, EndDateTime = start.AddHours(1), Status = status,
			CreatedAt = new DateTime(2026, 1, 1), CategoryId = category.Id, OrganizerId = organizer.Id
		};
		context.Events.Add(item);
		await context.SaveChangesAsync();
		return (item.Id, users.Select(u => u.Id).ToArray());
	}

	private static async Task<RegistrationAttemptStatus> RegisterAsync(
		IsolatedSqlServerDatabase database, FakeTimeProvider clock, string userId, int eventId)
	{
		await using var context = database.CreateContext();
		return await new RegistrationService(context, clock).TryRegisterAsync(userId, eventId);
	}

	[SqlServerFact]
	public async Task TryRegister_Eligible_Succeeds_ThenDuplicateIsRejectedWithoutNewRow()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var clock = Clock();
		var (eventId, users) = await ArrangeAsync(database, 5, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));

		Assert.Equal(RegistrationAttemptStatus.Success, await RegisterAsync(database, clock, users[0], eventId));
		Assert.Equal(RegistrationAttemptStatus.Duplicate, await RegisterAsync(database, clock, users[0], eventId));

		await using var verify = database.CreateContext();
		Assert.Equal(1, await verify.Registrations.CountAsync(r => r.EventId == eventId));
	}

	[SqlServerFact]
	public async Task TryRegister_FullEvent_IsRejected()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var clock = Clock();
		var (eventId, users) = await ArrangeAsync(database, 1, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));

		Assert.Equal(RegistrationAttemptStatus.Success, await RegisterAsync(database, clock, users[0], eventId));
		Assert.Equal(RegistrationAttemptStatus.Full, await RegisterAsync(database, clock, users[1], eventId));
	}

	[SqlServerTheory]
	[InlineData(EventStatus.Draft, 2030)]
	[InlineData(EventStatus.Cancelled, 2030)]
	[InlineData(EventStatus.Published, 2025)]
	public async Task TryRegister_IneligibleEvent_IsUnavailable(EventStatus status, int year)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var clock = Clock();
		var (eventId, users) = await ArrangeAsync(database, 5, status, new DateTime(year, 1, 1, 10, 0, 0));

		Assert.Equal(RegistrationAttemptStatus.Unavailable, await RegisterAsync(database, clock, users[0], eventId));
		Assert.Equal(RegistrationAttemptStatus.EventNotFound, await RegisterAsync(database, clock, users[0], eventId + 999));
	}

	[SqlServerFact]
	public async Task TryRegister_TwoCompetitorsForLastSeat_ExactlyOneSucceeds()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var clock = Clock();
		var (eventId, users) = await ArrangeAsync(database, 1, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));

		var results = await Task.WhenAll(
			RegisterAsync(database, clock, users[0], eventId),
			RegisterAsync(database, clock, users[1], eventId));

		Assert.Equal(1, results.Count(r => r == RegistrationAttemptStatus.Success));
		Assert.Equal(1, results.Count(r => r == RegistrationAttemptStatus.Full));
		await using var verify = database.CreateContext();
		Assert.Equal(1, await verify.Registrations.CountAsync(r => r.EventId == eventId));
	}

	[SqlServerFact]
	public async Task Database_UniqueIndex_RejectsDuplicateUserEventPair()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var (eventId, users) = await ArrangeAsync(database, 5, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));
		await using var context = database.CreateContext();
		context.Registrations.Add(new Registration { UserId = users[0], EventId = eventId, CreatedAt = DateTime.UtcNow });
		await context.SaveChangesAsync();
		context.Registrations.Add(new Registration { UserId = users[0], EventId = eventId, CreatedAt = DateTime.UtcNow });
		await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
	}
}
