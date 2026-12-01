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

public class OrganizerEventsHttpTests
{
	private const string OtherOrganizerEmail = "other-organizer@example.test";

	private static async Task<(string organizerId, string otherId, int categoryId)> ArrangeAsync(
		WebApplicationFactory<Program> host, bool participantIsOrganizer)
	{
		using var scope = host.Services.CreateScope();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

		Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Organizer))).Succeeded);

		var participant = new ApplicationUser
		{
			UserName = AuthenticationHttpTests.ParticipantEmail,
			Email = AuthenticationHttpTests.ParticipantEmail,
			DisplayName = "Primary Tester"
		};
		Assert.True((await users.CreateAsync(participant, AuthenticationHttpTests.ParticipantPassword)).Succeeded);
		if (participantIsOrganizer)
		{
			Assert.True((await users.AddToRoleAsync(participant, RoleNames.Organizer)).Succeeded);
		}

		var other = new ApplicationUser
		{
			UserName = OtherOrganizerEmail, Email = OtherOrganizerEmail, DisplayName = "Other Organizer"
		};
		Assert.True((await users.CreateAsync(other, AuthenticationHttpTests.ParticipantPassword)).Succeeded);
		Assert.True((await users.AddToRoleAsync(other, RoleNames.Organizer)).Succeeded);

		var category = new Category { Name = "Academic" };
		context.Categories.Add(category);
		await context.SaveChangesAsync();
		return (participant.Id, other.Id, category.Id);
	}

	private static Dictionary<string, string> ValidForm(int categoryId, string token) => new()
	{
		["Title"] = "  Robotics Showcase  ",
		["Description"] = "Student robots on display.",
		["CategoryId"] = categoryId.ToString(),
		["Location"] = "Engineering Atrium",
		["StartDateTime"] = "2030-10-08T14:00",
		["EndDateTime"] = "2030-10-08T16:00",
		["Capacity"] = "40",
		["__RequestVerificationToken"] = token
	};

	[SqlServerFact]
	public async Task Participant_CannotOpenOrganizerManagePage()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		await ArrangeAsync(host, participantIsOrganizer: false);
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);

		using var response = await browser.GetAsync("/Events/Manage");
		Assert.Equal("/Account/AccessDenied", AuthenticationHttpTests.RedirectLocation(response).AbsolutePath);
	}

	[SqlServerFact]
	public async Task Organizer_Create_PersistsDraftOwnedByCurrentOrganizer()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var (organizerId, _, categoryId) = await ArrangeAsync(host, participantIsOrganizer: true);
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);

		var token = await AuthenticationHttpTests.AntiforgeryTokenAsync(browser, "/Events/Create");
		var form = ValidForm(categoryId, token);
		form["OrganizerId"] = "attacker-supplied"; // over-posted values must be ignored
		form["Status"] = "Published";
		using var response = await browser.PostAsync("/Events/Create", new FormUrlEncodedContent(form));
		Assert.Equal("/Events/Manage", AuthenticationHttpTests.RedirectLocation(response).AbsolutePath);

		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var saved = await context.Events.SingleAsync();
		Assert.Equal("Robotics Showcase", saved.Title);
		Assert.Equal(EventStatus.Draft, saved.Status);
		Assert.Equal(organizerId, saved.OrganizerId);
	}

	[SqlServerFact]
	public async Task Organizer_Create_RejectsEndBeforeStart_WithoutPersisting()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var (_, _, categoryId) = await ArrangeAsync(host, participantIsOrganizer: true);
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);

		var token = await AuthenticationHttpTests.AntiforgeryTokenAsync(browser, "/Events/Create");
		var form = ValidForm(categoryId, token);
		form["EndDateTime"] = "2030-10-08T13:00";
		using var response = await browser.PostAsync("/Events/Create", new FormUrlEncodedContent(form));
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		Assert.Contains("End date and time must be after the start date and time.", html);
		Assert.Contains("Robotics Showcase", html);

		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.Equal(0, await context.Events.CountAsync());
	}

	[SqlServerFact]
	public async Task Organizer_Edit_OtherOrganizersDraft_Returns404()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		var (_, otherId, categoryId) = await ArrangeAsync(host, participantIsOrganizer: true);
		int foreignDraftId;
		using (var scope = host.Services.CreateScope())
		{
			var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
			var draft = new Event
			{
				Title = "Foreign Draft", Description = "d", Location = "l", Capacity = 10,
				StartDateTime = new DateTime(2030, 1, 1, 10, 0, 0), EndDateTime = new DateTime(2030, 1, 1, 11, 0, 0),
				Status = EventStatus.Draft, CreatedAt = new DateTime(2026, 1, 1), CategoryId = categoryId,
				OrganizerId = otherId
			};
			context.Events.Add(draft);
			await context.SaveChangesAsync();
			foreignDraftId = draft.Id;
		}

		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);
		await AuthenticationHttpTests.SignInThroughLoginFormAsync(browser);
		using var get = await browser.GetAsync($"/Events/Edit/{foreignDraftId}");
		Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
	}
}
