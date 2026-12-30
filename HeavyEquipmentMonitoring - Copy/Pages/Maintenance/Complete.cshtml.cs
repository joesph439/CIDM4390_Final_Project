using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class CompleteModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    private readonly EngineHourService _engineHourService;
    public CompleteModel(ApplicationDbContext context, SimulationClock simulationClock, EngineHourService engineHourService)
    {
        _context = context;
        _simulationClock = simulationClock;
        _engineHourService = engineHourService;
    }
    public HeavyEquipmentMonitoring.Models.Maintenance Maintenance {get; set;} = new();
    public int EquipmentID {get; set;}
    public string EquipmentNumber {get; set;} = string.Empty;
    public string EquipmentType {get; set;} = string.Empty;
    public string EquipmentModel {get; set;} = string.Empty;
    public string EngineStatus {get; set;} = string.Empty;
    public double CurrentEngineHours {get; set;}
    public double? RemainingEngineHours {get; set;}

    // Completion Eligibility
    public bool CanComplete {get; set;}
    public string? CompletionRestriction {get; set;}
    public string CompletedByName {get; set;} = string.Empty;

    // Completion Form

    [BindProperty]
    public CompletionInput Input {get; set;} = new();
    public class CompletionInput
    {
        [Required(ErrorMessage = "Enter the service cost.")]

        [Range(typeof(decimal), "0", "9999999999999999.99", ErrorMessage = "Enter a valid nonnegative service cost.")]
        public decimal? ServiceCost {get; set;}

        [MaxLength(2000)]
        public string? CompletionNotes {get; set;}
    }

    // Load Completion Page
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var maintenance = await _context.Maintenance.AsNoTracking().FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (maintenance == null)
        {
            return NotFound();
        }

        bool loaded = await LoadCompletionInformationAsync(maintenance);

        if (!loaded)
        {
            return NotFound();
        }

        return Page();
    }

    // Load Maintenance and Equipment Information

    private async Task<bool> LoadCompletionInformationAsync(HeavyEquipmentMonitoring.Models.Maintenance maintenance)
    {
        Maintenance = maintenance;

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == maintenance.EquipmentID);

        if (equipment == null)
        {
            return false;
        }

        EquipmentID = equipment.EquipmentID;

        EquipmentNumber = equipment.EquipmentNumber.ToString();

        EquipmentType = equipment.EquipmentType;

        EquipmentModel = equipment.EquipmentModel;

        EngineStatus = equipment.EngineStatus;

        CurrentEngineHours = equipment.TotalEngineHours;

        RemainingEngineHours = maintenance.DueEngineHours.HasValue ? maintenance.DueEngineHours.Value - CurrentEngineHours : null;

        CompletedByName = User.Identity?.Name ?? "Not signed in";

        CanComplete = true;

        CompletionRestriction = null;

        if (maintenance.Status != "In Progress")
        {
            CanComplete = false;

            CompletionRestriction ="Only in-progress maintenance " +"can be completed.";
        }
        else if (equipment.IsSold || equipment.IsOutOfService)
        {
            CanComplete = false;

            CompletionRestriction = "Maintenance cannot be completed " + "for archived equipment.";
        }
        else if (!maintenance.StartedAt.HasValue)
        {
            CanComplete = false;

            CompletionRestriction = "The maintenance start timestamp " + "is missing.";
        }
        else if (User.Identity?.IsAuthenticated != true)
        {
            CanComplete = false;

            CompletionRestriction = "You must sign in before " + "completing maintenance.";
        }

        return true;
    }

    // Complete Maintenance

    public async Task<IActionResult> OnPostAsync(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var maintenance = await _context.Maintenance.FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (maintenance == null)
        {
            return NotFound();
        }

        bool loaded =
            await LoadCompletionInformationAsync(maintenance);

        if (!loaded)
        {
            return NotFound();
        }

        // Verify Completion Eligibility

        if (!CanComplete)
        {
            ModelState.AddModelError(string.Empty, CompletionRestriction ?? "This maintenance cannot be completed.");

            return Page();
        }

        // Verify Signed-In User

        string? userID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            ModelState.AddModelError(string.Empty, "A valid signed-in user is required.");

            return Page();
        }

        bool userExists = await _context.Users.AnyAsync(u => u.Id == userID);

        if (!userExists)
        {
            ModelState.AddModelError(string.Empty, "The signed-in user could not be found.");

            return Page();
        }

        // Validate Service Cost

        if (Input.ServiceCost.HasValue && decimal.Round(Input.ServiceCost.Value, 2) != Input.ServiceCost.Value)
        {
            ModelState.AddModelError("Input.ServiceCost", "Service cost cannot contain more " + "than two decimal places.");
        }

        // Preserve Existing Notes

        string? updatedNotes = maintenance.Notes;

        if (!string.IsNullOrWhiteSpace(Input.CompletionNotes))
        {
            string completionNotes = "Completion Notes: " + Input.CompletionNotes.Trim();

            updatedNotes = string.IsNullOrWhiteSpace(maintenance.Notes) ? completionNotes : maintenance.Notes.TrimEnd() + "\n\n" + completionNotes;
        }

        if (updatedNotes != null && updatedNotes.Length > 2000)
        {
            ModelState.AddModelError("Input.CompletionNotes", "Existing notes and completion notes " + "cannot exceed 2,000 characters combined.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Retrieve Tracked Equipment

        var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == maintenance.EquipmentID);

        if (equipment == null)
        {
            return NotFound();
        }

        // Capture Completion Timestamp

        DateTime now = _simulationClock.UtcNowSeconds;

        if (now < maintenance.CreatedAt || now < maintenance.StartedAt!.Value)
        {
            ModelState.AddModelError(string.Empty, "The completion timestamp cannot " + "precede the maintenance start time.");

            return Page();
        }

        // Record Pending Engine Usage

        bool engineIsOn = equipment.EngineStatus == "Running" || equipment.EngineStatus == "Idle";

        if (engineIsOn)
        {
            if (!equipment.LastTelemetryAt.HasValue)
            {
                ModelState.AddModelError(string.Empty, "The equipment telemetry " + "checkpoint is missing.");

                return Page();
            }

            DateTime lastTelemetry = DateTime.SpecifyKind(equipment.LastTelemetryAt.Value, DateTimeKind.Utc);

            if (now < lastTelemetry)
            {
                ModelState.AddModelError(string.Empty, "The simulation clock is behind " + "the latest telemetry timestamp.");

                return Page();
            }

            if (now > lastTelemetry)
            {
                bool recorded = await _engineHourService.RecordEngineHoursAsync(equipment.EquipmentID, lastTelemetry, now);

                if (!recorded)
                {
                    ModelState.AddModelError(string.Empty, "Pending engine hours could not " + "be recorded. Maintenance has " + "not been completed.");

                    return Page();
                }
            }
        }

        // Refresh Equipment Meter

        await _context.Entry(equipment).ReloadAsync();

        // Complete Maintenance Record

        maintenance.Status = "Completed";

        maintenance.ServiceDate = now;

        maintenance.TotalEngineHours = equipment.TotalEngineHours;

        maintenance.ServiceCost = Input.ServiceCost!.Value;

        maintenance.CompletedByUserID = userID;

        maintenance.Notes = updatedNotes;

        // Preserve Engine Status,
        // Project Assignment and Crew Assignment.

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Maintenance completed successfully " + $"for equipment #{equipment.EquipmentNumber}.";

        return RedirectToPage("./Details", new { id });
    }
}
