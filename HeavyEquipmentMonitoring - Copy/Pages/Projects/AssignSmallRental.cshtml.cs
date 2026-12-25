using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Projects;

[Authorize(Roles = "Admin,Supervisor,Office Staff")]
public class AssignSmallRentalModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;

    public AssignSmallRentalModel(ApplicationDbContext context, SimulationClock clock)
    {
        _context = context;
        _clock = clock;
    }

    // PROJECT INFORMATION

    public int ProjectID {get; private set;}
    public string ProjectName {get; private set;} = string.Empty;

    // AVAILABLE SMALL RENTALS
    public List<SmallRental> AvailableRentals {get; private set;} = new();
    public List<string> CrewTypes  {get;} = new()
    {
        "DIRT",
        "ASPHALT",
        "CONCRETE",
        "UTILITIES"
    };

    // ASSIGNMENT INPUT

    [BindProperty]
    public AssignmentInput Input {get; set;}  = new();
    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadProjectAsync(id))
        {
            return NotFound();
        }

        await LoadAvailableRentalsAsync();

        return Page();
    }

    // ASSIGN SMALL RENTAL TO PROJECT

    public async Task<IActionResult> OnPostAsync(int id)
    {
        string? userID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            return Challenge();
        }

        if (!await LoadProjectAsync(id))
        {
            return NotFound();
        }

        await LoadAvailableRentalsAsync();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // NORMALIZE CREW TYPE

        Input.CrewType = Input.CrewType.Trim().ToUpperInvariant();

        if (!CrewTypes.Contains(Input.CrewType))
        {
            ModelState.AddModelError("Input.CrewType", "Select a valid crew type.");

            return Page();
        }

        try
        {
            // BEGIN DATABASE TRANSACTION

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // VERIFY PROJECT IS STILL ACTIVE

            var project = await _context.Project.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectID == id);

            if (project == null)
            {
                return NotFound();
            }

            if (project.ProjectStatus != "Active")
            {
                ModelState.AddModelError(string.Empty, "Equipment can only be assigned to an active project.");

                return Page();
            }

            // VERIFY SMALL RENTAL EXISTS

            var rental = await _context.SmallRental.AsNoTracking().FirstOrDefaultAsync(r => r.SmallRentalID == Input.SmallRentalID);

            if (rental == null)
            {
                ModelState.AddModelError("Input.SmallRentalID","The selected small rental does not exist.");

                return Page();
            }

            // PREVENT ASSIGNING RETURNED RENTALS

            if (rental.EndDate.HasValue)
            {
                ModelState.AddModelError("Input.SmallRentalID", "Returned rentals cannot be assigned to a project.");

                return Page();
            }

            // CHECK FOR EXISTING ACTIVE ASSIGNMENT

            bool alreadyAssigned = await _context.SmallRentalAssignment.AnyAsync(a => a.SmallRentalID == rental.SmallRentalID && a.RemovedDate == null);

            if (alreadyAssigned)
            {
                ModelState.AddModelError("Input.SmallRentalID", "This small rental is already assigned to a project.");

                return Page();
            }

            // CURRENT SIMULATED TIMESTAMP

            DateTime now = _clock.UtcNowSeconds;

            if (now < rental.StartDate || now < rental.CreatedAt || now < project.StartDate)
            {
                ModelState.AddModelError(string.Empty, "The assignment timestamp cannot be earlier than the rental or project start date, or rental creation date.");

                return Page();
            }

            // VERIFY PREVIOUS ASSIGNMENT HISTORY

            bool invalidAssignmentHistory = await _context.SmallRentalAssignment
                    .AnyAsync(a => a.SmallRentalID  == rental.SmallRentalID && ( a.AssignedDate > now 
                    || (a.RemovedDate.HasValue && (a.RemovedDate.Value > now || a.RemovedDate.Value < a.AssignedDate)
                        )
                    ));

            if (invalidAssignmentHistory)
            {
                ModelState.AddModelError(string.Empty, "Invalid assignment timestamps detected. Review the previous assignment history.");

                return Page();
            }

            // CREATE NEW ASSIGNMENT RECORD

            var assignment = new SmallRentalAssignment
            {
                SmallRentalID = rental.SmallRentalID,

                ProjectID = project.ProjectID,

                CrewType = Input.CrewType,

                AssignedDate = now,

                RemovedDate = null,

                AssignedByUserID = userID,

                RemovedByUserID = null
            };

            _context.SmallRentalAssignment.Add(assignment);

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Small rental {rental.RentalNumber} was successfully assigned to {project.ProjectName}.";

            return RedirectToPage("./Details", new { id = project.ProjectID });
        }
        catch (Exception ex) when ( ex is DbUpdateException || ex is System.Data.Common.DbException)
        {
            _context.ChangeTracker.Clear();

            ModelState.AddModelError(string.Empty, "The small rental could not be assigned. It may have been assigned by another user. Please try again.");

            await LoadAvailableRentalsAsync();

            return Page();
        }
    }

    // LOAD PROJECT INFORMATION

    private async Task<bool> LoadProjectAsync(int id)
    {
        if (id <= 0)
        {
            return false;
        }

        var project = await _context.Project.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectID == id && p.ProjectStatus == "Active");

        if (project == null)
        {
            return false;
        }

        ProjectID = project.ProjectID;

        ProjectName = project.ProjectName;

        return true;
    }

    // LOAD AVAILABLE SMALL RENTALS

    private async Task LoadAvailableRentalsAsync()
    {
        AvailableRentals = await _context.SmallRental.AsNoTracking()

                .Where(r => r.EndDate == null)
                .Where(r => !_context.SmallRentalAssignment.Any(a => a.SmallRentalID == r.SmallRentalID && a.RemovedDate == null)).OrderBy(r => r.RentalNumber).ToListAsync();
    }

    // ASSIGNMENT INPUT MODEL

    public class AssignmentInput
    {
        [Range(1, int.MaxValue, ErrorMessage = "Select a small rental.")]
        [Display(Name = "Small Rental")]
        public int SmallRentalID {get; set;}

        [Required]
        [MaxLength(50)]
        [Display(Name = "Crew Type")]
        public string CrewType {get; set;} = string.Empty;
    }
}
