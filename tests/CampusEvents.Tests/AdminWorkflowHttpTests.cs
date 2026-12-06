using System.Net;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CampusEvents.Tests;

public class AdminWorkflowHttpTests
{
	private const string OtherEmail = "other-organizer@example.test";
	private const string AdminEmail = "admin@example.test";
	private static readonly string Password = AuthenticationHttpTests.ParticipantPassword;

	private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roles, string name)
	{
		if (!await roles.RoleExistsAsync(name)) Assert.True((await roles.CreateAsync(new IdentityRole(name))).Succeeded);
	}

	private static async Task<ApplicationUser> AddUserAsync(
		WebApplicationFactory<Program> host, string email, params string[] roleNames)
	{
		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		var user = new ApplicationUser { UserName = email, Email = email, DisplayName = email.Split('@')[0] };
		Assert.True((await users.CreateAsync(user, Password)).Succeeded);
		foreach (var role in roleNames)
		{
			await EnsureRoleAsync(roles, role);
			Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
		}
		return user;
	}

	private static async Task SignInAsync(HttpClient browser, string email)
	{
		var token = await AuthenticationHttpTests.AntiforgeryTokenAsync(browser, "/Account/Login");
		using var login = await browser.PostAsync("/Account/Login", new FormUrlEncodedContent(
			new Dictionary<string, string>
			{
				["Email"] = email, ["Password"] = Password, ["ReturnUrl"] = "", ["__RequestVerificationToken"] = token
			}));
		AuthenticationHttpTests.RedirectLocation(login);
	}

	private static async Task<(int categoryId, int eventId)> AddEventAsync(
		WebApplicationFactory<Program> host, string ownerId, EventStatus status, DateTime start, string category = "Academic")
	{
		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var cat = await context.Categories.FirstOrDefaultAsync(c => c.Name == category);
		if (cat is null)
		{
			cat = new Category { Name = category };
			context.Categories.Add(cat);
			await context.SaveChangesAsync();
		}
		var item = new Event
		{
			Title = "Admin Test " + status, Description = "d", Location = "l", Capacity = 10, StartDateTime = start,
			EndDateTime = start.AddHours(1), Status = status, CreatedAt = new DateTime(2026, 1, 1),
			CategoryId = cat.Id, OrganizerId = ownerId
		};
		context.Events.Add(item);
		await context.SaveChangesAsync();
		return (cat.Id, item.Id);
	}

	private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string formPage, string path,
		Dictionary<string, string>? fields = null)
	{
		var token = await AuthenticationHttpTests.AntiforgeryTokenAsync(browser, formPage);
		fields ??= new();
		fields["__RequestVerificationToken"] = token;
		return await browser.PostAsync(path, new FormUrlEncodedContent(fields));
	}

	[SqlServerFact]
	public async Task OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var owner = await AddUserAsync(host, AuthenticationHttpTests.ParticipantEmail, RoleNames.Organizer);
		var other = await AddUserAsync(host, OtherEmail, RoleNames.Organizer);
		var participant = await AddUserAsync(host, "plain@example.test");
		var (_, ownedId) = await AddEventAsync(host, owner.Id, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));
		var (_, foreignId) = await AddEventAsync(host, other.Id, EventStatus.Published, new DateTime(2030, 2, 1, 10, 0, 0));
		using (var scope = host.Services.CreateScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			context.Registrations.Add(new Registration { UserId = participant.Id, EventId = foreignId, CreatedAt = DateTime.UtcNow });
			await context.SaveChangesAsync();
		}

		using var ownerBrowser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(ownerBrowser, AuthenticationHttpTests.ParticipantEmail);
		Assert.Equal(HttpStatusCode.OK, (await ownerBrowser.GetAsync($"/Events/Registrations/{ownedId}")).StatusCode);
		var foreign = await ownerBrowser.GetAsync($"/Events/Registrations/{foreignId}");
		Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
		Assert.DoesNotContain("plain@example.test", await foreign.Content.ReadAsStringAsync());

		using var participantBrowser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(participantBrowser, "plain@example.test");
		var denied = await participantBrowser.GetAsync($"/Events/Registrations/{foreignId}");
		Assert.Equal("/Account/AccessDenied", AuthenticationHttpTests.RedirectLocation(denied).AbsolutePath);

		using (var scope = host.Services.CreateScope())
		{
			var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
			await EnsureRoleAsync(roles, RoleNames.Administrator);
			var user = await users.FindByEmailAsync(AuthenticationHttpTests.ParticipantEmail);
			Assert.True((await users.AddToRoleAsync(user!, RoleNames.Administrator)).Succeeded);
		}
		using var dualRole = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(dualRole, AuthenticationHttpTests.ParticipantEmail);
		var allowed = await dualRole.GetAsync($"/Events/Registrations/{foreignId}");
		Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
		Assert.Contains("plain@example.test", await allowed.Content.ReadAsStringAsync());
	}

	[SqlServerTheory]
	[InlineData("/Admin")]
	[InlineData("/Admin/Events")]
	[InlineData("/AdminUsers")]
	[InlineData("/AdminCategories")]
	public async Task AdminRoutes_RequireAdministrator(string path)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		await AddUserAsync(host, AuthenticationHttpTests.ParticipantEmail);
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AuthenticationHttpTests.ParticipantEmail);

		var response = await browser.GetAsync(path);
		Assert.Equal("/Account/AccessDenied", AuthenticationHttpTests.RedirectLocation(response).AbsolutePath);
	}

	[SqlServerFact]
	public async Task AdminCancel_FuturePublishedOtherOwnersEvent_RetainsOrganizerId()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var owner = await AddUserAsync(host, OtherEmail, RoleNames.Organizer);
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		var (_, eventId) = await AddEventAsync(host, owner.Id, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AdminEmail);

		using var response = await PostAsync(browser, "/Admin/Events", $"/Admin/CancelEvent/{eventId}?page=2&pageSize=25");
		var location = AuthenticationHttpTests.RedirectLocation(response);
		Assert.Equal("/Admin/Events", location.AbsolutePath);
		Assert.Contains("page=2", location.Query);
		Assert.Contains("pageSize=25", location.Query);

		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var saved = await context.Events.SingleAsync(e => e.Id == eventId);
		Assert.Equal(EventStatus.Cancelled, saved.Status);
		Assert.Equal(owner.Id, saved.OrganizerId);
	}

	[SqlServerFact]
	public async Task AdminCancel_MissingAntiforgeryTokenIsRejected()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var owner = await AddUserAsync(host, OtherEmail, RoleNames.Organizer);
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		var (_, eventId) = await AddEventAsync(host, owner.Id, EventStatus.Published, new DateTime(2030, 1, 1, 10, 0, 0));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AdminEmail);

		using var response = await browser.PostAsync($"/Admin/CancelEvent/{eventId}", new FormUrlEncodedContent(new Dictionary<string, string>()));
		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.Equal(EventStatus.Published, (await context.Events.SingleAsync(e => e.Id == eventId)).Status);
	}

	[SqlServerTheory]
	[InlineData(EventStatus.Draft, 2030)]
	[InlineData(EventStatus.Cancelled, 2030)]
	[InlineData(EventStatus.Published, 2025)]
	public async Task AdminCancel_RejectsInvalidStateAndTime(EventStatus status, int year)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var owner = await AddUserAsync(host, OtherEmail, RoleNames.Organizer);
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		var (_, eventId) = await AddEventAsync(host, owner.Id, status, new DateTime(year, 1, 1, 10, 0, 0));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AdminEmail);

		using var response = await PostAsync(browser, "/Admin/Events", $"/Admin/CancelEvent/{eventId}");
		AuthenticationHttpTests.RedirectLocation(response);
		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var saved = await context.Events.SingleAsync(e => e.Id == eventId);
		Assert.Equal(status, saved.Status);
		Assert.Equal(owner.Id, saved.OrganizerId);
	}

	[SqlServerFact]
	public async Task AdminEvents_InvalidPageSize_Returns400_AndLastPageClamps()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var owner = await AddUserAsync(host, OtherEmail, RoleNames.Organizer);
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		for (var i = 0; i < 11; i++)
		{
			await AddEventAsync(host, owner.Id, EventStatus.Draft, new DateTime(2030, 1, 1, 10, 0, 0).AddDays(i));
		}
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AdminEmail);

		Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync("/Admin/Events?pageSize=7")).StatusCode);
		var last = await browser.GetAsync("/Admin/Events?page=99");
		Assert.Equal(HttpStatusCode.OK, last.StatusCode);
		var html = await last.Content.ReadAsStringAsync();
		Assert.Contains("Page 2 of 2", html);
		Assert.Contains("Showing 11–11 of 11 Events.", html);
	}

	[SqlServerFact]
	public async Task OrganizerRole_GrantAndRemoveChangeMembershipOnly()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var target = await AddUserAsync(host, "target@example.test");
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		using (var roleScope = host.Services.CreateScope())
		{
			// The Organizer role is created by startup bootstrap in real hosts; the Testing host skips it.
			await EnsureRoleAsync(roleScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(), RoleNames.Organizer);
		}
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AdminEmail);

		using (var grant = await PostAsync(browser, "/AdminUsers", $"/AdminUsers/GrantOrganizer/{target.Id}"))
			AuthenticationHttpTests.RedirectLocation(grant);
		using (var scope = host.Services.CreateScope())
		{
			var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			Assert.True(await users.IsInRoleAsync((await users.FindByIdAsync(target.Id))!, RoleNames.Organizer));
		}

		using (var remove = await PostAsync(browser, "/AdminUsers", $"/AdminUsers/RemoveOrganizer/{target.Id}"))
			AuthenticationHttpTests.RedirectLocation(remove);
		using (var scope = host.Services.CreateScope())
		{
			var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			Assert.False(await users.IsInRoleAsync((await users.FindByIdAsync(target.Id))!, RoleNames.Organizer));
		}

		Assert.Equal(HttpStatusCode.NotFound,
			(await PostAsync(browser, "/AdminUsers", "/AdminUsers/GrantOrganizer/unknown-id")).StatusCode);
	}

	[SqlServerFact]
	public async Task Categories_CaseVariantNamesConflict()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AdminEmail);

		using (var first = await PostAsync(browser, "/AdminCategories/Create", "/AdminCategories/Create",
			new() { ["Name"] = "Music" }))
			AuthenticationHttpTests.RedirectLocation(first);

		using var duplicate = await PostAsync(browser, "/AdminCategories/Create", "/AdminCategories/Create",
			new() { ["Name"] = " music " });
		Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
		Assert.Contains("A Category with this name already exists.", await duplicate.Content.ReadAsStringAsync());

		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.Equal(1, await context.Categories.CountAsync());
	}

	[SqlServerFact]
	public async Task CategoryDatabase_UniqueIndexRejectsCaseVariants()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using var context = database.CreateContext();
		context.Categories.Add(new Category { Name = "Sports" });
		await context.SaveChangesAsync();
		context.Categories.Add(new Category { Name = "SPORTS" });
		var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
		Assert.IsType<SqlException>(exception.InnerException);
	}

	[SqlServerFact]
	public async Task CategoryDelete_ReferencedRefusedAndUnusedSucceeds()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var owner = await AddUserAsync(host, OtherEmail, RoleNames.Organizer);
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		var (usedId, _) = await AddEventAsync(host, owner.Id, EventStatus.Draft, new DateTime(2030, 1, 1, 10, 0, 0));
		int unusedId;
		using (var scope = host.Services.CreateScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			var unused = new Category { Name = "Unused" };
			context.Categories.Add(unused);
			await context.SaveChangesAsync();
			unusedId = unused.Id;
		}
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await SignInAsync(browser, AdminEmail);

		using (var refused = await PostAsync(browser, "/AdminCategories", $"/AdminCategories/DeleteConfirmed/{usedId}"))
			AuthenticationHttpTests.RedirectLocation(refused);
		using (var removed = await PostAsync(browser, "/AdminCategories", $"/AdminCategories/DeleteConfirmed/{unusedId}"))
			AuthenticationHttpTests.RedirectLocation(removed);

		using var verify = host.Services.CreateScope();
		var db = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.True(await db.Categories.AnyAsync(c => c.Id == usedId));
		Assert.False(await db.Categories.AnyAsync(c => c.Id == unusedId));
	}
}
