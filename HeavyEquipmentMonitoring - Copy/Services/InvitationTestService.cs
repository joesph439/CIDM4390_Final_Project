using System.Security.Cryptography;
using System.Text;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HeavyEquipmentMonitoring.Services;

public class InvitationTestService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UserInvitationService _invitationService;
    private readonly InvitationEmailService _emailService;
    private readonly IWebHostEnvironment _environment;
    private readonly EmailSettings _emailSettings;
    private int _passed;
    private int _failed;

    public InvitationTestService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        UserInvitationService invitationService,
        InvitationEmailService emailService,
        IWebHostEnvironment environment,
        IOptions<EmailSettings> emailSettings)
    {
        _context = context;
        _userManager = userManager;
        _invitationService = invitationService;
        _emailService = emailService;
        _environment = environment;
        _emailSettings = emailSettings.Value;
    }

    public async Task RunTestsAsync()
    {
        if (!_environment.IsDevelopment())
        {
            throw new InvalidOperationException("Invitation testing is restricted to Development.");
        }

        if (_emailSettings.SmtpHost != "127.0.0.1" ||
            _emailSettings.SmtpPort != 1025)
        {
            throw new InvalidOperationException("Testing requires the local Mailpit SMTP server.");
        }

        Console.WriteLine();
        Console.WriteLine("==============================");
        Console.WriteLine(" INVITATION SERVICE TESTING");
        Console.WriteLine("==============================");

        var administrators = await _userManager.GetUsersInRoleAsync("Admin");

        var administrator = administrators.FirstOrDefault(x => !x.IsDeleted && x.EmailConfirmed);

        if (administrator == null)
        {
            throw new InvalidOperationException("No confirmed administrator account found.");
        }

        string email = $"invitation-test-{Guid.NewGuid():N}@example.test";

        var employee = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Invitation",
            LastName = "Test",
            EmailConfirmed = false,
            IsDeleted = false
        };

        var createResult = await _userManager.CreateAsync(employee);

        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException("Unable to create test employee.");
        }

        try
        {
            var roleResult = await _userManager.AddToRoleAsync( employee, "Operator");

            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException("Unable to assign test employee role.");
            }

            Check("Test employee created", true);

            Check("Employee has no password", string.IsNullOrEmpty(employee.PasswordHash));

            Check("Employee email is unconfirmed", !employee.EmailConfirmed);

            // TEST 1: CREATE INVITATION

            var firstInvitation = await _invitationService.CreateInvitationAsync(employee.Id, administrator.Id);

            Check("Invitation generated", firstInvitation.InvitationID > 0);

            Check(
                "Token contains 43 characters",
                firstInvitation.Token.Length == 43);

            var storedInvitation =
                await _context.UserInvitation
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.UserInvitationID ==
                        firstInvitation.InvitationID);

            Check(
                "Token hash contains 64 characters",
                storedInvitation.TokenHash.Length == 64);

            Check(
                "Original token not stored in TokenHash",
                storedInvitation.TokenHash !=
                firstInvitation.Token);

            string expectedHash = Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(
                        firstInvitation.Token)));

            Check(
                "SHA-256 hash matches original token",
                storedInvitation.TokenHash == expectedHash);

            Check(
                "Invitation belongs to correct employee",
                storedInvitation.UserID == employee.Id);

            Check(
                "Creating administrator recorded",
                storedInvitation.CreatedByUserID ==
                administrator.Id);

            Check(
                "Expiration equals 24 hours",
                storedInvitation.ExpiresAt -
                storedInvitation.CreatedAt ==
                TimeSpan.FromHours(24));

            // TEST 2: VALID TOKEN

            var validResult =
                await _invitationService.ValidateInvitationAsync(
                    firstInvitation.Token);

            Check(
                "Valid invitation recognized",
                validResult.IsValid);

            Check(
                "Validation returns correct employee",
                validResult.UserID == employee.Id);

            Check(
                "Validation returns correct invitation ID",
                validResult.InvitationID ==
                firstInvitation.InvitationID);

            // TEST 3: INVALID TOKENS

            var emptyResult =
                await _invitationService.ValidateInvitationAsync(
                    null);

            Check(
                "Empty token rejected",
                !emptyResult.IsValid);

            var invalidResult =
                await _invitationService.ValidateInvitationAsync(
                    "invalid-token");

            Check(
                "Invalid token rejected",
                !invalidResult.IsValid);

            var unknownResult =
                await _invitationService.ValidateInvitationAsync(
                    new string('A', 43));

            Check(
                "Unknown token rejected",
                !unknownResult.IsValid);

            // TEST 4: UNAUTHORIZED CREATION

            bool unauthorizedBlocked = false;

            try
            {
                await _invitationService.CreateInvitationAsync(
                    employee.Id,
                    employee.Id);
            }
            catch (UnauthorizedAccessException)
            {
                unauthorizedBlocked = true;
            }

            Check(
                "Unauthorized invitation creation blocked",
                unauthorizedBlocked);

            // TEST 5: REPLACEMENT INVITATION

            var secondInvitation =
                await _invitationService.CreateInvitationAsync(
                    employee.Id,
                    administrator.Id);

            Check(
                "Replacement token is different",
                firstInvitation.Token !=
                secondInvitation.Token);

            var previousResult =
                await _invitationService.ValidateInvitationAsync(
                    firstInvitation.Token);

            Check(
                "Previous invitation revoked",
                !previousResult.IsValid &&
                previousResult.FailureReason == "Revoked");

            var replacementResult =
                await _invitationService.ValidateInvitationAsync(
                    secondInvitation.Token);

            Check(
                "Replacement invitation is valid",
                replacementResult.IsValid);

            int outstandingCount =
                await _context.UserInvitation.CountAsync(x =>
                    x.UserID == employee.Id &&
                    x.AcceptedAt == null &&
                    x.RevokedAt == null);

            Check(
                "Only one outstanding invitation",
                outstandingCount == 1);

            // TEST 6: MANUAL REVOCATION

            int revokedCount =
                await _invitationService.RevokeInvitationsAsync(
                    employee.Id,
                    administrator.Id);

            Check(
                "One invitation revoked",
                revokedCount == 1);

            var revokedResult =
                await _invitationService.ValidateInvitationAsync(
                    secondInvitation.Token);

            Check(
                "Revoked token rejected",
                !revokedResult.IsValid &&
                revokedResult.FailureReason == "Revoked");

            // TEST 7: EXPIRED INVITATION

            var expiredInvitation =
                await _invitationService.CreateInvitationAsync(
                    employee.Id,
                    administrator.Id);

            DateTime expiredAt =
                DateTime.UtcNow.AddHours(-1);

            DateTime createdAt =
                expiredAt.AddHours(-24);

            await _context.UserInvitation
                .Where(x =>
                    x.UserInvitationID ==
                    expiredInvitation.InvitationID)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.CreatedAt, createdAt)
                    .SetProperty(x => x.ExpiresAt, expiredAt));

            var expiredResult =
                await _invitationService.ValidateInvitationAsync(
                    expiredInvitation.Token);

            Check(
                "Expired invitation rejected",
                !expiredResult.IsValid &&
                expiredResult.FailureReason == "Expired");

            // TEST 8: PREVIOUSLY ACCEPTED INVITATION

            var acceptedInvitation =
                await _invitationService.CreateInvitationAsync(
                    employee.Id,
                    administrator.Id);

            DateTime acceptedAt = DateTime.UtcNow;

            await _context.UserInvitation
                .Where(x =>
                    x.UserInvitationID ==
                    acceptedInvitation.InvitationID)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        x => x.AcceptedAt,
                        (DateTime?)acceptedAt));

            var acceptedResult =
                await _invitationService.ValidateInvitationAsync(
                    acceptedInvitation.Token);

            Check(
                "Previously accepted invitation rejected",
                !acceptedResult.IsValid &&
                acceptedResult.FailureReason ==
                "AlreadyAccepted");

            // TEST 9: EMAIL DELIVERY

            var emailInvitation =
                await _invitationService.CreateInvitationAsync(
                    employee.Id,
                    administrator.Id);

            await _emailService.SendInvitationAsync(
                employee,
                emailInvitation);

            Check(
                "Invitation email accepted by SMTP server",
                true);

            Console.WriteLine();
            Console.WriteLine(
                $"Check Mailpit for recipient: {email}");

            Console.WriteLine(
                "Mailpit inbox: http://localhost:8025");

            Console.WriteLine();
            Console.WriteLine(
                "Press ENTER after inspecting the email.");

            Console.ReadLine();
        }
        finally
        {
            // CLEANUP TEST DATA

            _context.ChangeTracker.Clear();

            await _context.UserInvitation
                .Where(x => x.UserID == employee.Id)
                .ExecuteDeleteAsync();

            var testEmployee =
                await _userManager.FindByIdAsync(employee.Id);

            if (testEmployee != null)
            {
                var deleteResult =
                    await _userManager.DeleteAsync(testEmployee);

                Check(
                    "Temporary employee removed",
                    deleteResult.Succeeded);
            }

            bool invitationsRemain =
                await _context.UserInvitation.AnyAsync(x =>
                    x.UserID == employee.Id);

            Check(
                "Temporary invitations removed",
                !invitationsRemain);

            Console.WriteLine();
            Console.WriteLine("==============================");
            Console.WriteLine(" TEST RESULTS");
            Console.WriteLine("==============================");
            Console.WriteLine($"Passed: {_passed}");
            Console.WriteLine($"Failed: {_failed}");
            Console.WriteLine("==============================");
        }

        if (_failed > 0)
        {
            throw new InvalidOperationException(
                "One or more invitation tests failed.");
        }
    }

    private void Check(string testName, bool passed)
    {
        if (passed)
        {
            _passed++;

            Console.ForegroundColor = ConsoleColor.Green;

            Console.WriteLine($"[PASS] {testName}");
        }
        else
        {
            _failed++;

            Console.ForegroundColor = ConsoleColor.Red;

            Console.WriteLine($"[FAIL] {testName}");
        }

        Console.ResetColor();
    }
}