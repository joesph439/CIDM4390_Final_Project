using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class CancelModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    private readonly MaintenanceStatusService _maintenanceStatusService;
    public CancelModel(ApplicationDbContext context, SimulationClock simulationClock, MaintenanceStatusService maintenanceStatusService)
    {
        _context = context;
        _simulationClock = simulationClock;
        _maintenanceStatusService = maintenanceStatusService;
    }

    // Maintenance Information

    public HeavyEquipmentMonitoring.Models.Maintenance Maintenance { get; set; } = new();

    // Equipment Information

    public int EquipmentID {get; set;}
    public string EquipmentNumber {get; set;} = string.Empty;
    public string EquipmentType {get; set;} = string.Empty;
    public string EquipmentModel {get; set;} = string.Empty;
    public string EngineStatus {get; set;} = string.Empty;
    public double CurrentEngineHours {get; set;}
    public bool IsArchived {get; set;}

    // Maintenance Status

    public string DisplayStatus {get; set;} = string.Empty;
    public double? RemainingEngineHours {get; set;}

    // Cancellation Eligibility

    public bool CanCancel {get; set;}
    public string? CancellationRestriction {get; set;}

    // Cancellation Form

    [BindProperty]
    public CancellationInput Input { get; set; } = new();

    public class CancellationInput
    {
        [Required(ErrorMessage ="Enter a cancellation reason.")]
        [MaxLength(500, ErrorMessage ="Cancellation reason cannot exceed 500 characters.")]
        public string Reason {get; set;} = string.Empty;
    }

    // Load Cancellation Page

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var maintenance = await _context.Maintenance.AsNoTracking().FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (maintenance == null)
        {
            return NotFound();
        }

        bool loaded = await LoadCancellationInformationAsync(maintenance);

        if (!loaded)
        {
            return NotFound();
        }

        return Page();
    }

    // Load Maintenance and Equipment Information

    private async Task<bool> LoadCancellationInformationAsync(HeavyEquipmentMonitoring.Models.Maintenance maintenance)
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

        IsArchived = equipment.IsSold || equipment.IsOutOfService;

        // Calculate Display Status

        DisplayStatus = _maintenanceStatusService.GetDisplayStatus(maintenance, CurrentEngineHours);

        RemainingEngineHours = maintenance.Status == "Scheduled" || maintenance.Status == "In Progress" ? _maintenanceStatusService.GetRemainingHours(maintenance, CurrentEngineHours) : null;

        // Determine Cancellation Eligibility

        CanCancel = maintenance.Status == "Scheduled" || maintenance.Status == "In Progress";

        CancellationRestriction = null;

        if (!CanCancel)
        {
            CancellationRestriction = "Only scheduled or in-progress " + "maintenance can be cancelled.";
        }

        return true;
    }

    // Cancel Maintenance

    public async Task<IActionResult> OnPostAsync(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var maintenance = await _context.Maintenance.FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (maintenance == null)
        {
            return NotFound();
        }

        bool loaded = await LoadCancellationInformationAsync(maintenance);

        if (!loaded)
        {
            return NotFound();
        }

        // Verify Cancellation Eligibility

        if (!CanCancel)
        {
            ModelState.AddModelError(string.Empty, CancellationRestriction ?? "This maintenance cannot be cancelled.");

            return Page();
        }

        // Validate Cancellation Reason

        if (string.IsNullOrWhiteSpace(Input.Reason))
        {
            ModelState.AddModelError( "Input.Reason", "Enter a valid cancellation reason.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Preserve Existing Maintenance Notes

        string cancellationNote = "Cancellation Reason: " + Input.Reason.Trim();

        string updatedNotes = string.IsNullOrWhiteSpace(maintenance.Notes) ? cancellationNote : maintenance.Notes.TrimEnd() + "\n\n" + cancellationNote;

        if (updatedNotes.Length > 2000)
        {
            ModelState.AddModelError("Input.Reason", "Existing notes and cancellation reason " + "cannot exceed 2,000 characters combined.");

            return Page();
        }

        // Capture Simulation Timestamp

        DateTime now = _simulationClock.UtcNowSeconds;

        if (now < maintenance.CreatedAt || (maintenance.StartedAt.HasValue && now < maintenance.StartedAt.Value))
        {
            ModelState.AddModelError(string.Empty, "The cancellation timestamp cannot " + "precede the maintenance creation " + "or start timestamp.");

            return Page();
        }

        // Cancel Maintenance

        maintenance.Status = "Cancelled";

        maintenance.CancelledAt = now;

        maintenance.Notes = updatedNotes;

        // Preserve equipment engine status.
        // Preserve project and crew assignments.
        // Preserve the original maintenance history.

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Maintenance cancelled successfully " + $"for equipment #{EquipmentNumber}.";

        return RedirectToPage("./Details", new { id });
    }
}
