using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Collections.Concurrent;
using CampusEvents.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CampusEvents.Tests;

public class HardeningHttpTests
{
	private sealed class CapturingLoggerProvider : ILoggerProvider
	{
		public ConcurrentQueue<string> Messages { get; } = new();
		public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Messages);
		public void Dispose() { }

		private sealed class CapturingLogger(string category, ConcurrentQueue<string> sink) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
			public bool IsEnabled(LogLevel logLevel) => true;
			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
				Func<TState, Exception?, string> formatter)
			{
				if (category.Contains("HttpLogging")) sink.Enqueue(formatter(state, exception));
			}
		}
	}

	[SqlServerFact]
	public async Task AccountPost_ExceedingBudget_Returns429_AndRejectedCreateDoesNotPersist()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock());
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);

		HttpStatusCode last = HttpStatusCode.OK;
		for (var attempt = 1; attempt <= 6; attempt++)
		{
			var token = await AuthenticationHttpTests.AntiforgeryTokenAsync(browser, "/Account/Register");
			using var response = await browser.PostAsync("/Account/Register", new FormUrlEncodedContent(
				new Dictionary<string, string>
				{
					["DisplayName"] = "Flood", ["Email"] = $"flood{attempt}@example.test",
					["Password"] = AuthenticationHttpTests.ParticipantPassword,
					["ConfirmPassword"] = AuthenticationHttpTests.ParticipantPassword,
					["__RequestVerificationToken"] = token
				}));
			last = response.StatusCode;
			if (attempt <= 5) Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
			else Assert.Contains("Too many attempts", await response.Content.ReadAsStringAsync());
		}

		Assert.Equal(HttpStatusCode.TooManyRequests, last);
		using var scope = host.Services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		Assert.Equal(5, await context.Users.CountAsync());
		Assert.False(await context.Users.AnyAsync(u => u.Email == "flood6@example.test"));
	}

	[SqlServerFact]
	public async Task UnexpectedFault_ReturnsGeneric500_WithoutLeakingDetails_AndLogsAreMetadataOnly()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var logs = new CapturingLoggerProvider();
		using var host = AuthenticationHttpTests.CreateHost(database, AuthenticationHttpTests.FixedClock())
			.WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
			{
				logging.AddProvider(logs);
				logging.AddFilter("Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware", LogLevel.Information);
			}));
		using var browser = AuthenticationHttpTests.CreateBrowserClient(host);

		using var fault = await browser.GetAsync("/__test-only/fault?token=secret-query-value");
		Assert.Equal(HttpStatusCode.InternalServerError, fault.StatusCode);
		var body = await fault.Content.ReadAsStringAsync();
		Assert.DoesNotContain("hunter2", body);
		Assert.DoesNotContain("SECRET-CONNECTION-STRING", body);
		Assert.DoesNotContain("InvalidOperationException", body);

		using var normal = await browser.GetAsync("/Events");
		Assert.Equal(HttpStatusCode.OK, normal.StatusCode);

		var captured = string.Join("\n", logs.Messages);
		Assert.Contains("/Events", captured);
		Assert.DoesNotContain("secret-query-value", captured);
		Assert.DoesNotContain("hunter2", captured);
	}
}
