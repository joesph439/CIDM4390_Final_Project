using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Projects;

[Authorize]
public class RemoveEquipmentModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    public RemoveEquipmentModel(ApplicationDbContext context, SimulationClock simulationClock)
    {
        _context = context;
        _simulationClock = simulationClock;
    }

    // PROJECT AND EQUIPMENT INFORMATION
    public Project Project {get; set;} = new();
    public HeavyEquipmentMonitoring.Models.Equipment Equipment {get; set;} = new();
    public ProjectEquipment Assignment {get; set;} = new();

    // REMOVAL PERMISSIONS

    public bool CanManageEquipment => User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff");
    public bool CanRemove {get; set;}
    public string RemovalBlockReason {get; set;} = string.Empty;
    public bool IsRentalEquipment => Equipment.OwnershipType == "Rental";

    // LOAD CURRENT EQUIPMENT ASSIGNMENT

    private async Task<bool> LoadAssignmentAsync(int id)
    {
        var assignment = await _context.ProjectEquipment.AsNoTracking().FirstOrDefaultAsync(pe => pe.ProjEquipID == id && pe.RemovedDate == null);

        if (assignment == null)
        {
            return false;
        }

        var project = await _context.Project.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectID == assignment.ProjectID);

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == assignment.EquipmentID);

        if (project == null || equipment == null)
        {
            return false;
        }

        Assignment = assignment;

        Project = project;

        Equipment = equipment;

        return true;
    }

    // CHECK EQUIPMENT REMOVAL ELIGIBILITY

    private async Task CheckRemovalEligibilityAsync()
    {
        CanRemove = false;

        RemovalBlockReason = string.Empty;

        // PROJECT MUST BE ACTIVE

        if (Project.ProjectStatus != "Active")
        {
            RemovalBlockReason = "Equipment can only be removed " + "from an active project.";

            return;
        }

        // EQUIPMENT MUST NOT BE ARCHIVED

        if (Equipment.IsSold || Equipment.IsOutOfService)
        {
            RemovalBlockReason = "Archived equipment cannot be removed " + "through the normal project removal process.";

            return;
        }

        // EQUIPMENT MUST NOT BE A RETURNED RENTAL

        if (Equipment.IsReturnedRental)
        {
            RemovalBlockReason = "Returned rental equipment cannot be " + "removed through the normal project " + "removal process.";

            return;
        }

        // VERIFY RENTAL AGREEMENT

        if (IsRentalEquipment)
        {
            var activeRentals = await _context.RentalEquipment.AsNoTracking().Where(r => r.EquipmentID == Equipment.EquipmentID && r.EndDate == null).ToListAsync();

            if (activeRentals.Count != 1)
            {
                RemovalBlockReason = "Equipment does not have exactly one " +  "active rental agreement.";

                return;
            }

            if (activeRentals[0].StartDate > Assignment.AssignedDate)
            {
                RemovalBlockReason = "The assignment predates the active " + "rental agreement.";

                return;
            }
        }

        // ENGINE MUST BE OFF

        if (Equipment.EngineStatus != "Off" || Equipment.EngineStartedAt.HasValue)
        {
            RemovalBlockReason = "The equipment engine must be Off " + "before removal.";

            return;
        }

        // CHECK ACTIVE OPERATOR SESSIONS

        bool activeSession = await _context.EquipmentSession.AnyAsync(es =>  es.EquipmentID == Equipment.EquipmentID && es.EndTime == null);

        if (activeSession)
        {
            RemovalBlockReason = "Equipment has an active operator session. " + "End the session before removing equipment.";

            return;
        }

        // CHECK CONFLICTING ASSIGNMENTS

        bool conflictingAssignment = await _context.ProjectEquipment.AnyAsync(pe => pe.EquipmentID == Equipment.EquipmentID && pe.ProjEquipID != Assignment.ProjEquipID && pe.RemovedDate == null);

        if (conflictingAssignment)
        {
            RemovalBlockReason = "Equipment has conflicting active assignments.";

            return;
        }

        // VALIDATE SIMULATION TIMESTAMP

        DateTime now = _simulationClock.UtcNowSeconds;

        if (Assignment.AssignedDate == default || now < Assignment.AssignedDate)
        {
            RemovalBlockReason = "The removal timestamp cannot precede " + "the equipment assignment timestamp.";

            return;
        }

        if (Equipment.LastTelemetryAt.HasValue && now < Equipment.LastTelemetryAt.Value)
        {
            RemovalBlockReason = "The removal timestamp cannot precede " + "the latest equipment telemetry.";

            return;
        }

        if (Equipment.EngineStatusChangedAt.HasValue &&  now < Equipment.EngineStatusChangedAt.Value)
        {
            RemovalBlockReason = "The removal timestamp cannot precede " + "the latest engine status change.";

            return;
        }

        // ALL OPERATIONAL REQUIREMENTS SATISFIED

        CanRemove = true;
    }

    // LOAD REMOVAL CONFIRMATION PAGE

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAssignmentAsync(id))
        {
            return NotFound();
        }

        await CheckRemovalEligibilityAsync();

        return Page();
    }

    // PROCESS EQUIPMENT REMOVAL

    public async Task<IActionResult> OnPostAsync(int id)
    {
        // RESTRICT DATABASE-CHANGING OPERATIONS

        if (!CanManageEquipment)
        {
            return Forbid();
        }

        try
        {
            // BEGIN DATABASE TRANSACTION

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // RELOAD CURRENT ASSIGNMENT

            if (!await LoadAssignmentAsync(id))
            {
                return NotFound();
            }

            // REVALIDATE REMOVAL ELIGIBILITY

            await CheckRemovalEligibilityAsync();

            if (!CanRemove)
            {
                ModelState.AddModelError(string.Empty, RemovalBlockReason);

                return Page();
            }

            // CAPTURE REMOVAL TIMESTAMP

            DateTime removalTime = _simulationClock.UtcNowSeconds;

            if (removalTime < Assignment.AssignedDate ||

                (Equipment.LastTelemetryAt.HasValue && removalTime < Equipment.LastTelemetryAt.Value) ||

                (Equipment.EngineStatusChangedAt.HasValue && removalTime < Equipment.EngineStatusChangedAt.Value))
            {
                CanRemove = false;

                RemovalBlockReason = "The removal timestamp conflicts " + "with existing equipment history.";

                ModelState.AddModelError( string.Empty, RemovalBlockReason);

                return Page();
            }

            int affectedRows = await _context.ProjectEquipment

                .Where(pe =>

                    pe.ProjEquipID == Assignment.ProjEquipID &&

                    pe.ProjectID == Project.ProjectID &&

                    pe.EquipmentID == Equipment.EquipmentID &&

                    pe.RemovedDate == null)

                .ExecuteUpdateAsync(setters => setters.SetProperty(pe => pe.RemovedDate, (DateTime?)removalTime));

            // VERIFY ASSIGNMENT WAS CLOSED

            if (affectedRows != 1)
            {
                await transaction.RollbackAsync();

                CanRemove = false;

                RemovalBlockReason = "The assignment has already changed. " + "Refresh the page before trying again.";

                ModelState.AddModelError(string.Empty, RemovalBlockReason);

                return Page();
            }

            // COMMIT DATABASE TRANSACTION

            await transaction.CommitAsync();

            // SUCCESS NOTIFICATION

            TempData["SuccessMessage"] =

                IsRentalEquipment

                    ? $"Rental equipment {Equipment.EquipmentNumber} " + "was removed from the project. " + "The rental agreement remains active."

                    : $"Equipment {Equipment.EquipmentNumber} " + "was removed from the project " + "and is now unassigned.";

            return RedirectToPage("./Details", new { id = Project.ProjectID });
        }
        catch (Exception ex) when (

            ex is DbUpdateException ||

            ex is System.Data.Common.DbException)
        {
            _context.ChangeTracker.Clear();

            if (!await LoadAssignmentAsync(id))
            {
                return NotFound();
            }

            await CheckRemovalEligibilityAsync();

            ModelState.AddModelError(string.Empty, "Equipment could not be removed. " + "Please refresh the page and try again.");

            return Page();
        }
    }
    // FORMAT UTC TIMESTAMPS AS CENTRAL TIME

    public string FormatDateTime(DateTime? value)
    {
        if (!value.HasValue || value.Value == default)
        {
            return "—";
        }

        DateTime utc = DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc(utc, CentralTimeZone);

        string abbreviation = CentralTimeZone.IsDaylightSavingTime(new DateTimeOffset(utc)) ? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }
}

