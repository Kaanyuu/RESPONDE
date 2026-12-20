using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Responde.Models;

namespace Responde.Data;

// Creates the roles and two demo staff accounts the first time the app runs.
// Safe to run on every startup: it only creates what is missing.
public static class IdentitySeeder
{
    private const string DispatcherEmail = "dispatcher@responde.com";
    private const string ResponderEmail = "responder@responde.com";
    private const string AdminEmail = "admin@responde.com";

    public static async Task SeedAsync(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");
        var config = services.GetRequiredService<IConfiguration>();
        var db = services.GetRequiredService<AppDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = services.GetRequiredService<UserManager<IdentityUser<Guid>>>();

        // Roles: Dispatcher, Responder, Admin (same names as the UserRole enum)
        foreach (var role in Enum.GetNames<UserRole>())
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole<Guid>(role));
        }

        // Demo accounts. The password is NOT in the code: it comes from user-secrets.
        var password = config["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DefaultPassword is not set, so the demo staff accounts were not created.");
            return;
        }

        var alphaTeam = await db.RescueTeams.FirstOrDefaultAsync(t => t.TeamName == "Alpha Team");

        await EnsureStaffAsync(userManager, db, logger, DispatcherEmail, password,
            "Demo Dispatcher", UserRole.Dispatcher, teamId: null);

        await EnsureStaffAsync(userManager, db, logger, ResponderEmail, password,
            "Demo Responder", UserRole.Responder, alphaTeam?.TeamId);

        await EnsureStaffAsync(userManager, db, logger, AdminEmail, password,
            "System Administrator", UserRole.Admin, teamId: null);
    }

    private static async Task EnsureStaffAsync(
        UserManager<IdentityUser<Guid>> userManager,
        AppDbContext db,
        ILogger logger,
        string email,
        string password,
        string fullName,
        UserRole role,
        int? teamId)
    {
        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            user = new IdentityUser<Guid>
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogError("Could not create {Email}: {Errors}", email,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return;
            }
        }

        if (!await userManager.IsInRoleAsync(user, role.ToString()))
            await userManager.AddToRoleAsync(user, role.ToString());

        // The profile row holds the app-specific data (name, role, team)
        if (!await db.UserProfiles.AnyAsync(p => p.UserId == user.Id))
        {
            db.UserProfiles.Add(new UserProfile
            {
                UserId = user.Id,
                FullName = fullName,
                Role = role,
                TeamId = teamId
            });
            await db.SaveChangesAsync();
        }
    }
}