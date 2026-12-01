using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
// The application's wall-clock zone comes from configuration (Application:TimeZoneId); unset = host zone.
builder.Services.AddSingleton<TimeProvider>(
	ConfiguredTimeZoneTimeProvider.Create(builder.Configuration["Application:TimeZoneId"]));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
	?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
	options.User.RequireUniqueEmail = true;
	options.Password.RequiredLength = 8;
	options.Password.RequireDigit = true;
	options.Password.RequireLowercase = true;
	options.Password.RequireUppercase = true;
	options.Password.RequireNonAlphanumeric = false;
	options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
	options.LoginPath = "/Account/Login";
	options.AccessDeniedPath = "/Account/AccessDenied";
	options.Cookie.HttpOnly = true;
	options.Cookie.SameSite = SameSiteMode.Lax;
	options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
		? CookieSecurePolicy.SameAsRequest
		: CookieSecurePolicy.Always;
	options.ExpireTimeSpan = TimeSpan.FromHours(8);
	options.SlidingExpiration = true;
});

// Persist the Data Protection key ring when a protected location is configured, so sessions survive restarts.
var keyRingPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keyRingPath))
{
	builder.Services.AddDataProtection()
		.SetApplicationName("CampusEvents")
		.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
}

// Bounded abuse prevention for the public account forms. Lab values; operators tune them.
builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

	options.AddPolicy("account-post", context =>
		RateLimitPartition.GetFixedWindowLimiter(
			partitionKey: $"{context.Request.Path.Value?.ToLowerInvariant()}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
			factory: _ => new FixedWindowRateLimiterOptions
			{
				PermitLimit = 5,
				Window = TimeSpan.FromMinutes(1),
				QueueLimit = 0,
				AutoReplenishment = true
			}));

	options.OnRejected = async (context, cancellationToken) =>
	{
		context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
		if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
		{
			context.HttpContext.Response.Headers["Retry-After"] =
				Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
		}
		await context.HttpContext.Response.WriteAsync(
			"Too many attempts. Please try again later.", cancellationToken);
	};
});

// Metadata-only HTTP logging: no headers, cookies, query strings, or bodies.
builder.Services.AddHttpLogging(options =>
{
	options.LoggingFields =
		HttpLoggingFields.RequestMethod |
		HttpLoggingFields.RequestPath |
		HttpLoggingFields.ResponseStatusCode |
		HttpLoggingFields.Duration;
	options.CombineLogs = true;
});

builder.Services.AddScoped<RegistrationService>();

var app = builder.Build();

app.UseHttpLogging();

if (!app.Environment.IsDevelopment())
{
	app.UseExceptionHandler("/Home/Error");
	app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();

if (app.Environment.IsDevelopment())
{
	using var scope = app.Services.CreateScope();
	var services = scope.ServiceProvider;
	var context = services.GetRequiredService<ApplicationDbContext>();
	await DbInitializer.SeedAsync(context, services.GetRequiredService<TimeProvider>());
	await IdentitySeedData.SeedAsync(services, builder.Configuration);
}
else if (!app.Environment.IsEnvironment("Testing"))
{
	// Hosted environments: ensure roles exist and optionally create the first Administrator
	// from protected host settings (see Data/ProductionBootstrap.cs). Schema migrations are
	// applied separately by the migration principal, never by the running app.
	using var scope = app.Services.CreateScope();
	var bootstrapLogger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ProductionBootstrap");
	await ProductionBootstrap.RunAsync(scope.ServiceProvider, builder.Configuration, bootstrapLogger);
}

app.Run();

// Allows the existing integration-test project to host the real application.
public partial class Program { }
