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

    public UserInvitationService(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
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

        bool ownsTransaction = _context.Database.CurrentTransaction == null;

        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;

        var administrator = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == createdByUserId,
                cancellationToken);

        if (administrator == null ||
            administrator.IsDeleted ||
            !administrator.EmailConfirmed ||
            string.IsNullOrWhiteSpace(administrator.PasswordHash))
        {
            throw new UnauthorizedAccessException("A valid administrator account is required.");
        }

        bool isAdministrator =
            await _userManager.IsInRoleAsync(
                administrator,
                "Admin");

        if (!isAdministrator)
        {
            throw new UnauthorizedAccessException("Only administrators can create invitations.");
        }

        var user = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user == null)
        {
            throw new InvalidOperationException("The employee account does not exist.");
        }

        if (user.IsDeleted)
        {
            throw new InvalidOperationException("Removed users cannot receive invitations.");
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            throw new InvalidOperationException("The employee does not have an email address.");
        }

        if (user.EmailConfirmed || !string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            throw new InvalidOperationException("This account has already been configured.");
        }

        DateTime now = DateTime.UtcNow;

        DateTime expiresAt = now.AddHours(InvitationExpirationHours);

        // Revoke all previous outstanding invitations.
        await _context.UserInvitation
            .Where(x =>
                x.UserID == userId &&
                x.AcceptedAt == null &&
                x.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.RevokedAt, (DateTime?)now),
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

        await _context.SaveChangesAsync(cancellationToken);

        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return new InvitationCreationResult(invitation.UserInvitationID, token, expiresAt);
    }
    public async Task<InvitationValidationResult> ValidateInvitationAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (!IsValidTokenFormat(token))
        {
            return InvitationValidationResult.Invalid("InvalidToken");
        }

        string tokenHash = HashToken(token!);

        var invitation = await _context.UserInvitation.AsNoTracking().SingleOrDefaultAsync( x => x.TokenHash == tokenHash,cancellationToken);

        if (invitation == null)
        {
            return InvitationValidationResult.Invalid( "InvalidToken");
        }

        if (invitation.AcceptedAt.HasValue)
        {
            return InvitationValidationResult.Invalid( "AlreadyAccepted");
        }

        if (invitation.RevokedAt.HasValue)
        {
            return InvitationValidationResult.Invalid( "Revoked");
        }

        DateTime now = DateTime.UtcNow;

        if (invitation.ExpiresAt <= now)
        {
            return InvitationValidationResult.Invalid("Expired");
        }

        if (invitation.CreatedAt > now)
        {
            return InvitationValidationResult.Invalid("InvalidTimestamp");
        }

        var user = await _context.Users.AsNoTracking().SingleOrDefaultAsync( x => x.Id == invitation.UserID, cancellationToken);

        if (user == null)
        {
            return InvitationValidationResult.Invalid("UserNotFound");
        }

        if (user.IsDeleted)
        {
            return InvitationValidationResult.Invalid("UserRemoved");
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            return InvitationValidationResult.Invalid("InvalidAccount");
        }

        if (user.EmailConfirmed || !string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            return InvitationValidationResult.Invalid( "AccountAlreadyConfigured");
        }

        var roles = await _userManager.GetRolesAsync(user);

        if (roles.Count == 0)
        {
            return InvitationValidationResult.Invalid("NoAssignedRoles");
        }

        return InvitationValidationResult.Valid( invitation.UserInvitationID, user.Id, invitation.ExpiresAt);
    }
    public async Task<InvitationAcceptanceResult> AcceptInvitationAsync(string? token, string? password, CancellationToken cancellationToken = default)
    {
        // Reject malformed invitation tokens.

         if (!IsValidTokenFormat(token))
        {
            return InvitationAcceptanceResult.Failure( "InvalidToken");
        }

        // Reject missing or excessively long passwords.

        if (string.IsNullOrWhiteSpace(password) ||
        password.Length > 256)
        {
            return InvitationAcceptanceResult.Failure( "InvalidPassword",
            new[]
                {
                    "Enter a valid password of no more than 256 characters."
                });
        }

        // Acceptance must own its transaction.

        if (_context.Database.CurrentTransaction != null)
        {
            throw new InvalidOperationException("Invitation acceptance requires its own transaction.");
        }

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            // Revalidate the invitation inside the transaction.

            var validation = await ValidateInvitationAsync(token, cancellationToken);

            if (!validation.IsValid)
            {
                return InvitationAcceptanceResult.Failure(validation.FailureReason ?? "InvalidToken");
        }

        if (!validation.InvitationID.HasValue ||
            string.IsNullOrWhiteSpace(validation.UserID))
        {
            return InvitationAcceptanceResult.Failure("InvalidToken");
        }

        // Load the employee account.

        var user = await _context.Users.SingleOrDefaultAsync(x => x.Id == validation.UserID, cancellationToken);

        if (user == null)
        {
            return InvitationAcceptanceResult.Failure("UserNotFound");
        }

        if (user.IsDeleted)
        {
            return InvitationAcceptanceResult.Failure(
                "UserRemoved");
        }

        if (user.EmailConfirmed ||
            !string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            return InvitationAcceptanceResult.Failure(
                "AccountAlreadyConfigured");
        }

        // Create the employee's password using Identity.

        var passwordResult =
            await _userManager.AddPasswordAsync(
                user,
                password);

        if (!passwordResult.Succeeded)
        {
            await transaction.RollbackAsync(
                cancellationToken);

            _context.ChangeTracker.Clear();

            var passwordErrors = passwordResult.Errors
                .Where(x => x.Code.StartsWith(
                    "Password",
                    StringComparison.Ordinal))
                .Select(x => x.Description)
                .ToArray();

            if (passwordErrors.Length > 0)
            {
                return InvitationAcceptanceResult.Failure(
                    "InvalidPassword",
                    passwordErrors);
            }

            return InvitationAcceptanceResult.Failure(
                "ActivationFailed");
        }

        // Confirm the employee's email address.

        user.EmailConfirmed = true;

        var updateResult =
            await _userManager.UpdateAsync(user);

        if (!updateResult.Succeeded)
        {
            await transaction.RollbackAsync(
                cancellationToken);

            _context.ChangeTracker.Clear();

            return InvitationAcceptanceResult.Failure(
                "ActivationFailed");
        }

        // Use actual UTC time, not simulation time.

        DateTime acceptedAt = DateTime.UtcNow;

        string tokenHash = HashToken(token!);

        // Consume the invitation only if it remains valid.

        int updatedCount = await _context.UserInvitation
            .Where(x =>
                x.UserInvitationID == validation.InvitationID.Value &&
                x.UserID == user.Id &&
                x.TokenHash == tokenHash &&
                x.AcceptedAt == null &&
                x.RevokedAt == null &&
                x.CreatedAt <= acceptedAt &&
                x.ExpiresAt > acceptedAt)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.AcceptedAt,
                    (DateTime?)acceptedAt),
                cancellationToken);

        if (updatedCount != 1)
        {
            await transaction.RollbackAsync(
                cancellationToken);

            _context.ChangeTracker.Clear();

            return InvitationAcceptanceResult.Failure(
                "InvalidToken");
        }

        // Commit all activation changes together.

        await transaction.CommitAsync(
            cancellationToken);

        return InvitationAcceptanceResult.Success(
            user.Id);
        }
        catch (OperationCanceledException)
        {
            _context.ChangeTracker.Clear();

        throw;
        }
        catch (Exception)
        {
            _context.ChangeTracker.Clear();

            return InvitationAcceptanceResult.Failure("ActivationFailed");
        }
    }
    public async Task<int> RevokeInvitationsAsync( string userId, string revokedByUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("User ID is required.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(revokedByUserId))
        {
            throw new ArgumentException("Administrator ID is required.", nameof(revokedByUserId));
        }

        await using var transaction = await _context.Database.BeginTransactionAsync( cancellationToken);

        var administrator = await _context.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == revokedByUserId, cancellationToken);

        if (administrator == null || administrator.IsDeleted || !administrator.EmailConfirmed ||
            string.IsNullOrWhiteSpace(administrator.PasswordHash))
        {
            throw new UnauthorizedAccessException("A valid administrator account is required.");
        }

        bool isAdministrator = await _userManager.IsInRoleAsync(administrator, "Admin");

        if (!isAdministrator)
        {
            throw new UnauthorizedAccessException("Only administrators can revoke invitations.");
        }

        bool userExists = await _context.Users.AnyAsync(x => x.Id == userId, cancellationToken);

        if (!userExists)
        {
            throw new InvalidOperationException("The employee account does not exist.");
        }

        DateTime now = DateTime.UtcNow;

        int revokedCount = await _context.UserInvitation
            .Where(x =>
            x.UserID == userId &&
            x.AcceptedAt == null &&
            x.RevokedAt == null)
            .ExecuteUpdateAsync(
            setters => setters.SetProperty(
                x => x.RevokedAt,
                (DateTime?)now),
            cancellationToken);

        await transaction.CommitAsync( cancellationToken);

        return revokedCount;
    }
    private static bool IsValidTokenFormat(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length != 43)
        {
            return false;
        }

        foreach (char character in token)
        {
            bool isValidCharacter =
                (character >= 'A' && character <= 'Z') ||
                (character >= 'a' && character <= 'z') ||
                (character >= '0' && character <= '9') ||
                character == '-' || character == '_';

            if (!isValidCharacter)
            {
                return false;
            }
        }

        try
        {
            byte[] decodedToken = WebEncoders.Base64UrlDecode(token);

            return decodedToken.Length == TokenSizeBytes && string.Equals( WebEncoders.Base64UrlEncode(decodedToken), token, StringComparison.Ordinal);
        }
            catch (FormatException)
        {
            return false;
        }
    }

    private static string GenerateSecureToken()
    {
        byte[] tokenBytes = RandomNumberGenerator.GetBytes(TokenSizeBytes);

        return WebEncoders.Base64UrlEncode(tokenBytes);
    }

    private static string HashToken(string token)
    {
        byte[] tokenBytes =  Encoding.UTF8.GetBytes(token);

        byte[] hashBytes = SHA256.HashData(tokenBytes);

        return Convert.ToHexString(hashBytes);
    }
}

public sealed class InvitationCreationResult
{
    public int InvitationID { get; }
    public string Token { get; }
    public DateTime ExpiresAt { get; }
    public InvitationCreationResult(int invitationID, string token, DateTime expiresAt)
    {
        InvitationID = invitationID;
        Token = token;
        ExpiresAt = expiresAt;
    }
}