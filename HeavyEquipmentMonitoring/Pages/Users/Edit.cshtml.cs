using System.ComponentModel.DataAnnotations;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Users;

[Authorize(Roles = "Admin")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class EditModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserInvitationService _invitationService;
    private readonly InvitationEmailService _invitationEmailService;
    private readonly ILogger<EditModel> _logger;

    public EditModel(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        SignInManager<ApplicationUser> signInManager,
        UserInvitationService invitationService,
        InvitationEmailService invitationEmailService,
        ILogger<EditModel> logger)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _signInManager = signInManager;
        _invitationService = invitationService;
        _invitationEmailService = invitationEmailService;
        _logger = logger;
    }

    // EMPLOYEE INFORMATION

    public string EmployeeID {get; private set;} = string.Empty;
    public string FirstName {get; private set;} = string.Empty;
    public string LastName {get; private set;} = string.Empty;
    public string Email {get; private set;} = string.Empty;
    public bool IsCurrentUser {get; private set;}
    public bool CanResendInvitation {get; private set;}
    public IReadOnlyList<string> AvailableRoles {get;} = Array.AsReadOnly(new[]
        {
            "Admin",
            "Office Staff",
            "Supervisor",
            "Mechanic",
            "Operator"
        });

    // EDITABLE INPUT

    [BindProperty]
    public InputModel Input {get; set;} = new();

    public class InputModel
    {
        [Required]
        [StringLength(450)]
        public string UserID {get; set;} = string.Empty;

        [StringLength(256)]
        public string? Version {get; set;}
        public List<string> SelectedRoles {get; set;} = new();
    }

    // LOAD EMPLOYEE

    public async Task<IActionResult> OnGetAsync([FromRoute] string? id, CancellationToken cancellationToken)
    {
        var administrator = await GetAuthorizedAdminAsync(cancellationToken);

        if (administrator == null)
        {
            return Forbid();
        }

        if (!ValidId(id))
        {
            return BadRequest();
        }

        var employee = await LoadEmployeeAsync(id!, cancellationToken);

        if (employee == null)
        {
            return NotFound();
        }

        await PopulateAsync(employee, administrator.Id, initializeInput: true);

        return Page();
    }

    // UPDATE EMPLOYEE ROLES

    public async Task<IActionResult> OnPostAsync([FromRoute] string? id, CancellationToken cancellationToken)
    {
        if (!ValidId(id) || !string.Equals(id, Input.UserID, StringComparison.Ordinal))
        {
            return BadRequest();
        }

        try
        {
            _context.ChangeTracker.Clear();

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var administrator = await GetAuthorizedAdminAsync(cancellationToken);

            if (administrator == null)
            {
                return Forbid();
            }

            var employee = await LoadEmployeeAsync(id!, cancellationToken);

            if (employee == null)
            {
                return NotFound();
            }

            await PopulateAsync(employee, administrator.Id, initializeInput: false);

            Input.SelectedRoles = (Input.SelectedRoles ?? new List<string>()).Distinct(StringComparer.Ordinal).ToList();

            // REQUIRE AT LEAST ONE ROLE

            if (Input.SelectedRoles.Count == 0)
            {
                ModelState.AddModelError("Input.SelectedRoles", "Select at least one role.");
            }

            if (Input.SelectedRoles.Count > AvailableRoles.Count)
            {
                ModelState.AddModelError("Input.SelectedRoles", "Too many roles were selected.");

                return Page();
            }

            // VALIDATE SELECTED ROLES

            foreach (var role in Input.SelectedRoles)
            {
                if (!AvailableRoles.Contains(role, StringComparer.Ordinal))
                {
                    ModelState.AddModelError("Input.SelectedRoles", "An unsupported role was selected.");
                }
                else if (!await _roleManager.RoleExistsAsync(role))
                {
                    ModelState.AddModelError("Input.SelectedRoles", $"The {role} role is unavailable.");
                }
            }

            // PREVENT OVERWRITING CONCURRENT CHANGES

            if (!string.Equals(Input.Version ?? "", employee.ConcurrencyStamp ?? "", StringComparison.Ordinal))
            {
                TempData["WarningMessage"] = "This account changed since you opened it. " + "Review the current roles and try again.";

                return RedirectToPage("./Edit", new { id });
            }

            var currentRoles = await _userManager.GetRolesAsync(employee);

            bool removingAdmin = currentRoles.Contains("Admin", StringComparer.Ordinal) && !Input.SelectedRoles.Contains("Admin", StringComparer.Ordinal);

            // PREVENT SELF-REMOVAL OF ADMIN ROLE

            if (IsCurrentUser && !Input.SelectedRoles.Contains("Admin", StringComparer.Ordinal))
            {
                ModelState.AddModelError("Input.SelectedRoles", "You cannot remove your own Admin role.");
            }

            // PRESERVE AT LEAST ONE ACTIVATED ADMIN

            if (removingAdmin && IsActivated(employee) && !await HasOtherActivatedAdminAsync(employee.Id, cancellationToken))
            {
                ModelState.AddModelError("Input.SelectedRoles", "At least one activated administrator must remain.");
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            // DETERMINE ROLE CHANGES

            var addedRoles = Input.SelectedRoles.Except(currentRoles, StringComparer.Ordinal).ToArray();

            var removedRoles = currentRoles.Except(Input.SelectedRoles, StringComparer.Ordinal).ToArray();

            if (addedRoles.Length == 0 && removedRoles.Length == 0)
            {
                TempData["SuccessMessage"] = "No role changes were needed.";

                return RedirectToPage("./Index");
            }

            // ADD NEW ROLES

            if (addedRoles.Length > 0)
            {
                RequireSuccess(await _userManager.AddToRolesAsync(employee, addedRoles));
            }

            // REMOVE UNSELECTED ROLES

            if (removedRoles.Length > 0)
            {
                RequireSuccess(await _userManager.RemoveFromRolesAsync(employee, removedRoles));
            }

            // INVALIDATE OLD AUTHENTICATION SESSIONS

            RequireSuccess(await _userManager.UpdateSecurityStampAsync(employee));

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Administrator {AdminId} updated roles for {EmployeeId}.", administrator.Id, employee.Id);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return HandleFailure(id!, "Role update", ex);
        }

        TempData["SuccessMessage"] = "User roles updated. The employee must sign in again.";

        if (IsCurrentUser)
        {
            await _signInManager.SignOutAsync();

            TempData.Remove("SuccessMessage");

            TempData["AccountMessage"] = "Your roles were updated. Please sign in again.";

            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        return RedirectToPage("./Index");
    }

    // RESEND EMPLOYEE INVITATION

    public async Task<IActionResult> OnPostResendInvitationAsync([FromRoute] string? id, CancellationToken cancellationToken)
    {
        if (!ValidId(id))
        {
            return BadRequest();
        }

        ApplicationUser employee;
        InvitationCreationResult invitation;

        try
        {
            _context.ChangeTracker.Clear();

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var administrator = await GetAuthorizedAdminAsync(cancellationToken);

            if (administrator == null)
            {
                return Forbid();
            }

            var target = await LoadEmployeeAsync(id!, cancellationToken);

            if (target == null)
            {
                return NotFound();
            }

            employee = target;

            var roles = await _userManager.GetRolesAsync(employee);

            if (employee.EmailConfirmed ||
                !string.IsNullOrWhiteSpace(employee.PasswordHash) ||
                string.IsNullOrWhiteSpace(employee.Email) ||
                roles.Count == 0)
            {
                TempData["WarningMessage"] =
                    "Only an unactivated account with an email " +
                    "address and assigned roles can receive " +
                    "a new invitation.";

                return RedirectToPage("./Edit", new { id });
            }

            invitation = await _invitationService.CreateInvitationAsync(employee.Id, administrator.Id, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return HandleFailure(id!, "Invitation creation", ex);
        }

        // SEND EMAIL AFTER DATABASE COMMIT

        try
        {
            await _invitationEmailService.SendInvitationAsync( employee, invitation, cancellationToken);

            TempData["SuccessMessage"] =
                "A new activation invitation was sent. " +
                "Previous unused links are no longer valid.";
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                "Invitation delivery for {EmployeeId} could not " +
                "be confirmed. Error type: {ErrorType}",
                employee.Id, ex.GetType().Name);

            TempData["WarningMessage"] =
                "A new invitation was created, but email " +
                "delivery could not be confirmed. " +
                "Use Resend Invitation to retry.";
        }

        return RedirectToPage("./Edit", new { id });
    }

    // REMOVE EMPLOYEE

    public async Task<IActionResult> OnPostRemoveAsync([FromRoute] string? id, [FromForm] bool confirmRemoval, CancellationToken cancellationToken)
    {
        if (!ValidId(id))
        {
            return BadRequest();
        }

        try
        {
            _context.ChangeTracker.Clear();

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var administrator =  await GetAuthorizedAdminAsync(cancellationToken);

            if (administrator == null)
            {
                return Forbid();
            }

            var employee =
                await LoadEmployeeAsync(id!, cancellationToken);

            if (employee == null)
            {
                return NotFound();
            }

            // PREVENT SELF-REMOVAL

            if (employee.Id == administrator.Id)
            {
                TempData["WarningMessage"] = "You cannot remove your own account.";

                return RedirectToPage("./Edit", new { id });
            }

            if (!confirmRemoval)
            {
                TempData["WarningMessage"] = "Confirm account removal before continuing.";

                return RedirectToPage("./Edit", new { id });
            }

            var roles =
                await _userManager.GetRolesAsync(employee);

            if (roles.Contains("Admin", StringComparer.Ordinal) && IsActivated(employee) && !await HasOtherActivatedAdminAsync(employee.Id, cancellationToken))
            {
                TempData["WarningMessage"] = "At least one activated administrator must remain.";

                return RedirectToPage("./Edit", new { id });
            }

            DateTime now = DateTime.UtcNow;

            // SOFT DELETE EMPLOYEE

            employee.IsDeleted = true;
            employee.DeletedAt = now;

            // REMOVE ACCESS PERMISSIONS

            if (roles.Count > 0)
            {
                RequireSuccess(await _userManager.RemoveFromRolesAsync(employee, roles));
            }

            // INVALIDATE AUTHENTICATION SESSIONS
            // ALSO PERSISTS SOFT DELETE FIELDS

            RequireSuccess(
                await _userManager.UpdateSecurityStampAsync(employee));

            // REVOKE OUTSTANDING INVITATIONS

            await _context.UserInvitation

                .Where(x => x.UserID == employee.Id && x.AcceptedAt == null && x.RevokedAt == null)

                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt,(DateTime?)now), cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Administrator {AdminId} removed access for {EmployeeId}.", administrator.Id, employee.Id);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return HandleFailure(id!, "Account removal", ex);
        }

        TempData["SuccessMessage"] = "User removed. Account access is disabled and " + "equipment history has been preserved.";

        return RedirectToPage("./Index");
    }

    // VALIDATION HELPERS

    private static bool ValidId(string? id)
    {
        return !string.IsNullOrWhiteSpace(id) && id.Length <= 450;
    }

    private static bool IsActivated(ApplicationUser user)
    {
        return !user.IsDeleted &&
               user.EmailConfirmed &&
               !string.IsNullOrWhiteSpace(user.PasswordHash);
    }

    // VERIFY ADMINISTRATOR

    private async Task<ApplicationUser?> GetAuthorizedAdminAsync(CancellationToken cancellationToken)
    {
        string? id = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var administrator = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                u => u.Id == id,
                cancellationToken);

        if (administrator == null ||
            !IsActivated(administrator) ||
            !await _userManager.IsInRoleAsync(administrator, "Admin"))
        {
            return null;
        }

        return administrator;
    }

    // LOAD EMPLOYEE

    private Task<ApplicationUser?> LoadEmployeeAsync( string id, CancellationToken cancellationToken)
    {
        return _context.Users.SingleOrDefaultAsync(u => u.Id == id && !u.IsDeleted, cancellationToken);
    }

    // POPULATE PAGE INFORMATION

    private async Task PopulateAsync(ApplicationUser employee, string administratorId, bool initializeInput)
    {
        EmployeeID = employee.Id;
        FirstName = employee.FirstName;
        LastName = employee.LastName;
        Email = employee.Email ?? "";

        IsCurrentUser = employee.Id == administratorId;

        var roles = await _userManager.GetRolesAsync(employee);

        CanResendInvitation =
            !employee.EmailConfirmed &&
            string.IsNullOrWhiteSpace(employee.PasswordHash) &&
            !string.IsNullOrWhiteSpace(employee.Email) &&
            roles.Count > 0;

        if (initializeInput)
        {
            Input = new InputModel
            {
                UserID = employee.Id,
                Version = employee.ConcurrencyStamp,
                SelectedRoles = roles.ToList()
            };
        }
    }

    // CHECK FOR OTHER ACTIVATED ADMINISTRATORS

    private Task<bool> HasOtherActivatedAdminAsync( string targetId, CancellationToken cancellationToken)
    {
        return
        (
            from user in _context.Users.AsNoTracking()

            join membership in _context.UserRoles.AsNoTracking()
                on user.Id equals membership.UserId

            join role in _context.Roles.AsNoTracking()
                on membership.RoleId equals role.Id

            where role.NormalizedName == "ADMIN"
                && user.Id != targetId
                && !user.IsDeleted
                && user.EmailConfirmed
                && user.PasswordHash != null
                && user.PasswordHash != ""

            select user.Id

        ).AnyAsync(cancellationToken);
    }

    // VERIFY IDENTITY OPERATION

    private static void RequireSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Identity account update did not succeed.");
        }
    }

    // HANDLE DATABASE OR ACCOUNT UPDATE FAILURE

    private IActionResult HandleFailure(string id, string action, Exception ex)
    {
        _context.ChangeTracker.Clear();

        _logger.LogWarning( "{Action} failed for {EmployeeId}. Error type: {ErrorType}", action, id, ex.GetType().Name);

        TempData["WarningMessage"] = $"{action} could not be completed. " + "Review the account and try again.";

        return RedirectToPage("./Edit", new { id });
    }
}