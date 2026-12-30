using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class EditModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly MaintenanceStatusService _maintenanceStatusService;

    public EditModel(ApplicationDbContext context, MaintenanceStatusService maintenanceStatusService)
    {
        _context = context;
        _maintenanceStatusService = maintenanceStatusService;
    }

    // Maintenance Record Information

    public int MaintenanceID {get; set;}
    public int EquipmentID {get; set;}
    public string EquipmentNumber {get; set;} = string.Empty;
    public string EquipmentType {get; set;} = string.Empty;
    public string EquipmentModel {get; set;} = string.Empty;
    public double CurrentEngineHours {get; set;}
    public string CurrentStatus {get; set;} = string.Empty;
    public DateTime CreatedAt {get; set;}
    public bool CanEdit {get; set;}
    public string? EditRestriction {get; set;}

    [BindProperty]
    public MaintenanceInput Input {get; set;} = new();
    public string[] MaintenanceTypes {get;} =
    {
        "Preventive",
        "Corrective",
        "Inspection"
    };

    // Allowed Priorities

    public string[] Priorities {get;} =
    {
        "Low",
        "Normal",
        "High",
        "Critical"
    };

    // Form Input Model
    public class MaintenanceInput
    {
        [Required]
        [MaxLength(50)]
        public string MaintenanceType {get; set;} = string.Empty;

        [Required]
        [MaxLength(100)]
        public string ServiceType {get; set;} = string.Empty;

        [MaxLength(1000)]
        public string? Description {get; set;}

        [Range(0, double.MaxValue)]
        public double? DueEngineHours {get; set;}

        [Range(0.01, double.MaxValue)]
        public double? ServiceIntervalHours {get; set;}

        [Required]
        [MaxLength(20)]
        public string Priority {get; set;} = "Normal";

        [MaxLength(2000)]
        public string? Notes {get; set;}
    }

    // Load Edit Page

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var record = await _context.Maintenance.AsNoTracking().FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (record == null)
        {
            return NotFound();
        }

        bool loaded = await LoadMaintenanceInformationAsync(record);

        if (!loaded)
        {
            return NotFound();
        }

        // Populate Existing Maintenance Information

        Input = new MaintenanceInput
        {
            MaintenanceType = record.MaintenanceType,

            ServiceType = record.ServiceType,

            Description = record.Description,

            DueEngineHours = record.DueEngineHours,

            ServiceIntervalHours = record.ServiceIntervalHours,

            Priority = record.Priority,

            Notes = record.Notes
        };

        return Page();
    }

    // Load Equipment and Maintenance Information

    private async Task<bool> LoadMaintenanceInformationAsync(HeavyEquipmentMonitoring.Models.Maintenance record)
    {
        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == record.EquipmentID);

        if (equipment == null)
        {
            return false;
        }

        MaintenanceID = record.MaintenanceID;

        EquipmentID = equipment.EquipmentID;

        EquipmentNumber = equipment.EquipmentNumber.ToString();

        EquipmentType = equipment.EquipmentType;

        EquipmentModel = equipment.EquipmentModel;

        CurrentEngineHours = equipment.TotalEngineHours;

        CreatedAt = record.CreatedAt;

        CurrentStatus =_maintenanceStatusService.GetDisplayStatus(record, CurrentEngineHours);

        // Verify Editing Eligibility

        CanEdit = true;

        EditRestriction = null;

        if (equipment.IsSold || equipment.IsOutOfService)
        {
            CanEdit = false;

            EditRestriction = "Maintenance records for archived " + "equipment cannot be edited.";
        }
        else if (record.Status != "Scheduled")
        {
            CanEdit = false;

            EditRestriction = $"Maintenance with a status of " + $"{record.Status} cannot be edited.";
        }

        return true;
    }

    // Save Maintenance Changes

    public async Task<IActionResult> OnPostAsync(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var record = await _context.Maintenance.FirstOrDefaultAsync(m => m.MaintenanceID == id);

        if (record == null)
        {
            return NotFound();
        }

        bool loaded = await LoadMaintenanceInformationAsync(record);

        if (!loaded)
        {
            return NotFound();
        }

        // Recheck Editing Eligibility

        if (!CanEdit)
        {
            ModelState.AddModelError(string.Empty, EditRestriction ?? "This maintenance record cannot be edited.");

            return Page();
        }

        // Validate Maintenance Type

        if (!MaintenanceTypes.Contains(Input.MaintenanceType))
        {
            ModelState.AddModelError( "Input.MaintenanceType", "Select a valid maintenance type.");
        }

        // Validate Priority

        if (!Priorities.Contains(Input.Priority))
        {
            ModelState.AddModelError("Input.Priority", "Select a valid priority.");
        }

        // Validate Required Deadline

        if ((Input.MaintenanceType == "Preventive" || Input.MaintenanceType == "Inspection") && !Input.DueEngineHours.HasValue)
        {
            ModelState.AddModelError("Input.DueEngineHours", "Due engine hours are required for " + "this maintenance type.");
        }

        // Validate Engine Hours

        if (Input.DueEngineHours.HasValue && (!double.IsFinite(Input.DueEngineHours.Value) || Input.DueEngineHours.Value < 0))
        {
            ModelState.AddModelError( "Input.DueEngineHours", "Enter valid, nonnegative engine hours.");
        }

        // Validate Service Interval

        if (Input.ServiceIntervalHours.HasValue && (!double.IsFinite(Input.ServiceIntervalHours.Value) || Input.ServiceIntervalHours.Value < 0.01))
        {
            ModelState.AddModelError("Input.ServiceIntervalHours", "Enter a service interval of at least 0.01 hours.");
        }

        // Validate Service Name

        if (string.IsNullOrWhiteSpace(Input.ServiceType))
        {
            ModelState.AddModelError("Input.ServiceType", "Enter the service being scheduled.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        string serviceType = Input.ServiceType.Trim();

        string normalizedService = serviceType.ToUpperInvariant();

        // Prevent Duplicate Open Maintenance

        bool duplicateExists = await _context.Maintenance.AnyAsync(m =>

                m.MaintenanceID != record.MaintenanceID
                && m.EquipmentID == record.EquipmentID
                && m.ServiceType.ToUpper() == normalizedService
                && (m.Status == "Scheduled" || m.Status == "In Progress"));

        if (duplicateExists)
        {
            ModelState.AddModelError(
                "Input.ServiceType",
                "Another open maintenance record " +
                "already exists for this equipment " +
                "and service.");

            return Page();
        }

        // Update Editable Properties Only

        record.MaintenanceType = Input.MaintenanceType;

        record.ServiceType = serviceType;

        record.Description = Input.Description?.Trim();

        record.DueEngineHours = Input.DueEngineHours;

        record.ServiceIntervalHours = Input.ServiceIntervalHours;

        record.Priority = Input.Priority;

        record.Notes = Input.Notes?.Trim();

        // Save Changes

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Maintenance updated successfully " + $"for equipment #{EquipmentNumber}.";

        return RedirectToPage("./Index");
    }
}
