using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class ScheduleModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    public ScheduleModel(ApplicationDbContext context, SimulationClock simulationClock)
    {
        _context = context;
        _simulationClock = simulationClock;
    }

    [BindProperty]
    public MaintenanceInput Input {get; set;} = new();
    public List<EquipmentOption> EquipmentList {get; set;} = new();
    public string[] MaintenanceTypes {get;} =
    {
        "Preventive",
        "Corrective",
        "Inspection"
    };
    public string[] Priorities {get;} =
    {
        "Low",
        "Normal",
        "High",
        "Critical"
    };
    public class MaintenanceInput
    {
        [Required(ErrorMessage = "Select equipment.")]
        public int? EquipmentID {get; set;}

        [Required]
        [MaxLength(50)]
        public string MaintenanceType {get; set;} = "Preventive";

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

    // Equipment Dropdown Model

    public class EquipmentOption
    {
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public double TotalEngineHours {get; set;}
        public string EngineStatus {get; set;} = string.Empty;
    }

    // Load Schedule Page

    public async Task OnGetAsync(int? equipmentID)
    {
        await LoadEquipmentAsync();

        if (equipmentID.HasValue && EquipmentList.Any(e =>e.EquipmentID == equipmentID.Value))
        {
            Input.EquipmentID = equipmentID.Value;
        }
    }

    // Load Available Equipment

    private async Task LoadEquipmentAsync()
    {
        EquipmentList = await _context.Equipment.AsNoTracking()
            .Where(e => !e.IsSold && !e.IsOutOfService)
            .OrderBy(e => e.EquipmentNumber)
            .Select(e => new EquipmentOption
            {
                EquipmentID = e.EquipmentID,

                EquipmentNumber = e.EquipmentNumber.ToString(),

                EquipmentType = e.EquipmentType,

                EquipmentModel = e.EquipmentModel,

                TotalEngineHours = e.TotalEngineHours,

                EngineStatus = e.EngineStatus
            })

            .ToListAsync();
    }

    // Schedule Maintenance

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadEquipmentAsync();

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

        // Validate Required Engine Hour Deadline

        if ((Input.MaintenanceType == "Preventive" || Input.MaintenanceType == "Inspection") && !Input.DueEngineHours.HasValue)
        {
            ModelState.AddModelError("Input.DueEngineHours", "Due engine hours are required for " + "this maintenance type.");
        }

        // Validate Engine Hour Values

        if (Input.DueEngineHours.HasValue &&
            (!double.IsFinite(Input.DueEngineHours.Value) || Input.DueEngineHours.Value < 0))
        {
            ModelState.AddModelError("Input.DueEngineHours", "Enter valid, nonnegative engine hours.");
        }

        if (Input.ServiceIntervalHours.HasValue && (!double.IsFinite(Input.ServiceIntervalHours.Value) || Input.ServiceIntervalHours.Value <= 0))
        {
            ModelState.AddModelError("Input.ServiceIntervalHours", "Enter a valid positive service interval.");
        }

        if (string.IsNullOrWhiteSpace(Input.ServiceType))
        {
            ModelState.AddModelError("Input.ServiceType", "Enter the service being scheduled.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Verify Equipment Still Exists

        var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == Input.EquipmentID);

        if (equipment == null)
        {
            ModelState.AddModelError("Input.EquipmentID", "The selected equipment does not exist.");
            return Page();
        }

        // Prevent Maintenance on Archived Equipment

        if (equipment.IsSold ||equipment.IsOutOfService)
        {
            ModelState.AddModelError("Input.EquipmentID", "Maintenance cannot be scheduled " + "for archived equipment.");
            return Page();
        }

        string serviceType = Input.ServiceType.Trim();

        string normalizedService = serviceType.ToUpperInvariant();

        // Prevent Duplicate Open Maintenance

        bool duplicateExists =await _context.Maintenance.AnyAsync(m =>

                m.EquipmentID == equipment.EquipmentID
                && m.ServiceType.ToUpper() == normalizedService
                && (m.Status == "Scheduled" || m.Status == "In Progress"));

        if (duplicateExists)
        {
            ModelState.AddModelError("Input.ServiceType", "An open maintenance record already " + "exists for this equipment and service.");

            return Page();
        }

        // Create Maintenance Record

        var maintenance =
            new HeavyEquipmentMonitoring.Models.Maintenance
            {
                EquipmentID = equipment.EquipmentID,

                MaintenanceType = Input.MaintenanceType,

                ServiceType = serviceType,

                Description = Input.Description?.Trim(),

                DueEngineHours = Input.DueEngineHours,

                ServiceIntervalHours = Input.ServiceIntervalHours,

                Priority = Input.Priority,

                Status = "Scheduled",

                CreatedAt = _simulationClock.UtcNowSeconds,

                StartedAt = null,

                ServiceDate = null,

                CancelledAt = null,

                TotalEngineHours = null,

                CompletedByUserID = null,

                ServiceCost = null,

                Notes = Input.Notes?.Trim()
            };

        _context.Maintenance.Add(maintenance);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Maintenance scheduled successfully " + $"for equipment #{equipment.EquipmentNumber}.";

        return RedirectToPage("./Index");
    }
}
