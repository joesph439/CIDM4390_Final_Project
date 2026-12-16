using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Services;

public class PasswordRecoveryService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    public PasswordRecoveryService(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // Determine whether an employee is eligible
    // for password recovery.

    public bool IsEligible(ApplicationUser? user)
    {
        if (user == null)
        {
            return false;
        }

        if (user.IsDeleted)
        {
            return false;
        }

        if (!user.EmailConfirmed)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            return false;
        }

        return true;
    }

    // Retrieve an eligible employee using their email.

    public async Task<ApplicationUser?> GetEligibleUserAsync(string? email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        email = email.Trim();

        if (email.Length > 256)
        {
            return null;
        }

        string? normalizedEmail = _userManager.NormalizeEmail(email);

        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            return null;
        }

        var matchingUsers = await _context.Users
            .AsNoTracking()
            .Where(x => x.NormalizedEmail == normalizedEmail)
            .Take(2)
            .ToListAsync(cancellationToken);

        // Reject missing or ambiguous accounts.

        if (matchingUsers.Count != 1)
        {
            return null;
        }

        var user = matchingUsers[0];

        if (!IsEligible(user))
        {
            return null;
        }

        return user;
    }
}