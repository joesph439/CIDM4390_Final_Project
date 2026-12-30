using System.ComponentModel.DataAnnotations;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Users;

[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class AcceptInvitationModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly UserInvitationService _userInvitationService;
    public AcceptInvitationModel(ApplicationDbContext context, UserInvitationService userInvitationService)
    {
        _context = context;
        _userInvitationService = userInvitationService;
    }

    [BindProperty]
    public string? Token { get; set; }

    [BindProperty]
    public InputModel Input {get; set;} = new();
    public bool IsInvitationValid {get; private set;}
    public string EmployeeName {get; private set;} = string.Empty;
    public string EmployeeEmail {get; private set;} = string.Empty;
    public DateTime? ExpiresAt {get; private set;}
    public string InvitationMessage {get; private set;} = string.Empty;
    public class InputModel
    {
        [Required]
        [StringLength(256)]
        [DataType(DataType.Password)]
        [Display(Name = "Password")]
        public string Password {get; set;} = string.Empty;

        [Required]
        [StringLength(256)]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
        public string ConfirmPassword {get; set;} = string.Empty;
    }

    // Load the invitation without consuming it.

    public async Task<IActionResult> OnGetAsync(string? token, CancellationToken cancellationToken)
    {
        ApplySecurityHeaders();

        if (User.Identity?.IsAuthenticated == true)
        {
            InvitationMessage = "Please sign out before activating an account.";

            return Page();
        }

        Token = token;

        await LoadInvitationAsync(cancellationToken);

        return Page();
    }

    // Activate the employee account.

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        ApplySecurityHeaders();

        if (User.Identity?.IsAuthenticated == true)
        {
            InvitationMessage = "Please sign out before activating an account.";

            ClearPasswordFields();

            return Page();
        }

        bool validInvitation = await LoadInvitationAsync(cancellationToken);

        if (!validInvitation)
        {
            ClearPasswordFields();

            return Page();
        }

        if (!ModelState.IsValid)
        {
            ClearPasswordFields();

            return Page();
        }

        var result =
            await _userInvitationService.AcceptInvitationAsync(Token, Input.Password,  cancellationToken);

        if (!result.Succeeded)
        {
            if (result.FailureReason == "InvalidPassword")
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("Input.Password", error);
                }

                if (result.Errors.Count == 0)
                {
                    ModelState.AddModelError("Input.Password", "The password does not meet the requirements.");
                }
            }
            else if (result.FailureReason == "ActivationFailed")
            {
                ModelState.AddModelError(string.Empty, "Account activation could not be completed. " + "Please try again or contact your administrator.");

                await LoadInvitationAsync(cancellationToken);
            }
            else
            {
                IsInvitationValid = false;

                InvitationMessage = GetInvitationMessage(result.FailureReason);
            }

            ClearPasswordFields();

            return Page();
        }

        TempData["ActivationSuccessMessage"] = "Your account has been activated successfully. " + "You may now sign in.";

        return RedirectToPage("/Account/Login", new { area = "Identity" });
    }

    // Retrieve employee information from a valid invitation.

    private async Task<bool> LoadInvitationAsync(
        CancellationToken cancellationToken)
    {
        IsInvitationValid = false;

        EmployeeName = string.Empty;
        EmployeeEmail = string.Empty;
        ExpiresAt = null;
        InvitationMessage = string.Empty;

        var validation =
            await _userInvitationService.ValidateInvitationAsync(Token, cancellationToken);

        if (!validation.IsValid || string.IsNullOrWhiteSpace(validation.UserID))
        {
            InvitationMessage = GetInvitationMessage(validation.FailureReason);

            return false;
        }

        var employee = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == validation.UserID,
                cancellationToken);

        if (employee == null ||
            employee.IsDeleted ||
            employee.EmailConfirmed ||
            !string.IsNullOrWhiteSpace(employee.PasswordHash) ||
            string.IsNullOrWhiteSpace(employee.Email))
        {
            InvitationMessage = GetInvitationMessage("InvalidAccount");

            return false;
        }

        EmployeeName = $"{employee.FirstName} {employee.LastName}".Trim();

        if (string.IsNullOrWhiteSpace(EmployeeName))
        {
            EmployeeName = "Employee";
        }

        EmployeeEmail = employee.Email;

        ExpiresAt = validation.ExpiresAt;

        IsInvitationValid = true;

        return true;
    }

    // Convert internal failure reasons into employee messages.

    private static string GetInvitationMessage(
        string? failureReason)
    {
        return failureReason switch
        {
            "Expired" => "This invitation has expired. " + "Contact your administrator for a new invitation.",

            "Revoked" => "This invitation is no longer valid. " + "Contact your administrator.",

            "AlreadyAccepted" => "This invitation has already been used. " + "Please proceed to the Login page.",

            "AccountAlreadyConfigured" => "This account has already been configured. " + "Please proceed to the Login page.",

            _ => "This invitation is invalid or unavailable. " +  "Contact your administrator."
        };
    }

    // Prevent sensitive password values from being redisplayed.

    private void ClearPasswordFields()
    {
        Input.Password = string.Empty;

        Input.ConfirmPassword = string.Empty;

        ModelState.SetModelValue(
            "Input.Password",
            string.Empty,
            string.Empty);

        ModelState.SetModelValue(
            "Input.ConfirmPassword",
            string.Empty,
            string.Empty);
    }

    // Reduce exposure of invitation information.

    private void ApplySecurityHeaders()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";

        Response.Headers["X-Robots-Tag"] = "noindex, nofollow, noarchive";

        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
    }
}