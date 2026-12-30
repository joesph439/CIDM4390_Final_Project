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
public class CreateModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ILogger<CreateModel> _logger;
    private readonly UserInvitationService _invitationService;
    private readonly InvitationEmailService _invitationEmailService;
    public CreateModel(ApplicationDbContext context, UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, UserInvitationService invitationService, InvitationEmailService invitationEmailService, ILogger<CreateModel> logger)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _invitationService = invitationService;
        _invitationEmailService = invitationEmailService;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();
    public IReadOnlyList<string> AvailableRoles { get; } =
        new List<string>
        {
            "Admin",
            "Office Staff",
            "Supervisor",
            "Mechanic",
            "Operator"
        }.AsReadOnly();

    public class InputModel
    {
        [Required(ErrorMessage = "First name is required.")]
        [StringLength(100)]
        [Display(Name = "First Name")]
        public string FirstName {get; set;} = string.Empty;

        [Required(ErrorMessage = "Last name is required.")]
        [StringLength(100)]
        [Display(Name = "Last Name")]
        public string LastName {get; set;} = string.Empty;

        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(256)]
        [Display(Name = "Email Address")]
        public string Email {get; set;} = string.Empty;

        [Display(Name = "Assigned Roles")]
        public List<string> SelectedRoles {get; set;} = new();
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var administrator = await GetAuthorizedAdminAsync();

        if (administrator == null)
        {
            return Forbid();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var administrator = await GetAuthorizedAdminAsync();

        if (administrator == null)
        {
            return Forbid();
        }

        NormalizeInput();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await ValidateSelectedRolesAsync();

        await ValidateEmailAsync();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var cancellationToken = HttpContext.RequestAborted;

        var employee = new ApplicationUser
        {
            FirstName = Input.FirstName,
            LastName = Input.LastName,
            UserName = Input.Email,
            Email = Input.Email,
            EmailConfirmed = false,
            IsDeleted = false,
            DeletedAt = null
        };

        InvitationCreationResult invitation;

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync( cancellationToken);

            // Revalidate administrator inside the transaction.

            var currentAdministrator = await GetAuthorizedAdminAsync();

            if (currentAdministrator == null)
            {
                return Forbid();
            }

            // Recheck email and roles before creating the account.

            await ValidateEmailAsync();

            await ValidateSelectedRolesAsync();

            if (!ModelState.IsValid)
            {
                return Page();
            }

            // Create employee without a password.

            var createResult = await _userManager.CreateAsync(employee);

            if (!createResult.Succeeded)
            {
                AddIdentityErrors(createResult);

                await transaction.RollbackAsync(cancellationToken);

                _context.ChangeTracker.Clear();

                return Page();
            }

            // Assign all selected roles.

            var roleResult = await _userManager.AddToRolesAsync(employee, Input.SelectedRoles);

            if (!roleResult.Succeeded)
            {
                AddIdentityErrors(roleResult);

                await transaction.RollbackAsync(cancellationToken);

                _context.ChangeTracker.Clear();

                return Page();
            }

            // Generate and store the secure invitation.

            invitation = await _invitationService.CreateInvitationAsync(employee.Id, currentAdministrator.Id, cancellationToken);

            // Commit employee, roles, and invitation together.

            await transaction.CommitAsync( cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _context.ChangeTracker.Clear();

            throw;
        }
        catch (UnauthorizedAccessException)
        {
            _context.ChangeTracker.Clear();

            return Forbid();
        }
        catch (Exception ex)
        {
            _context.ChangeTracker.Clear();

            _logger.LogError("Employee creation failed. Error type: {ErrorType}", ex.GetType().Name);

            ModelState.AddModelError(string.Empty, "Unable to create the employee account. " + "Please refresh the user directory before trying again.");

            return Page();
        }

        // Send the invitation after the database
        // transaction has successfully committed.

        try
        {
            await _invitationEmailService.SendInvitationAsync(employee, invitation, cancellationToken);

            TempData["SuccessMessage"] = $"Employee {employee.FirstName} " + $"{employee.LastName} was created successfully. " + "An activation invitation has been sent.";

            _logger.LogInformation( "Employee invitation submitted to SMTP. " + "User ID: {UserID}", employee.Id);
        }
        catch (OperationCanceledException)
        when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning( "Invitation delivery was interrupted after " + "employee creation. User ID: {UserID}", employee.Id);

            throw;
        }
        catch (Exception ex)
        {
             _logger.LogWarning(
                "Employee account created, but invitation " +
                "delivery could not be confirmed. " +
                "User ID: {UserID}. Error type: {ErrorType}",
                employee.Id,
                ex.GetType().Name);

            TempData["WarningMessage"] =
                $"Employee {employee.FirstName} " +
                $"{employee.LastName} was created successfully, " +
                "but the activation email could not be sent or confirmed. " +
                "The employee account has been retained. " +
                "Use Edit → Resend Invitation to try again. " +
                "Do not create a duplicate account.";
        }

        return RedirectToPage("./Index");
    }

    private async Task<ApplicationUser?> GetAuthorizedAdminAsync()
    {
        string? administratorId = _userManager.GetUserId(User);

        var administrator = await _context.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == administratorId, HttpContext.RequestAborted);

        if (administrator == null ||
            administrator.IsDeleted ||
            !administrator.EmailConfirmed ||
            string.IsNullOrWhiteSpace(administrator.PasswordHash))
        {
            return null;
        }

        bool isAdministrator = await _userManager.IsInRoleAsync(administrator, "Admin");

        return isAdministrator ? administrator : null;
    }
    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            switch (error.Code)
            {
                case "DuplicateEmail":
                case "DuplicateUserName":

                ModelState.AddModelError("Input.Email", "An account with this email address already exists.");

                    break;

                case "InvalidEmail":
                case "InvalidUserName":

                    ModelState.AddModelError("Input.Email", "Enter a valid employee email address.");

                    break;

                default:

                    ModelState.AddModelError(string.Empty, "Unable to complete the employee account operation.");

                    break;
            }
        }
    }

    private void NormalizeInput()
    {
        Input.FirstName = Input.FirstName?.Trim() ?? string.Empty;

        Input.LastName = Input.LastName?.Trim() ?? string.Empty;

        Input.Email = Input.Email?.Trim() ?? string.Empty;

        Input.SelectedRoles = (Input.SelectedRoles ?? new List<string>()).Distinct(StringComparer.Ordinal).ToList();

        if (string.IsNullOrWhiteSpace(Input.FirstName))
        {
            ModelState.AddModelError("Input.FirstName", "First name is required.");
        }

        if (string.IsNullOrWhiteSpace(Input.LastName))
        {
            ModelState.AddModelError("Input.LastName", "Last name is required.");
        }

        if (string.IsNullOrWhiteSpace(Input.Email))
        {
            ModelState.AddModelError("Input.Email", "Email address is required.");
        }
    }

    private async Task ValidateSelectedRolesAsync()
    {
        if (Input.SelectedRoles.Count == 0)
        {
            ModelState.AddModelError("Input.SelectedRoles", "Select at least one role.");

            return;
        }

        foreach (string role in Input.SelectedRoles)
        {
            if (!AvailableRoles.Contains(role, StringComparer.Ordinal))
            {
                ModelState.AddModelError("Input.SelectedRoles", "An invalid role was selected.");

                return;
            }

            bool roleExists = await _roleManager.RoleExistsAsync(role);

            if (!roleExists)
            {
                ModelState.AddModelError("Input.SelectedRoles", $"The {role} role is unavailable.");

                return;
            }
        }
    }

    private async Task ValidateEmailAsync()
    {
        string? normalizedEmail = _userManager.NormalizeEmail(Input.Email);

        string? normalizedUserName = _userManager.NormalizeName(Input.Email);

        bool accountExists = await _context.Users
            .AsNoTracking()
            .AnyAsync(x =>
                x.NormalizedEmail == normalizedEmail ||
                x.NormalizedUserName == normalizedUserName);

        if (accountExists)
        {
            ModelState.AddModelError("Input.Email", "An account with this email address already exists.");
        }
    }
}