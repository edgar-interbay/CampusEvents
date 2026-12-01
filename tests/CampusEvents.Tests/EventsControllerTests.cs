using CampusEvents.Controllers;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

public class EventsControllerTests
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

	private static Event MakeEvent(string title, EventStatus status, DateTime start, int categoryId, string organizerId, string location = "Campus Student Center")
	{
		return new Event
		{
			Title = title,
			Description = "CEMS relational regression example",
			Location = location,
			StartDateTime = start,
			EndDateTime = start.AddHours(2),
			Capacity = 50,
			Status = status,
			CreatedAt = start.AddDays(-7),
			CategoryId = categoryId,
			OrganizerId = organizerId
		};
	}


	private static EventsController CreateController(ApplicationDbContext context, FakeTimeProvider clock, string queryString = "")
	{
		var httpContext = new DefaultHttpContext();
		httpContext.Request.QueryString = new QueryString(queryString);
		var controller = new EventsController(NullLogger<EventsController>.Instance, context, clock, null!)
		{
			ControllerContext = new ControllerContext { HttpContext = httpContext }
		};
		controller.Url = new FixedUrlHelper(controller.ControllerContext);
		return controller;
	}

	private sealed class FixedUrlHelper : IUrlHelper
	{
		public FixedUrlHelper(ActionContext actionContext) { ActionContext = actionContext; }
		public ActionContext ActionContext { get; }
		public string? Action(UrlActionContext actionContext) => "/Events";
		public string? Content(string? contentPath) => contentPath;
		public bool IsLocalUrl(string? url) => true;
		public string? RouteUrl(UrlRouteContext routeContext) => "/Events";
		public string? Link(string? routeName, object? values) => "/Events";
	}

	private static async Task SeedPracticeEventsAsync(ApplicationDbContext context, DateTime now, int count)
	{
		var academic = new Category { Name = "Academic" };
		var social = new Category { Name = "Social" };
		var organizer = new ApplicationUser { Id = "paging-organizer", DisplayName = "Learning Commons" };
		context.Categories.AddRange(academic, social);
		context.Users.Add(organizer);
		await context.SaveChangesAsync();

		for (var number = 1; number <= count; number++)
		{
			var start = now.Date.AddDays(1 + (number - 1) / 2).AddHours(14);
			var category = number % 5 == 0 ? social : academic;
			context.Events.Add(MakeEvent($"Workshop {number:00}", EventStatus.Published, start, category.Id,
				organizer.Id, number == 1 ? "Library Annex" : "Learning Commons"));
		}
		await context.SaveChangesAsync();
	}

	[SqlServerFact]
	public async Task Index_SearchAndCategory_IntersectWithinPublicEvents()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using (var arrange = database.CreateContext())
		{
			await SeedPracticeEventsAsync(arrange, now, 12);
			var draftCategory = arrange.Categories.First();
			arrange.Events.Add(MakeEvent("Workshop Draft", EventStatus.Draft, now.AddDays(2), draftCategory.Id, "paging-organizer"));
			await arrange.SaveChangesAsync();
		}

		await using var verify = database.CreateContext();
		var socialId = verify.Categories.Single(c => c.Name == "Social").Id;
		var controller = CreateController(verify, clock);
		var view = Assert.IsType<ViewResult>(await controller.Index("  workshop ", socialId, null, null));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);
		Assert.Equal(new[] { "Workshop 05", "Workshop 10" }, model.Events.Select(e => e.Title));
		Assert.Equal("  workshop ", model.Search);
		Assert.Equal(socialId, model.CategoryId);
		Assert.Equal(2, model.TotalCount);
	}

	[SqlServerTheory]
	[InlineData(10, 3)]
	[InlineData(25, 2)]
	[InlineData(50, 1)]
	public async Task Index_PermittedPageSizes_ReturnBoundedPage(int pageSize, int expectedTotalPages)
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using (var arrange = database.CreateContext())
		{
			await SeedPracticeEventsAsync(arrange, now, 27);
		}

		await using var verify = database.CreateContext();
		var controller = CreateController(verify, clock, $"?pageSize={pageSize}");
		var view = Assert.IsType<ViewResult>(await controller.Index(null, null, 1, pageSize));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);
		Assert.Equal(pageSize, model.PageSize);
		Assert.Equal(Math.Min(pageSize, 27), model.Events.Count);
		Assert.Equal(27, model.TotalCount);
		Assert.Equal(expectedTotalPages, model.TotalPages);
		Assert.Equal("Workshop 01", model.Events[0].Title);
	}

	[SqlServerTheory]
	[InlineData("?pageSize=1", 1)]
	[InlineData("?pageSize=0", 0)]
	[InlineData("?pageSize=-10", -10)]
	[InlineData("?pageSize=abc", null)]
	public async Task Index_InvalidPageSize_Returns400WithErrorView(string query, int? boundValue)
	{
		var clock = FixedClock();
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using var context = database.CreateContext();
		var controller = CreateController(context, clock, query);

		var view = Assert.IsType<ViewResult>(await controller.Index(null, null, null, boundValue));
		Assert.Equal("BadRequest", view.ViewName);
		Assert.Equal(StatusCodes.Status400BadRequest, controller.Response.StatusCode);
		var model = Assert.IsType<ErrorPageViewModel>(view.Model);
		Assert.Equal("/Events", model.ReturnUrl);
	}

	[SqlServerTheory]
	[InlineData(null, 1)]
	[InlineData(0, 1)]
	[InlineData(-3, 1)]
	[InlineData(99, 3)]
	public async Task Index_PageNumbersNormalizeAgainstFilteredTotal(int? requestedPage, int expectedPage)
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using (var arrange = database.CreateContext())
		{
			await SeedPracticeEventsAsync(arrange, now, 27);
		}

		await using var verify = database.CreateContext();
		var controller = CreateController(verify, clock);
		var view = Assert.IsType<ViewResult>(await controller.Index(null, null, requestedPage, null));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);
		Assert.Equal(expectedPage, model.CurrentPage);
		Assert.Equal(3, model.TotalPages);
		Assert.Equal(expectedPage == 3 ? 7 : 10, model.Events.Count);
	}

	[SqlServerFact]
	public async Task Index_ZeroMatches_ReturnsEmptyModelWithPageOne()
	{
		var clock = FixedClock();
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using var context = database.CreateContext();
		var controller = CreateController(context, clock);
		var view = Assert.IsType<ViewResult>(await controller.Index("nothing-matches", null, 5, null));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);
		Assert.Empty(model.Events);
		Assert.Equal(0, model.TotalCount);
		Assert.Equal(0, model.TotalPages);
		Assert.Equal(1, model.CurrentPage);
	}

	[SqlServerFact]
	public async Task Index_ReturnsPublishedUpcomingEventsInChronologicalOrder()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		Assert.Equal(new DateTime(2026, 4, 15, 12, 0, 0), now);
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		int sameTimeAId;
		int sameTimeBId;
		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Academic" };
			var organizer = new ApplicationUser
			{
				Id = "catalog-test-organizer", DisplayName = "Campus Events Office"
			};
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();

			var sameTimeA = MakeEvent("Same-Time A", EventStatus.Published, now.AddDays(3), category.Id, organizer.Id);
			var sameTimeB = MakeEvent("Same-Time B", EventStatus.Published, now.AddDays(3), category.Id, organizer.Id);
			arrange.Events.AddRange(
				MakeEvent("Later Workshop", EventStatus.Published, now.AddDays(10), category.Id, organizer.Id),
				MakeEvent("Earlier Seminar", EventStatus.Published, now.AddDays(2), category.Id, organizer.Id),
				sameTimeB,
				sameTimeA,
				MakeEvent("Starts Now", EventStatus.Published, now, category.Id, organizer.Id),
				MakeEvent("Draft Planning", EventStatus.Draft, now.AddDays(3), category.Id, organizer.Id),
				MakeEvent("Cancelled Mixer", EventStatus.Cancelled, now.AddDays(4), category.Id, organizer.Id),
				MakeEvent("Past Panel", EventStatus.Published, now.AddDays(-2), category.Id, organizer.Id));
			await arrange.SaveChangesAsync();
			sameTimeAId = sameTimeA.Id;
			sameTimeBId = sameTimeB.Id;
		}

		await using var verify = database.CreateContext();
		var controller = CreateController(verify, clock);
		var view = Assert.IsType<ViewResult>(await controller.Index(null, null, null, null));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);
		var events = model.Events;

		var expectedTiedOrder = new[] { (Id: sameTimeAId, Title: "Same-Time A"),
			(Id: sameTimeBId, Title: "Same-Time B") }.OrderBy(item => item.Id).ToArray();
		var expectedTitles = new[] { "Earlier Seminar", expectedTiedOrder[0].Title,
			expectedTiedOrder[1].Title, "Later Workshop" };
		Assert.Equal(expectedTitles, events.Select(item => item.Title));
		Assert.Equal(expectedTiedOrder.Select(item => item.Id), events.Skip(1).Take(2).Select(item => item.Id));
		Assert.All(events, item => Assert.Equal(EventStatus.Published, item.Status));
		Assert.All(events, item => Assert.Equal("Academic", item.Category.Name));
	}

	[SqlServerFact]
	public async Task Details_DraftOrMissing_ReturnsEventNotFoundWith404()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		int draftId;

		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Social" };
			var organizer = new ApplicationUser
			{
				Id = "details-test-organizer", DisplayName = "Student Activities"
			};
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();
			var draft = MakeEvent("Unpublished Mixer", EventStatus.Draft, now.AddDays(5), category.Id, organizer.Id);
			arrange.Events.Add(draft);
			await arrange.SaveChangesAsync();
			draftId = draft.Id;
		}

		await using var verify = database.CreateContext();
		foreach (int requestedId in new[] { draftId, int.MaxValue })
		{
			var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock, null!)
			{
				ControllerContext = new ControllerContext
				{
					HttpContext = new DefaultHttpContext()
				}
			};
			var result = Assert.IsType<ViewResult>(await controller.Details(requestedId));
			Assert.Equal("EventNotFound", result.ViewName);
			Assert.Equal(StatusCodes.Status404NotFound, controller.Response.StatusCode);
		}
	}

	[SqlServerFact]
	public async Task Details_PublishedEvent_ReturnsEventWithCategoryAndOrganizer()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		int eventId;

		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Career" };
			var organizer = new ApplicationUser { Id = "published-details-organizer", DisplayName = "Career Office" };
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();
			var published = MakeEvent("Resume Clinic", EventStatus.Published, now.AddDays(5), category.Id, organizer.Id);
			arrange.Events.Add(published);
			await arrange.SaveChangesAsync();
			eventId = published.Id;
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock, null!)
		{
			ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
		};
		var view = Assert.IsType<ViewResult>(await controller.Details(eventId));
		var model = Assert.IsType<EventDetailsViewModel>(view.Model);
		Assert.Equal(eventId, model.EventItem.Id);
		Assert.Equal("Career", model.EventItem.Category.Name);
		Assert.Equal("Career Office", model.EventItem.Organizer.DisplayName);
		Assert.Equal(0, model.CurrentRegistrationCount);
		Assert.Equal(model.EventItem.Capacity, model.RemainingCapacity);
	}

	[SqlServerFact]
	public async Task SaveChanges_ZeroCapacityEvent_IsRejectedBySqlServer()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Academic" };
			var organizer = new ApplicationUser { Id = "capacity-organizer", DisplayName = "Registrar" };
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();

			var invalid = MakeEvent("Zero Capacity", EventStatus.Published, now.AddDays(5), category.Id, organizer.Id);
			invalid.Capacity = 0;
			arrange.Events.Add(invalid);
			await Assert.ThrowsAsync<DbUpdateException>(() => arrange.SaveChangesAsync());
		}

		await using var verify = database.CreateContext();
		Assert.False(await verify.Events.AnyAsync(item => item.Title == "Zero Capacity"));
	}
}
