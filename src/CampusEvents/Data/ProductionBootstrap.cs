using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Data;

/// <summary>
/// Hosted-environment bootstrap. It always makes sure the Organizer and Administrator roles exist,
/// because Administrators can only grant Organizer membership when the role row is present.
///
/// It creates the first Administrator only when the operator supplies
/// Bootstrap:AdministratorEmail and Bootstrap:AdministratorPassword as protected host settings.
/// There is no HTTP endpoint. The operator removes both settings after the first successful start.
/// An existing account keeps its password; the bootstrap only adds the Administrator role.
/// </summary>
public static class ProductionBootstrap
{
	public static async Task RunAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
	{
		var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
		var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

		foreach (var roleName in new[] { RoleNames.Administrator, RoleNames.Organizer })
		{
			if (!await roleManager.RoleExistsAsync(roleName))
			{
				var created = await roleManager.CreateAsync(new IdentityRole(roleName));
				EnsureSucceeded(created, $"creating role '{roleName}'");
			}
		}

		var email = configuration["Bootstrap:AdministratorEmail"];
		var password = configuration["Bootstrap:AdministratorPassword"];

		if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
		{
			return;
		}

		var user = await userManager.FindByEmailAsync(email);

		if (user is null)
		{
			user = new ApplicationUser
			{
				UserName = email,
				Email = email,
				DisplayName = configuration["Bootstrap:AdministratorDisplayName"] ?? "CEMS Administrator"
			};

			EnsureSucceeded(await userManager.CreateAsync(user, password), "creating the bootstrap Administrator");
		}

		if (!await userManager.IsInRoleAsync(user, RoleNames.Administrator))
		{
			EnsureSucceeded(await userManager.AddToRoleAsync(user, RoleNames.Administrator),
				"assigning the bootstrap Administrator role");
		}

		// Never log the password or email; the user id is enough to correlate.
		logger.LogWarning(
			"Bootstrap Administrator ensured for user {UserId}. Remove the Bootstrap:* settings from the host now.",
			user.Id);
	}

	private static void EnsureSucceeded(IdentityResult result, string operation)
	{
		if (result.Succeeded)
		{
			return;
		}

		var descriptions = string.Join("; ", result.Errors.Select(error => error.Description));
		throw new InvalidOperationException($"Production bootstrap failed while {operation}: {descriptions}");
	}
}
