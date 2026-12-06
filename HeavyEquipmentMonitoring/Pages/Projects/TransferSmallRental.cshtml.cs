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
public class TransferSmallRentalModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

    public TransferSmallRentalModel(ApplicationDbContext context, SimulationClock clock)
    {
        _context = context;
        _clock = clock;
    }

    // CURRENT ASSIGNMENT INFORMATION

    public SmallRentalAssignment AssignmentRecord {get; private set;} = null!;

    public SmallRental RentalRecord {get; private set;} = null!;
    public int CurrentProjectID {get; private set;}
    public string CurrentProjectName {get; private set;} = string.Empty;
    public string CurrentProjectStatus {get; private set;} = string.Empty;
    public string AssignedByName {get; private set;} = "Unknown User";

    // AVAILABLE DESTINATION PROJECTS
    public List<Project> AvailableProjects {get; private set;} = new();

    // TRANSFER VALIDATION
    public bool CanTransfer {get; private set;}
    public string TransferBlockedReason {get; private set;} = string.Empty;
    public List<string> CrewTypes {get;} = new()
    {
        "DIRT",
        "ASPHALT",
        "CONCRETE",
        "UTILITIES"
    };

    [BindProperty]
    public TransferInput Input {get; set;} = new();

    // LOAD TRANSFER PAGE

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAssignmentAsync(id))
        {
            return NotFound();
        }

        await LoadAvailableProjectsAsync();

        return Page();
    }

    // TRANSFER SMALL RENTAL

    public async Task<IActionResult> OnPostAsync(int id)
    {
        string? userID = User.FindFirstValue( ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            return Challenge();
        }

        if (!await LoadAssignmentAsync(id))
        {
            return NotFound();
        }

        await LoadAvailableProjectsAsync();

        if (!CanTransfer)
        {
            ModelState.AddModelError(string.Empty, TransferBlockedReason);

            return Page();
        }

        if (!Input.ConfirmTransfer)
        {
            ModelState.AddModelError("Input.ConfirmTransfer", "Confirm that you want to transfer this rental.");
        }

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

        // PREVENT SAME-PROJECT TRANSFER

        if (Input.DestinationProjectID == CurrentProjectID)
        {
            ModelState.AddModelError("Input.DestinationProjectID", "Select a different destination project.");

            return Page();
        }

        try
        {
            // BEGIN DATABASE TRANSACTION

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // REVALIDATE CURRENT ASSIGNMENT

            if (!await LoadAssignmentAsync(id))
            {
                return NotFound();
            }

            if (!CanTransfer)
            {
                ModelState.AddModelError(string.Empty, TransferBlockedReason);

                return Page();
            }

            // VERIFY DESTINATION PROJECT

            var destinationProject = await _context.Project.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectID == Input.DestinationProjectID && p.ProjectStatus == "Active");

            if (destinationProject == null)
            {
                ModelState.AddModelError("Input.DestinationProjectID", "The destination project does not exist or is no longer active.");

                return Page();
            }

            if (destinationProject.ProjectID == CurrentProjectID)
            {
                ModelState.AddModelError( "Input.DestinationProjectID", "The destination must be different from the current project.");

                return Page();
            }

            // SHARED TRANSFER TIMESTAMP

            DateTime transferTime = _clock.UtcNowSeconds;

            if (transferTime < AssignmentRecord.AssignedDate

                || transferTime < RentalRecord.StartDate

                || transferTime < RentalRecord.CreatedAt

                || transferTime < destinationProject.StartDate)
            {
                ModelState.AddModelError(string.Empty, "The transfer timestamp cannot be earlier than the assignment, rental, or destination project start date.");

                return Page();
            }

            // VERIFY HISTORICAL ASSIGNMENT TIMESTAMPS

            bool invalidHistory = await _context.SmallRentalAssignment

                    .AnyAsync(a => a.SmallRentalID == RentalRecord.SmallRentalID && (a.AssignedDate > transferTime || (a.RemovedDate.HasValue  
                    && (a.RemovedDate.Value  > transferTime  || a.RemovedDate.Value < a.AssignedDate))));

            if (invalidHistory)
            {
                ModelState.AddModelError(string.Empty, "Invalid assignment history detected. Review the rental assignment records.");

                return Page();
            }

            // CLOSE CURRENT ASSIGNMENT

            int affectedRows = await _context.SmallRentalAssignment

                .Where(a => a.SmallRentalAssignmentID == id && a.SmallRentalID == RentalRecord.SmallRentalID && a.ProjectID == CurrentProjectID && a.RemovedDate == null)

                .ExecuteUpdateAsync(setters => setters.SetProperty( a => a.RemovedDate, (DateTime?)transferTime).SetProperty(a => a.RemovedByUserID, userID));

            if (affectedRows != 1)
            {
                ModelState.AddModelError(string.Empty, "The current assignment has already changed. Refresh the page and try again.");

                return Page();
            }

            // CREATE NEW ASSIGNMENT

            var newAssignment =
                new SmallRentalAssignment
                {
                    SmallRentalID = RentalRecord.SmallRentalID,

                    ProjectID = destinationProject.ProjectID,

                    CrewType = Input.CrewType,

                    AssignedDate = transferTime,

                    RemovedDate = null,

                    AssignedByUserID = userID,

                    RemovedByUserID = null
                };

            _context.SmallRentalAssignment.Add( newAssignment);

            await _context.SaveChangesAsync();

            // COMMIT BOTH CHANGES

            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                $"Small rental {RentalRecord.RentalNumber} " +
                $"was transferred from {CurrentProjectName} " +
                $"to {destinationProject.ProjectName}.";

            return RedirectToPage( "./Details",
                new
                {
                    id = destinationProject.ProjectID
                });
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is System.Data.Common.DbException)
        {
            _context.ChangeTracker.Clear();

            ModelState.AddModelError(string.Empty, "The transfer could not be completed. Please refresh the page and try again.");

            if (!await LoadAssignmentAsync(id))
            {
                return NotFound();
            }

            await LoadAvailableProjectsAsync();

            return Page();
        }
    }

    // LOAD CURRENT ASSIGNMENT

    private async Task<bool> LoadAssignmentAsync(int id)
    {
        if (id <= 0)
        {
            return false;
        }

        var assignment = await _context.SmallRentalAssignment.AsNoTracking().FirstOrDefaultAsync(a => a.SmallRentalAssignmentID == id);

        if (assignment == null)
        {
            return false;
        }

        var rental = await _context.SmallRental.AsNoTracking().FirstOrDefaultAsync(r => r.SmallRentalID == assignment.SmallRentalID);

        var project = await _context.Project.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectID == assignment.ProjectID);

        if (rental == null || project == null)
        {
            return false;
        }

        AssignmentRecord = assignment;

        RentalRecord = rental;

        CurrentProjectID = project.ProjectID;

        CurrentProjectName = project.ProjectName;

        CurrentProjectStatus = project.ProjectStatus;

        AssignedByName = await _context.Users.AsNoTracking().Where(u => u.Id == assignment.AssignedByUserID).Select(u => u.UserName).FirstOrDefaultAsync() ?? "Unknown User";

        // RESET TRANSFER VALIDATION

        CanTransfer = false;

        TransferBlockedReason = string.Empty;

        // VERIFY ACTIVE ASSIGNMENT

        if (assignment.RemovedDate.HasValue)
        {
            TransferBlockedReason = "This assignment has already been closed.";

            return true;
        }

        // VERIFY ACTIVE RENTAL

        if (rental.EndDate.HasValue)
        {
            TransferBlockedReason = "Returned rentals cannot be transferred.";

            return true;
        }

        // VERIFY ACTIVE PROJECT

        if (project.ProjectStatus != "Active")
        {
            TransferBlockedReason = "Rentals can only be transferred from an active project.";

            return true;
        }

        // CHECK ASSIGNMENT CONFLICTS

        int activeAssignments = await _context.SmallRentalAssignment.CountAsync(a => a.SmallRentalID == rental.SmallRentalID && a.RemovedDate == null);

        if (activeAssignments != 1)
        {
            TransferBlockedReason = "Conflicting active assignments detected.";

            return true;
        }

        // VALIDATE CURRENT ASSIGNMENT TIMESTAMPS

        DateTime now = _clock.UtcNowSeconds;

        if (assignment.AssignedDate < rental.StartDate

            || assignment.AssignedDate < rental.CreatedAt

            || assignment.AssignedDate < project.StartDate

            || assignment.AssignedDate > now)
        {
            TransferBlockedReason = "Invalid assignment timestamps detected.";

            return true;
        }

        CanTransfer = true;

        return true;
    }

    // LOAD AVAILABLE DESTINATION PROJECTS

    private async Task LoadAvailableProjectsAsync()
    {
        DateTime now = _clock.UtcNowSeconds;

        AvailableProjects = await _context.Project.AsNoTracking().Where(p => p.ProjectStatus == "Active" && p.ProjectID != CurrentProjectID && p.StartDate <= now).OrderBy(p => p.ProjectName).ToListAsync();
    }

    // FORMAT UTC TIMESTAMP AS CENTRAL TIME

    public string FormatDateTime(DateTime? value)
    {
        if (!value.HasValue)
        {
            return "—";
        }

        DateTime utc = DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc( utc, CentralTimeZone);

        string abbreviation = CentralTimeZone.IsDaylightSavingTime(new DateTimeOffset(utc)) ? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }

    // TRANSFER INPUT MODEL

    public class TransferInput
    {
        [Range(1, int.MaxValue, ErrorMessage = "Select a destination project.")]
        [Display(Name = "Destination Project")]
        public int DestinationProjectID {get; set;}

        [Required]
        [MaxLength(50)]
        [Display(Name = "Destination Crew")]
        public string CrewType {get; set;} = string.Empty;
        public bool ConfirmTransfer{get; set;}
    }
}
