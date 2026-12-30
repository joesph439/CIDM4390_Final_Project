using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class DetailsModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly MaintenanceStatusService  _maintenanceStatusService;
    private readonly SimulationClock _simulationClock;
    public DetailsModel(ApplicationDbContext context, MaintenanceStatusService maintenanceStatusService, SimulationClock simulationClock)
    {
        _context = context;
        _maintenanceStatusService = maintenanceStatusService;
        _simulationClock = simulationClock;
    }
    public HeavyEquipmentMonitoring.Models.Maintenance Maintenance {get; set;} = new();
    public int EquipmentID {get; set;}
    public string EquipmentNumber {get; set;} = string.Empty;
    public string EquipmentType {get; set;} = string.Empty;
    public string EquipmentModel {get; set;} = string.Empty;
    public string EngineStatus {get; set;} = string.Empty;
    public double CurrentEngineHours {get; set;}
    public bool IsArchived {get; set;}

    // Current Project Assignment
    public int? ProjectID {get; set;}
    public string ProjectName {get; set;} = "Standby";
    public string CrewType {get; set;} = "Unassigned";
    public bool HasAssignmentConflict {get; set;}

    // Maintenance Status
    public string DisplayStatus {get; set;} = string.Empty;
    public string DeadlineStatus {get; set;} = string.Empty;
    public double OverdueEngineHours {get; set;}
    public double? RemainingEngineHours {get; set;}

    // Completion Information
    public string? CompletedByName {get; set;}

    // Maintenance Action Permissions
    public bool CanEdit {get; set;}
    public bool CanStart {get; set;}
    public bool CanComplete {get; set;}
    public bool CanCancel {get; set;}
    public bool HasActiveSession {get; set;}
    public string? StartRestriction {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? ReturnTo {get; set;}

    // Load Maintenance Details

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var maintenance = await _context.Maintenance.AsNoTracking().FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (maintenance == null)
        {
            return NotFound();
        }

        Maintenance = maintenance;

        // Load Equipment Information

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == Maintenance.EquipmentID);

        if (equipment == null)
        {
            return NotFound();
        }

        EquipmentID = equipment.EquipmentID;

        EquipmentNumber = equipment.EquipmentNumber.ToString();

        EquipmentType = equipment.EquipmentType;

        EquipmentModel = equipment.EquipmentModel;

        EngineStatus = equipment.EngineStatus;

        CurrentEngineHours = equipment.TotalEngineHours;

        IsArchived = equipment.IsSold || equipment.IsOutOfService;

        // Calculate Maintenance Display Status

        DisplayStatus = _maintenanceStatusService.GetDisplayStatus(Maintenance, CurrentEngineHours);

        DeadlineStatus = _maintenanceStatusService.GetDeadlineStatus(Maintenance, CurrentEngineHours);

        OverdueEngineHours = _maintenanceStatusService.GetOverdueHours(Maintenance, CurrentEngineHours);

        // Calculate Remaining Engine Hours
        // Completed records use the service meter reading.

        if (Maintenance.DueEngineHours.HasValue)
        {
            if (Maintenance.Status == "Completed")
            {
                if (Maintenance.TotalEngineHours.HasValue)
                {
                    RemainingEngineHours = Maintenance.DueEngineHours.Value - Maintenance.TotalEngineHours.Value;
                }
            }
            else if (Maintenance.Status != "Cancelled")
            {
                RemainingEngineHours = Maintenance.DueEngineHours.Value - CurrentEngineHours;
            }
        }

        // Load Current Project and Crew Assignment

        await LoadProjectAssignmentAsync();

        // Check Active Operator Sessions

        HasActiveSession = await _context.EquipmentSession.AsNoTracking().AnyAsync(s => s.EquipmentID == EquipmentID && s.EndTime == null);

        // Load User Who Completed Maintenance

        if (!string.IsNullOrWhiteSpace(Maintenance.CompletedByUserID))
        {
            var completedBy = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == Maintenance.CompletedByUserID);

            CompletedByName =
                completedBy?.UserName ??
                completedBy?.Email ??
                "Unknown User";
        }

        // Determine Available Actions

        await LoadActionPermissionsAsync();

        return Page();
    }

    // Load Current Project Assignment

    private async Task LoadProjectAssignmentAsync()
    {
        var assignments = await (

            from assignment in _context.ProjectEquipment.AsNoTracking()
            join project in _context.Project.AsNoTracking()

            on assignment.ProjectID
            equals project.ProjectID

            where assignment.EquipmentID == EquipmentID && assignment.RemovedDate == null

            select new
                {
                    project.ProjectID,

                    project.ProjectName,

                    assignment.CrewType
                }

        ).ToListAsync();

        if (assignments.Count > 1)
        {
            HasAssignmentConflict = true;

            ProjectName = "Assignment Conflict";

            CrewType = "Unknown";

            return;
        }

        var currentAssignment = assignments.FirstOrDefault();

        if (currentAssignment != null)
        {
            ProjectID = currentAssignment.ProjectID;

            ProjectName = currentAssignment.ProjectName;

            CrewType = currentAssignment.CrewType;
        }
    }

    // Determine Maintenance Action Eligibility

    private async Task LoadActionPermissionsAsync()
    {
        bool isScheduled = Maintenance.Status == "Scheduled";

        bool isInProgress = Maintenance.Status == "In Progress";

        CanEdit = isScheduled && !IsArchived;

        CanCancel = isScheduled || isInProgress;

        CanComplete = isInProgress && !IsArchived;

        CanStart = false;

        // Only Scheduled Maintenance Can Be Started

        if (!isScheduled)
        {
            return;
        }

        // Prevent Maintenance on Archived Equipment

        if (IsArchived)
        {
            StartRestriction = "Archived equipment cannot begin maintenance.";

            return;
        }

        // Prevent Conflicting Project Assignments

        if (HasAssignmentConflict)
        {
            StartRestriction = "Resolve conflicting project assignments " + "before starting maintenance.";

            return;
        }

        // Equipment Must Be Off

        if (EngineStatus != "Off")
        {
            StartRestriction = "Equipment must be Off before " + "maintenance can begin.";

            return;
        }

        // Prevent Maintenance During Active Sessions

        if (HasActiveSession)
        {
            StartRestriction = "End the active operator session " + "before starting maintenance.";

            return;
        }

        // Prevent Multiple In-Progress Services

        bool anotherMaintenanceInProgress = await _context.Maintenance.AnyAsync(m => m.EquipmentID == EquipmentID && m.MaintenanceID != Maintenance.MaintenanceID && m.Status == "In Progress");

        if (anotherMaintenanceInProgress)
        {
            StartRestriction = "Another maintenance service is " + "already in progress for this equipment.";

            return;
        }

        CanStart = true;
    }


    public async Task<IActionResult> OnPostStartAsync(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Retrieve Maintenance Record

        var maintenance = await _context.Maintenance.FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (maintenance == null)
        {
            return NotFound();
        }

        // Verify Maintenance Status

        if (maintenance.Status != "Scheduled")
        {
            TempData["ErrorMessage"] = "Only scheduled maintenance can be started.";

        return RedirectToPage("./Details", new { id });
        }

        // Retrieve Assigned Equipment

        var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == maintenance.EquipmentID);

        if (equipment == null)
        {
            return NotFound();
        }

        // Prevent Maintenance on Archived Equipment

        if (equipment.IsSold || equipment.IsOutOfService)
        {
            TempData["ErrorMessage"] = "Archived equipment cannot begin maintenance.";

            return RedirectToPage("./Details", new { id });
        }

        // Verify Engine Status

        if (equipment.EngineStatus != "Off")
        {
            TempData["ErrorMessage"] = "Equipment must be Off before " + "maintenance can begin.";

            return RedirectToPage("./Details", new { id });
        }

        // Check Active Operator Sessions

        bool hasActiveSession = await _context.EquipmentSession.AnyAsync(s => s.EquipmentID == equipment.EquipmentID && s.EndTime == null);

        if (hasActiveSession)
        {
            TempData["ErrorMessage"] = "End the active operator session " + "before starting maintenance.";

            return RedirectToPage("./Details", new { id });
        }

        // Check Project Assignment Conflicts

        int activeAssignments = await _context.ProjectEquipment.CountAsync(p => p.EquipmentID == equipment.EquipmentID && p.RemovedDate == null);

        if (activeAssignments > 1)
        {
            TempData["ErrorMessage"] = "Resolve conflicting project assignments " + "before starting maintenance.";

            return RedirectToPage("./Details", new { id });
        }

        // Prevent Multiple In-Progress Services

        bool anotherMaintenanceInProgress = await _context.Maintenance.AnyAsync(m => m.EquipmentID == equipment.EquipmentID && m.MaintenanceID != maintenance.MaintenanceID && m.Status == "In Progress");

        if (anotherMaintenanceInProgress)
        {
            TempData["ErrorMessage"] = "Another maintenance service is already " + "in progress for this equipment.";

            return RedirectToPage("./Details", new { id });
        }

        // Capture Simulation Timestamp

        DateTime now = _simulationClock.UtcNowSeconds;

        if (now < maintenance.CreatedAt)
        {
            TempData["ErrorMessage"] = "Maintenance cannot start before " + "its creation timestamp.";

            return RedirectToPage("./Details", new { id });
        }

        // Start Maintenance

        maintenance.Status = "In Progress";

        maintenance.StartedAt = now;

        // Equipment engine status remains unchanged.
        // Project and crew assignments remain unchanged.

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Maintenance started successfully " + $"for equipment #{equipment.EquipmentNumber}.";

        return RedirectToPage("./Details", new { id });
    }
}
