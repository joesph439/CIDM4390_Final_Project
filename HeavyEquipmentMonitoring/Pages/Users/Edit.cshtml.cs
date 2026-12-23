using System.ComponentModel.DataAnnotations;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Users
{
    [Authorize(Roles = "Admin")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public class EditModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<EditModel> _logger;
        public EditModel(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ILogger<EditModel> logger)
        {
            _context = context;

            _userManager = userManager;

            _roleManager = roleManager;

            _logger = logger;
        }

        public string EmployeeID { get; private set; } = string.Empty;
        public string FirstName { get; private set; } = string.Empty;
        public string LastName { get; private set; } = string.Empty;
        public string Email { get; private set; } = string.Empty;
        public bool IsCurrentUser { get; private set; }
        public bool IsAccountActivated { get; private set; }
        public IReadOnlyList<string> AvailableRoles { get; }
            = new List<string>
            {
                "Admin",
                "Office Staff",
                "Supervisor",
                "Mechanic",
                "Operator"
            }.AsReadOnly();

        // EDITABLE INPUT

        [BindProperty]
        public InputModel Input { get; set; } = new();
        
        public class InputModel
        {
            [Required]
            [StringLength(450)]
            public string UserID { get; set; } = string.Empty;
            public List<string> SelectedRoles { get; set; } = new();
        }

public async Task<IActionResult> OnPostAsync(
    string? id,
    CancellationToken cancellationToken)
{
    // VERIFY CURRENT ADMINISTRATOR

    var currentAdministrator =
        await GetAuthorizedAdminAsync(
            cancellationToken);

    if (currentAdministrator == null)
    {
        return Forbid();
    }

    // VALIDATE TARGET EMPLOYEE ID

    if (string.IsNullOrWhiteSpace(id) ||
        id.Length > 450 ||
        string.IsNullOrWhiteSpace(Input.UserID) ||
        Input.UserID.Length > 450)
    {
        return BadRequest();
    }

    // VERIFY ROUTE AND FORM IDENTIFIERS MATCH

    if (!string.Equals(
            id,
            Input.UserID,
            StringComparison.Ordinal))
    {
        return BadRequest();
    }

    // LOAD TARGET EMPLOYEE

    var employee = await LoadEmployeeAsync(
        id,
        cancellationToken);

    if (employee == null)
    {
        return NotFound();
    }

    // REPOPULATE READ-ONLY EMPLOYEE INFORMATION

    await PopulateEmployeeInformationAsync(
        employee,
        currentAdministrator.Id,
        initializeInput: false,
        cancellationToken: cancellationToken);

    // NORMALIZE SUBMITTED ROLE SELECTIONS

    NormalizeSelectedRoles();

    // VALIDATE BOUND INPUT

    if (!ModelState.IsValid)
    {
        return Page();
    }

    // VALIDATE SELECTED ROLES

    bool rolesAreValid =
        await ValidateSelectedRolesAsync(
            cancellationToken);

    if (!rolesAreValid || !ModelState.IsValid)
    {
        return Page();
    }

    // ADMINISTRATOR PROTECTION RULES
    // Implemented in Step 141.7.3.


    // TRANSACTIONAL ROLE UPDATES
    // Implemented in Step 141.7.4.


    // AUTHENTICATION SESSION UPDATES
    // Implemented in Step 141.7.5.


    // TEMPORARY VALIDATION MESSAGE

    ModelState.AddModelError(
        string.Empty,
        "Role validation passed. " +
        "Role updates are not enabled yet.");

    return Page();
}


        // VERIFY CURRENT ADMINISTRATOR

        private async Task<ApplicationUser?>
            GetAuthorizedAdminAsync(
                CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var currentAdministrator =
                await _userManager.GetUserAsync(User);

            if (currentAdministrator == null)
            {
                return null;
            }

            if (currentAdministrator.IsDeleted ||
                !currentAdministrator.EmailConfirmed ||
                string.IsNullOrWhiteSpace(
                    currentAdministrator.PasswordHash))
            {
                return null;
            }

            bool isAdministrator =
                await _userManager.IsInRoleAsync(
                    currentAdministrator,
                    "Admin");

            if (!isAdministrator)
            {
                return null;
            }

            return currentAdministrator;
        }

        // LOAD EMPLOYEE FROM DATABASE

        private async Task<ApplicationUser?>
            LoadEmployeeAsync(
                string userId,
                CancellationToken cancellationToken)
        {
            return await _context.Users
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    employee =>
                        employee.Id == userId &&
                        !employee.IsDeleted,
                    cancellationToken);
        }

        // POPULATE READ-ONLY EMPLOYEE INFORMATION

        private async Task PopulateEmployeeInformationAsync(
            ApplicationUser employee,
            string currentAdministratorId,
            bool initializeInput,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            EmployeeID = employee.Id;

            FirstName = employee.FirstName;

            LastName = employee.LastName;

            Email = employee.Email ?? string.Empty;

            IsCurrentUser = string.Equals(
                employee.Id,
                currentAdministratorId,
                StringComparison.Ordinal);

            IsAccountActivated = employee.EmailConfirmed && !string.IsNullOrWhiteSpace(employee.PasswordHash);

            if (initializeInput)
            {
                var assignedRoles = await _userManager.GetRolesAsync(employee);

                Input = new InputModel
                {
                    UserID = employee.Id,

                    SelectedRoles = assignedRoles.ToList()
                };
            }
        }

        // NORMALIZE SELECTED ROLES

        private void NormalizeSelectedRoles()
        {
            Input.SelectedRoles = (Input.SelectedRoles ?? new List<string>()).Distinct(StringComparer.Ordinal).ToList();
        }

// VALIDATE SELECTED ROLES

private async Task<bool> ValidateSelectedRolesAsync(
    CancellationToken cancellationToken)
{
    cancellationToken.ThrowIfCancellationRequested();

    if (Input.SelectedRoles.Count == 0)
    {
        ModelState.AddModelError(
            "Input.SelectedRoles",
            "At least one role must be assigned.");

        return false;
    }

    if (Input.SelectedRoles.Count > AvailableRoles.Count)
    {
        ModelState.AddModelError(
            "Input.SelectedRoles",
            "Too many roles were selected.");

        return false;
    }

    bool isValid = true;

    foreach (string role in Input.SelectedRoles)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // VERIFY ROLE IS SUPPORTED BY THE APPLICATION

        if (string.IsNullOrWhiteSpace(role) ||
            !AvailableRoles.Contains(
                role,
                StringComparer.Ordinal))
        {
            ModelState.AddModelError(
                "Input.SelectedRoles",
                "An unsupported role was selected.");

            isValid = false;

            continue;
        }

        // VERIFY ROLE EXISTS IN THE DATABASE

        bool roleExists =
            await _roleManager.RoleExistsAsync(role);

        if (!roleExists)
        {
            ModelState.AddModelError(
                "Input.SelectedRoles",
                $"The {role} role is currently unavailable.");

            isValid = false;
        }
    }

    return isValid;
}

    }
}
