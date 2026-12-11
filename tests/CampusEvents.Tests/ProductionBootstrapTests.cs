using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static CampusEvents.Tests.CemsTestHost;

namespace CampusEvents.Tests;

/// <summary>Lesson 10: safe production Administrator bootstrap (no endpoint, no password in configuration).</summary>
public class ProductionBootstrapTests
{
	private static async Task<BootstrapOutcome> RunAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host, string? email)
	{
		using var scope = host.Services.CreateScope();
		return await ProductionBootstrap.RunAsync(scope.ServiceProvider, email, NullLogger.Instance);
	}

	[Fact]
	public async Task ExistingAccount_WithNoAdministrator_BecomesAdministratorOnly()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());
		var userId = await CreateUserAsync(host, "first.admin@example.test");

		Assert.Equal(BootstrapOutcome.AdministratorGranted, await RunAsync(host, " first.admin@example.test "));

		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		var user = await users.FindByIdAsync(userId);
		Assert.True(await users.IsInRoleAsync(user!, RoleNames.Administrator));
		Assert.False(await users.IsInRoleAsync(user!, RoleNames.Organizer)); // Organizer is granted separately.
		Assert.True(await roles.RoleExistsAsync(RoleNames.Organizer));      // Needed by /AdminUsers.
	}

	[Fact]
	public async Task SecondRun_WhenAdministratorExists_ChangesNothing()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());
		await CreateUserAsync(host, "existing.admin@example.test", RoleNames.Administrator);
		var otherId = await CreateUserAsync(host, "someone.else@example.test");

		Assert.Equal(BootstrapOutcome.AdministratorAlreadyExists, await RunAsync(host, "someone.else@example.test"));

		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		Assert.False(await users.IsInRoleAsync((await users.FindByIdAsync(otherId))!, RoleNames.Administrator));
	}

	[Fact]
	public async Task UnknownEmail_CreatesNoAccount()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());

		Assert.Equal(BootstrapOutcome.AccountNotFound, await RunAsync(host, "nobody@example.test"));

		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		Assert.Null(await users.FindByEmailAsync("nobody@example.test"));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public async Task MissingSetting_DoesNothing(string? email)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = Create(database, FixedClock());

		Assert.Equal(BootstrapOutcome.NotRequested, await RunAsync(host, email));

		using var scope = host.Services.CreateScope();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		Assert.False(await roles.RoleExistsAsync(RoleNames.Administrator));
	}
}
