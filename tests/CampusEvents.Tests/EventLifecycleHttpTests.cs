using System.Net;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CampusEvents.Tests;

public class EventLifecycleHttpTests
{
	private static async Task<(string ownerId, int categoryId)> ArrangeOrganizerAsync(WebApplicationFactory<Program> host)
	{
		using var scope = host.Services.CreateScope();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Organizer))).Succeeded);
		var owner = new ApplicationUser
		{
			UserName = AuthenticationHttpTests.ParticipantEmail,
			Email = AuthenticationHttpTests.ParticipantEmail,
			DisplayName = "Lifecycle Organizer"
		};
		Assert.True((await users.CreateAsync(owner, AuthenticationHttpTests.ParticipantPassword)).Succeeded);
		Assert.True((await users.AddToRoleAsync(owner, RoleNames.Organizer)).Succeeded);
		var category = new Category { Name = "Academic" };
		context.Categories.Add(category);
		await context.SaveChangesAsync();
		return (owner.Id, category.Id);
	}

	private static async Task<int> AddEventAsync(WebApplicationFactory<Program> host, string ownerId, int categoryId,
		EventStatus status, DateTime start)
	{
		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var item = new Event
		{
			Title = "Lifecycle " + status, Description = "d", Location = "l", Capacity = 10,
			StartDateTime = start, EndDateTime = start.AddHours(1), Status = status,
			CreatedAt = new DateTime(2026, 1, 1), CategoryId = categoryId, OrganizerId = ownerId
		};
		context.Events.Add(item);
		await context.SaveChangesAsync();
		return item.Id;
	}

	private static async Task<EventStatus?> StatusAsync(WebApplicationFactory<Program> host, int id)
	{
		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		return await context.Events.Where(item => item.Id == id).Select(item => (EventStatus?)item.Status).SingleOrDefaultAsync();
	}

	private static async Task<HttpResponseMessage> PostActionAsync(HttpClient browser, string action, int id)
	{
		var token = await AuthenticationHttpTests.AntiforgeryTokenAsync(browser, "/Events/Manage");
		return await browser.PostAsync($"/Events/{action}/{id}", new FormUrlEncodedContent(
			new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
	}

	[SqlServerFact]
	public async Task Publish_FutureOwnedDraft_BecomesPublished_AndPastDraftIsRefused()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var (ownerId, categoryId) = await ArrangeOrganizerAsync(host);
		var future = await AddEventAsync(host, ownerId, categoryId, EventStatus.Draft, new DateTime(2030, 1, 1, 10, 0, 0));
		var past = await AddEventAsync(host, ownerId, categoryId, EventStatus.Draft, new DateTime(2025, 1, 1, 10, 0, 0));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);

		using var ok = await PostActionAsync(browser, "Publish", future);
		Assert.Equal("/Events/Manage", AuthenticationHttpTests.RedirectLocation(ok).AbsolutePath);
		using var refused = await PostActionAsync(browser, "Publish", past);
		Assert.Equal("/Events/Manage", AuthenticationHttpTests.RedirectLocation(refused).AbsolutePath);

		Assert.Equal(EventStatus.Published, await StatusAsync(host, future));
		Assert.Equal(EventStatus.Draft, await StatusAsync(host, past));
	}

	[SqlServerFact]
	public async Task Cancel_PublishedFutureEvent_KeepsRecord_AndDetailsShowsCancelled()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var (ownerId, categoryId) = await ArrangeOrganizerAsync(host);
		var id = await AddEventAsync(host, ownerId, categoryId, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);

		using var cancel = await PostActionAsync(browser, "Cancel", id);
		AuthenticationHttpTests.RedirectLocation(cancel);
		Assert.Equal(EventStatus.Cancelled, await StatusAsync(host, id));

		using var details = await browser.GetAsync($"/Events/Details/{id}");
		Assert.Equal(HttpStatusCode.OK, details.StatusCode);
		Assert.Contains("This Event has been cancelled.", await details.Content.ReadAsStringAsync());
	}

	[SqlServerFact]
	public async Task Cancel_AlreadyStartedEvent_IsRefusedWithoutChange()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var (ownerId, categoryId) = await ArrangeOrganizerAsync(host);
		var id = await AddEventAsync(host, ownerId, categoryId, EventStatus.Published, new DateTime(2026, 4, 15, 9, 0, 0));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);

		using var cancel = await PostActionAsync(browser, "Cancel", id);
		AuthenticationHttpTests.RedirectLocation(cancel);
		Assert.Equal(EventStatus.Published, await StatusAsync(host, id));
	}

	[SqlServerFact]
	public async Task DeleteConfirmed_RemovesDraft_ButPreservesPublished_AndGetIs405()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var (ownerId, categoryId) = await ArrangeOrganizerAsync(host);
		var draft = await AddEventAsync(host, ownerId, categoryId, EventStatus.Draft, new DateTime(2030, 1, 1, 10, 0, 0));
		var published = await AddEventAsync(host, ownerId, categoryId, EventStatus.Published, new DateTime(2030, 2, 1, 10, 0, 0));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);

		using var confirmGet = await browser.GetAsync($"/Events/Delete/{draft}");
		Assert.Equal(HttpStatusCode.OK, confirmGet.StatusCode);
		Assert.Equal(EventStatus.Draft, await StatusAsync(host, draft));

		using var wrongMethod = await browser.GetAsync($"/Events/DeleteConfirmed/{draft}");
		Assert.Equal(HttpStatusCode.MethodNotAllowed, wrongMethod.StatusCode);

		using var removed = await PostActionAsync(browser, "DeleteConfirmed", draft);
		AuthenticationHttpTests.RedirectLocation(removed);
		Assert.Null(await StatusAsync(host, draft));

		using var kept = await PostActionAsync(browser, "DeleteConfirmed", published);
		AuthenticationHttpTests.RedirectLocation(kept);
		Assert.Equal(EventStatus.Published, await StatusAsync(host, published));
	}
}
