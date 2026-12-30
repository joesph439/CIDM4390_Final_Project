using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace HeavyEquipmentMonitoring.Services;

public static class RoleSeeder
{
    // CREATE APPLICATION ROLES

    public static async Task SeedRolesAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        string[] roles =
        {
            "Admin",
            "Office Staff",
            "Supervisor",
            "Mechanic",
            "Operator"
        };

        foreach (string role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync( new IdentityRole(role));

                if (!result.Succeeded)
                {
                    string errors = string.Join( ", ", result.Errors.Select(e => e.Description));

                    throw new InvalidOperationException($"Failed to create role '{role}': {errors}");
                }
            }
        }
    }

    // ASSIGN FIRST ADMINISTRATOR

    public static async Task SeedAdminAsync(IServiceProvider serviceProvider, string? adminEmail)
    {
        if (string.IsNullOrWhiteSpace(adminEmail))
        {
            return;
        }

        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var existingAdmins = await userManager.GetUsersInRoleAsync("Admin");

        // DO NOT REASSIGN ADMIN IF ONE ALREADY EXISTS

        if (existingAdmins.Any(u => !u.IsDeleted && u.EmailConfirmed && !string.IsNullOrWhiteSpace(u.PasswordHash)))
        {
            return;
        }

        var adminUser = await userManager.FindByEmailAsync(adminEmail.Trim());

        if (adminUser == null)
        {
            throw new InvalidOperationException("The configured Admin account does not exist.");
        }

        if (adminUser.IsDeleted || !adminUser.EmailConfirmed || string.IsNullOrWhiteSpace(adminUser.PasswordHash))
        {
            throw new InvalidOperationException("The bootstrap Admin account must be active " + "and have a confirmed email and password.");
        }

        if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
        {
            var result =
                await userManager.AddToRoleAsync(adminUser, "Admin");

            if (!result.Succeeded)
            {
                string errors = string.Join(", ", result.Errors.Select(e => e.Description));

                throw new InvalidOperationException($"Failed to assign Admin role: {errors}");
            }

            var stampResult = await userManager.UpdateSecurityStampAsync(adminUser);

            if (!stampResult.Succeeded)
            {
                throw new InvalidOperationException("Failed to refresh bootstrap Admin authentication.");
            }
        }
    }
}