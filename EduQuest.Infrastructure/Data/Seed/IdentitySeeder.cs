using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EduQuest.Infrastructure.Data.Seed;

/// <summary>
/// Creates the roles and, when configured, the first administrator.
///
/// The administrator is read from configuration (user secrets, environment variables or a
/// non-committed settings file) and is only created while no administrator exists:
///   AdminBootstrap:UserName, AdminBootstrap:Email, AdminBootstrap:Password, AdminBootstrap:DisplayName
/// Credentials are never stored in source code.
/// </summary>
public static class IdentitySeeder
{
    private const string LegacyPlayerRole = "Player";

    public static async Task SeedAsync(
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        await MigrateLegacyPlayersAsync(roleManager, userManager, logger);
        await BootstrapAdministratorAsync(userManager, configuration.GetSection("AdminBootstrap"), logger);
    }

    /// <summary>Accounts created by an earlier version received a "Player" role; they become Students.</summary>
    private static async Task MigrateLegacyPlayersAsync(RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager, ILogger logger)
    {
        if (!await roleManager.RoleExistsAsync(LegacyPlayerRole))
        {
            return;
        }

        foreach (var user in await userManager.GetUsersInRoleAsync(LegacyPlayerRole))
        {
            if (await userManager.IsInRoleAsync(user, Roles.Student) || await userManager.IsInRoleAsync(user, Roles.Admin))
            {
                continue;
            }

            var result = await userManager.AddToRoleAsync(user, Roles.Student);
            if (result.Succeeded)
            {
                logger.LogInformation("Legacy account {UserName} was given the Student role.", user.UserName);
            }
        }
    }

    private static async Task BootstrapAdministratorAsync(UserManager<ApplicationUser> userManager, IConfigurationSection section, ILogger logger)
    {
        if ((await userManager.GetUsersInRoleAsync(Roles.Admin)).Count > 0)
        {
            return;
        }

        var email = section["Email"]?.Trim();
        var password = section["Password"];
        var userName = section["UserName"]?.Trim();
        var displayName = section["DisplayName"]?.Trim();

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "No administrator exists. Configure AdminBootstrap:Email and AdminBootstrap:Password " +
                "(for example with 'dotnet user-secrets') and restart to create one.");
            return;
        }

        userName = string.IsNullOrWhiteSpace(userName) ? email.Split('@')[0] : userName;

        var existing = await userManager.FindByEmailAsync(email) ?? await userManager.FindByNameAsync(userName);
        if (existing is not null)
        {
            if (!string.Equals(section["PromoteExisting"], "true", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning(
                    "An account matching AdminBootstrap ({UserName}) already exists. It was not promoted. " +
                    "Set AdminBootstrap:PromoteExisting=true to promote it.", existing.UserName);
                return;
            }

            await userManager.AddToRoleAsync(existing, Roles.Admin);
            logger.LogInformation("Existing account {UserName} was promoted to administrator.", existing.UserName);
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "EduQuest Administrator" : displayName,
            CreatedAt = DateTime.UtcNow
        };

        var created = await userManager.CreateAsync(admin, password);
        if (!created.Succeeded)
        {
            logger.LogError("The administrator could not be created: {Errors}",
                string.Join(" ", created.Errors.Select(error => error.Description)));
            return;
        }

        await userManager.AddToRoleAsync(admin, Roles.Admin);
        logger.LogInformation("Administrator account {UserName} created from configuration.", admin.UserName);
    }
}
