using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CampusEvents.Data;

public enum BootstrapOutcome
{
	NotRequested,
	AdministratorGranted,
	AdministratorAlreadyExists,
	AccountNotFound
}

/// <summary>
/// Safe production Administrator bootstrap (Lesson 10). There is NO endpoint and NO password in
/// configuration: the person first registers an ordinary account on the live site, then the
/// deployment operator sets the app setting <c>Bootstrap__AdministratorEmail</c> to that email and
/// restarts the Web App. On startup the roles are ensured and, ONLY while no Administrator exists yet,
/// that existing account receives the Administrator role. The operator removes the setting afterwards.
/// </summary>
public static class ProductionBootstrap
{
	public const string SettingName = "Bootstrap:AdministratorEmail";

	public static async Task<BootstrapOutcome> RunAsync(IServiceProvider services, string? administratorEmail, ILogger logger)
	{
		if (string.IsNullOrWhiteSpace(administratorEmail))
		{
			return BootstrapOutcome.NotRequested;
		}

		var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
		var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

		foreach (var role in new[] { RoleNames.Organizer, RoleNames.Administrator })
		{
			if (!await roleManager.RoleExistsAsync(role))
			{
				var created = await roleManager.CreateAsync(new IdentityRole(role));
				if (!created.Succeeded)
				{
					throw new InvalidOperationException($"Bootstrap could not create the {role} role.");
				}
			}
		}

		// Never a second, silent Administrator: once one exists, role changes go through /AdminUsers.
		if ((await userManager.GetUsersInRoleAsync(RoleNames.Administrator)).Count > 0)
		{
			logger.LogWarning("Administrator bootstrap skipped: an Administrator already exists. Remove the {Setting} setting.", SettingName);
			return BootstrapOutcome.AdministratorAlreadyExists;
		}

		// The account must already exist (registered by its owner with their own password).
		var user = await userManager.FindByEmailAsync(administratorEmail.Trim());
		if (user is null)
		{
			logger.LogWarning("Administrator bootstrap skipped: no registered account matches the configured email.");
			return BootstrapOutcome.AccountNotFound;
		}

		var granted = await userManager.AddToRoleAsync(user, RoleNames.Administrator);
		if (!granted.Succeeded)
		{
			throw new InvalidOperationException("Bootstrap could not grant the Administrator role.");
		}

		// Bounded security event: stable ID only, no email.
		logger.LogInformation("Security action {Action} by {ActorId} on {TargetType}/{TargetId}: {Outcome}",
			"AdministratorBootstrap", "deployment-operator", "User", user.Id, "Succeeded");
		return BootstrapOutcome.AdministratorGranted;
	}
}
