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
public class RemoveSmallRentalModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById( "Central Standard Time");

    public RemoveSmallRentalModel(ApplicationDbContext context, SimulationClock clock)
    {
        _context = context;
        _clock = clock;
    }

    // RECORD INFORMATION

    public SmallRentalAssignment AssignmentRecord {get; private set;} = null!;
    public SmallRental RentalRecord {get; private set;} = null!;
    public int ProjectID {get; private set;}
    public string ProjectName {get; private set;} = string.Empty;
    public string ProjectStatus {get; private set;} = string.Empty;
    public string AssignedByName {get; private set;} = "Unknown User";
    public bool CanRemove {get; private set;}
    public string RemovalBlockedReason {get; private set;} = string.Empty;

    // REMOVAL CONFIRMATION

    [BindProperty]
    public bool ConfirmRemoval {get; set;}

    // LOAD REMOVAL PAGE

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAssignmentAsync(id))
        {
            return NotFound();
        }

        return Page();
    }

    // REMOVE SMALL RENTAL

    public async Task<IActionResult> OnPostAsync(int id)
    {
        string? userID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            return Challenge();
        }

        if (!await LoadAssignmentAsync(id))
        {
            return NotFound();
        }

        if (!ConfirmRemoval)
        {
            ModelState.AddModelError(nameof(ConfirmRemoval), "Confirm that you want to remove this rental.");

            return Page();
        }

        if (!CanRemove)
        {
            ModelState.AddModelError(string.Empty, RemovalBlockedReason);

            return Page();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            // REVALIDATE ASSIGNMENT

            if (!await LoadAssignmentAsync(id))
            {
                return NotFound();
            }

            if (!CanRemove)
            {
                ModelState.AddModelError(string.Empty, RemovalBlockedReason);

                return Page();
            }

            // CURRENT SIMULATED TIMESTAMP

            DateTime now = _clock.UtcNowSeconds;

            if (now < AssignmentRecord.AssignedDate || now < RentalRecord.StartDate || now < RentalRecord.CreatedAt)
            {
                ModelState.AddModelError( string.Empty, "The removal timestamp cannot be earlier than the assignment or rental commencement.");

                return Page();
            }

            // CLOSE EXISTING ASSIGNMENT
            // DO NOT DELETE THE RECORD

            int affectedRows =
                await _context.SmallRentalAssignment

                    .Where(a => a.SmallRentalAssignmentID == id  && a.SmallRentalID == RentalRecord.SmallRentalID && a.ProjectID == ProjectID && a.RemovedDate == null)

                    .ExecuteUpdateAsync(setters => setters.SetProperty( a => a.RemovedDate, (DateTime?)now).SetProperty( a => a.RemovedByUserID, userID));

            if (affectedRows != 1)
            {
                ModelState.AddModelError(string.Empty, "The assignment has already been changed. Refresh the page and try again.");

                return Page();
            }

            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Small rental {RentalRecord.RentalNumber} was successfully removed from {ProjectName}.";

            return RedirectToPage("./Details", new { id = ProjectID });
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is System.Data.Common.DbException)
        {
            ModelState.AddModelError(string.Empty, "The rental could not be removed. Please refresh the page and try again.");

            if (!await LoadAssignmentAsync(id))
            {
                return NotFound();
            }

            return Page();
        }
    }

    // LOAD ASSIGNMENT INFORMATION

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

        ProjectID = project.ProjectID;

        ProjectName = project.ProjectName;

        ProjectStatus = project.ProjectStatus;

        AssignedByName = await _context.Users.AsNoTracking().Where(u => u.Id == assignment.AssignedByUserID).Select(u => u.UserName).FirstOrDefaultAsync() ?? "Unknown User";

        // RESET REMOVAL VALIDATION

        CanRemove = false;

        RemovalBlockedReason = string.Empty;

        // CHECK ASSIGNMENT STATUS

        if (assignment.RemovedDate.HasValue)
        {
            RemovalBlockedReason = "This assignment has already been removed.";

            return true;
        }

        // CHECK RENTAL STATUS

        if (rental.EndDate.HasValue)
        {
            RemovalBlockedReason = "This rental has already been returned.";

            return true;
        }

        // CHECK PROJECT STATUS

        if (project.ProjectStatus != "Active")
        {
            RemovalBlockedReason = "Equipment can only be removed through this page from an active project.";

            return true;
        }

        // CHECK FOR CONFLICTING ASSIGNMENTS

        int activeAssignments = await _context.SmallRentalAssignment.CountAsync(a => a.SmallRentalID == rental.SmallRentalID && a.RemovedDate == null);

        if (activeAssignments != 1)
        {
            RemovalBlockedReason = "Conflicting active assignments detected. Review the assignment records.";

            return true;
        }

        // CHECK TIMESTAMPS

        DateTime now = _clock.UtcNowSeconds;

        if (assignment.AssignedDate < rental.StartDate

            || assignment.AssignedDate < rental.CreatedAt

            || assignment.AssignedDate < project.StartDate

            || assignment.AssignedDate > now)
        {
            RemovalBlockedReason = "Invalid assignment timestamps detected.";
            return true;
        }

        CanRemove = true;

        return true;
    }

    // FORMAT UTC TIMESTAMP AS CENTRAL TIME

    public string FormatDateTime(DateTime? value)
    {
        if (!value.HasValue)
        {
            return "—";
        }

        DateTime utc = DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc(utc, CentralTimeZone);

        string abbreviation = CentralTimeZone.IsDaylightSavingTime(central)? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }
}
