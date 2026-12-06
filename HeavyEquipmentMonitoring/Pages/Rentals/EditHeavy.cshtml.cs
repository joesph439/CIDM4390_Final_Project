using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

using EquipmentEntity = HeavyEquipmentMonitoring.Models.Equipment;

namespace HeavyEquipmentMonitoring.Pages.Rentals;

[Authorize(Roles = "Admin,Supervisor,Office Staff")]
public class EditHeavyModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private readonly RentalStatusService _rentalStatusService;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    public EditHeavyModel( ApplicationDbContext context, SimulationClock clock, RentalStatusService rentalStatusService)
    {
        _context = context;
        _clock = clock;
        _rentalStatusService = rentalStatusService;
    }

    // EXISTING RENTAL AND EQUIPMENT RECORDS
    public RentalEquipment RentalRecord {get; private set;} = null!;
    public EquipmentEntity EquipmentRecord {get; private set;} = null!;

    [BindProperty]
    public HeavyRentalEditInput Input {get; set;} = new();
    public List<string> RateTypes {get;} = new()
    {
        "Daily",
        "Weekly",
        "Monthly"
    };

    // RENTAL STATUS AND ENGINE HOURS
    public string RentalStatus {get; private set;} = string.Empty;
    public double? RentalHoursUsed {get; private set;}
    public string CurrentProjectName {get; private set;} = "Unassigned";
    public string CurrentCrewType {get; private set;} = "—";
    public bool HasAssignmentConflict {get; private set;}

    // LOAD EDIT PAGE

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadRentalAsync(id))
        {
            return NotFound();
        }

        // RETURNED RENTALS ARE READ-ONLY

        if (!_rentalStatusService.IsActive(RentalRecord.EndDate))
        {
            return RedirectToPage("./HeavyDetails", new { id });
        }

        // LOAD EXISTING EDITABLE VALUES

        Input = new HeavyRentalEditInput
        {
            RentalCompany = RentalRecord.RentalCompany,

            RentalAgreementNumber = RentalRecord.RentalAgreementNumber,

            RentalRate = RentalRecord.RentalRate,

            RateType = RentalRecord.RateType,

            Notes = RentalRecord.Notes
        };

        return Page();
    }

    // SAVE RENTAL CHANGES

    public async Task<IActionResult> OnPostAsync(int id)
    {
        string? userID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            return Challenge();
        }

        // LOAD DISPLAY INFORMATION

        if (!await LoadRentalAsync(id))
        {
            return NotFound();
        }

        // PREVENT EDITING RETURNED RENTALS

        if (!_rentalStatusService.IsActive(RentalRecord.EndDate))
        {
            return RedirectToPage("./HeavyDetails", new { id });
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // NORMALIZE INPUT

        Input.RentalCompany = Input.RentalCompany.Trim();

        Input.RentalAgreementNumber = NormalizeOptional(Input.RentalAgreementNumber);

        Input.RateType = NormalizeOptional(Input.RateType);

        Input.Notes = NormalizeOptional(Input.Notes);

        // VALIDATE RENTAL COMPANY

        if (string.IsNullOrWhiteSpace(Input.RentalCompany))
        {
            ModelState.AddModelError("Input.RentalCompany", "Rental company is required.");
        }

        // VALIDATE RENTAL RATE

        if (Input.RentalRate.HasValue)
        {
            if (Input.RentalRate.Value < 0)
            {
                ModelState.AddModelError("Input.RentalRate", "Rental rate cannot be negative.");
            }

            if (decimal.Round(Input.RentalRate.Value, 2) != Input.RentalRate.Value)
            {
                ModelState.AddModelError("Input.RentalRate", "Rental rate cannot exceed two decimal places.");
            }

            if (string.IsNullOrWhiteSpace(Input.RateType) || !RateTypes.Contains(Input.RateType))
            {
                ModelState.AddModelError("Input.RateType", "Select a valid rental rate type.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(Input.RateType))
        {
            ModelState.AddModelError("Input.RentalRate", "Enter a rental rate when a rate type is selected.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // SIMULATED OPERATIONAL TIMESTAMP

        DateTime now = _clock.UtcNowSeconds;

        if (now < RentalRecord.CreatedAt || now < RentalRecord.StartDate || (RentalRecord.UpdatedAt.HasValue && now < RentalRecord.UpdatedAt.Value))
        {
            ModelState.AddModelError(string.Empty, "The simulation clock is earlier than the rental record timestamps.");

            return Page();
        }

        // CHECK WHETHER ANY INFORMATION CHANGED

        bool hasChanges = RentalRecord.RentalCompany != Input.RentalCompany

            || RentalRecord.RentalAgreementNumber != Input.RentalAgreementNumber

            || RentalRecord.RentalRate != Input.RentalRate

            || RentalRecord.RateType != Input.RateType

            || RentalRecord.Notes != Input.Notes;

        if (!hasChanges)
        {
            TempData["SuccessMessage"] ="No rental changes were necessary.";

            return RedirectToPage("./Index");
        }

        try
        {
            int updatedRows = await _context.RentalEquipment
                .Where(r => r.RentalEquipmentID == id && r.EndDate == null && r.UpdatedAt == RentalRecord.UpdatedAt)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty( r => r.RentalCompany, Input.RentalCompany)

                    .SetProperty(r => r.RentalAgreementNumber, Input.RentalAgreementNumber)

                    .SetProperty(r => r.RentalRate, Input.RentalRate)

                    .SetProperty(r => r.RateType, Input.RateType)

                    .SetProperty(r => r.Notes, Input.Notes)

                    .SetProperty(r => r.UpdatedAt, (DateTime?)now)
                );

            if (updatedRows != 1)
            {
                ModelState.AddModelError(string.Empty, "The rental was changed or returned by another user. Reload the page before continuing.");

                return Page();
            }
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is System.Data.Common.DbException)
        {
            ModelState.AddModelError(string.Empty, "The rental changes could not be saved. Please try again.");

            return Page();
        }

        TempData["SuccessMessage"] = $"Heavy rental {EquipmentRecord.EquipmentNumber} was updated successfully.";

        return RedirectToPage("./Index");
    }

    // LOAD RENTAL DISPLAY INFORMATION

    private async Task<bool> LoadRentalAsync(int id)
    {
        if (id <= 0)
        {
            return false;
        }

        var rental = await _context.RentalEquipment.AsNoTracking().FirstOrDefaultAsync(r => r.RentalEquipmentID == id);

        if (rental == null)
        {
            return false;
        }

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == rental.EquipmentID);

        if (equipment == null)
        {
            return false;
        }

        RentalRecord = rental;

        EquipmentRecord = equipment;

        RentalStatus = _rentalStatusService.GetRentalStatus( RentalRecord.EndDate);

        // CALCULATE ENGINE HOURS USED

        double? endingHours = RentalRecord.EndDate.HasValue ? RentalRecord.ReturningEngineHours : EquipmentRecord.TotalEngineHours;

        if (double.IsFinite(RentalRecord.StartingEngineHours)

            && RentalRecord.StartingEngineHours >= 0

            && endingHours.HasValue

            && double.IsFinite(endingHours.Value)

            && endingHours.Value >= RentalRecord.StartingEngineHours)
        {
            RentalHoursUsed = endingHours.Value - RentalRecord.StartingEngineHours;
        }
        else
        {
            RentalHoursUsed = null;
        }

        // LOAD CURRENT PROJECT ASSIGNMENT

        var assignments = await (
            from assignment in _context.ProjectEquipment.AsNoTracking()

            join project in _context.Project.AsNoTracking()

                on assignment.ProjectID
                equals project.ProjectID

            where assignment.EquipmentID == EquipmentRecord.EquipmentID && assignment.RemovedDate == null

            select new
            {
                project.ProjectName,
                assignment.CrewType
            }

        ).ToListAsync();

        if (assignments.Count > 1)
        {
            HasAssignmentConflict = true;

            CurrentProjectName = "Assignment Conflict";
        }
        else if (assignments.Count == 1)
        {
            CurrentProjectName = assignments[0].ProjectName;

            CurrentCrewType = assignments[0].CrewType;
        }

        return true;
    }

    // NORMALIZE OPTIONAL STRINGS

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    // FORMAT UTC TIMESTAMP AS CENTRAL TIME

    public string FormatDateTime(DateTime? utcDate)
    {
        if (!utcDate.HasValue)
        {
            return "—";
        }

        DateTime utc = DateTime.SpecifyKind(utcDate.Value, DateTimeKind.Utc);

        DateTime centralTime = TimeZoneInfo.ConvertTimeFromUtc(utc,  _centralTimeZone);

        string timeZoneLabel = _centralTimeZone.IsDaylightSavingTime(utc) ? "CDT" : "CST";

        return centralTime.ToString("MM/dd/yyyy hh:mm:ss tt") + " " + timeZoneLabel;
    }

    // FORMAT ENGINE HOURS

    public string FormatEngineHours(double? hours)
    {
        return hours.HasValue ? hours.Value.ToString("N2") : "—";
    }

    // EDITABLE INPUT MODEL

    public class HeavyRentalEditInput
    {
        [Required]
        [MaxLength(150)]
        [Display(Name = "Rental Company")]
        public string RentalCompany {get; set;} = string.Empty;

        [MaxLength(100)]
        [Display(Name = "Rental Agreement Number")]
        public string? RentalAgreementNumber {get; set;}

        [Range(typeof(decimal), "0", "9999999999999999.99")]
        [Display(Name = "Rental Rate")]
        public decimal? RentalRate {get; set;}

        [MaxLength(20)]
        [Display(Name = "Rate Type")]
        public string? RateType {get; set;}

        [MaxLength(2000)]
        [Display(Name = "Rental Notes")]
        public string? Notes {get; set;}
    }
}
