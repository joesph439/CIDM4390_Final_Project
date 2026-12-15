using System.Security.Cryptography;
using System.Text;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Services;

public class UserInvitationService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    private const int TokenSizeBytes = 32;
    private const int InvitationExpirationHours = 24;

    public UserInvitationService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<InvitationCreationResult> CreateInvitationAsync(
        string userId,
        string createdByUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException(
                "User ID is required.",
                nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(createdByUserId))
        {
            throw new ArgumentException(
                "Administrator ID is required.",
                nameof(createdByUserId));
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                cancellationToken);

        var administrator = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == createdByUserId,
                cancellationToken);

        if (administrator == null ||
            administrator.IsDeleted ||
            !administrator.EmailConfirmed)
        {
            throw new UnauthorizedAccessException(
                "A valid administrator account is required.");
        }

        bool isAdministrator =
            await _userManager.IsInRoleAsync(
                administrator,
                "Admin");

        if (!isAdministrator)
        {
            throw new UnauthorizedAccessException(
                "Only administrators can create invitations.");
        }

        var user = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == userId,
                cancellationToken);

        if (user == null)
        {
            throw new InvalidOperationException(
                "The employee account does not exist.");
        }

        if (user.IsDeleted)
        {
            throw new InvalidOperationException(
                "Removed users cannot receive invitations.");
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            throw new InvalidOperationException(
                "The employee does not have an email address.");
        }

        if (user.EmailConfirmed ||
            !string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            throw new InvalidOperationException(
                "This account has already been configured.");
        }

        DateTime now = DateTime.UtcNow;

        DateTime expiresAt =
            now.AddHours(InvitationExpirationHours);

        // Revoke all previous outstanding invitations.
        await _context.UserInvitation
            .Where(x =>
                x.UserID == userId &&
                x.AcceptedAt == null &&
                x.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.RevokedAt,
                        (DateTime?)now),
                cancellationToken);

        // Generate the original secure token.
        string token = GenerateSecureToken();

        // Store only its SHA-256 hash.
        string tokenHash = HashToken(token);

        var invitation = new UserInvitation
        {
            UserID = userId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = expiresAt,
            AcceptedAt = null,
            RevokedAt = null,
            CreatedByUserID = createdByUserId
        };

        _context.UserInvitation.Add(invitation);

        await _context.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return new InvitationCreationResult(
            invitation.UserInvitationID,
            token,
            expiresAt);
    }

    private static string GenerateSecureToken()
    {
        byte[] tokenBytes =
            RandomNumberGenerator.GetBytes(TokenSizeBytes);

        return WebEncoders.Base64UrlEncode(tokenBytes);
    }

    private static string HashToken(string token)
    {
        byte[] tokenBytes =
            Encoding.UTF8.GetBytes(token);

        byte[] hashBytes =
            SHA256.HashData(tokenBytes);

        return Convert.ToHexString(hashBytes);
    }
}

public sealed class InvitationCreationResult
{
    public int InvitationID { get; }

    public string Token { get; }

    public DateTime ExpiresAt { get; }

    public InvitationCreationResult(
        int invitationID,
        string token,
        DateTime expiresAt)
    {
        InvitationID = invitationID;
        Token = token;
        ExpiresAt = expiresAt;
    }
}