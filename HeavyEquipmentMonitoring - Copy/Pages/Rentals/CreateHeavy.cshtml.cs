using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Rentals;

[Authorize(Roles = "Admin,Supervisor,Office Staff")]
public class CreateHeavyModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private readonly RentalStatusService _rentalStatusService;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    public CreateHeavyModel(ApplicationDbContext context, SimulationClock clock, RentalStatusService rentalStatusService)
    {
        _context = context;
        _clock = clock;
        _rentalStatusService = rentalStatusService;
    }

    [BindProperty]
    public HeavyRentalInput Input { get; set; } = new();

    // RENTAL RATE OPTIONS

    public List<string> RateTypes { get; } = new()
    {
        "Daily",
        "Weekly",
        "Monthly"
    };

    // INITIAL PAGE LOAD

    public void OnGet()
    {
        DateTime localNow = _clock.LocalNow;

        Input.StartDate = new DateTime(
            localNow.Year,
            localNow.Month,
            localNow.Day,
            localNow.Hour,
            localNow.Minute,
            0);
    }

    // CREATE HEAVY RENTAL

    public async Task<IActionResult> OnPostAsync()
    {
        string? userID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // NORMALIZE INPUT

        Input.EquipmentNumber = Input.EquipmentNumber.Trim().ToUpperInvariant();

        Input.EquipmentType = Input.EquipmentType.Trim();

        Input.EquipmentModel = Input.EquipmentModel.Trim();

        Input.RentalCompany = Input.RentalCompany.Trim();

        Input.RentalAgreementNumber = NormalizeOptional(Input.RentalAgreementNumber);

        Input.Notes = NormalizeOptional(Input.Notes);

        Input.RateType = NormalizeOptional(Input.RateType);

        // VALIDATE ENGINE HOURS

        if (!double.IsFinite(Input.StartingEngineHours) || Input.StartingEngineHours < 0)
        {
            ModelState.AddModelError("Input.StartingEngineHours", "Starting engine hours must be a valid non-negative number.");
        }
        else if (Math.Abs(Input.StartingEngineHours - Math.Round(Input.StartingEngineHours, 2)) > 0.00000001)
        {
            ModelState.AddModelError("Input.StartingEngineHours", "Engine hours cannot exceed two decimal places.");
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

            if (string.IsNullOrWhiteSpace(Input.RateType) ||!RateTypes.Contains(Input.RateType))
            {
                ModelState.AddModelError("Input.RateType", "Select a valid rental rate type.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(Input.RateType))
        {
            ModelState.AddModelError("Input.RentalRate", "Enter a rental rate when a rate type is selected.");
        }

        // VALIDATE START DATE

        DateTime localStartDate = DateTime.SpecifyKind(Input.StartDate, DateTimeKind.Unspecified);

        if (localStartDate == default)
        {
            ModelState.AddModelError("Input.StartDate", "Enter a valid rental start date.");
        }
        else if (_centralTimeZone.IsInvalidTime(localStartDate))
        {
            ModelState.AddModelError("Input.StartDate", "The selected time is invalid due to daylight saving time.");
        }
        else if (_centralTimeZone.IsAmbiguousTime(localStartDate))
        {
            ModelState.AddModelError("Input.StartDate", "The selected time is ambiguous due to daylight saving time. Select another time.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // CONVERT MANUAL CENTRAL TIME TO UTC

        DateTime startDateUtc = TimeZoneInfo.ConvertTimeToUtc(localStartDate, _centralTimeZone);

        if (!_rentalStatusService.AreRentalDatesValid(startDateUtc, null))
        {
            ModelState.AddModelError("Input.StartDate", "Rental start date cannot be in the future.");
            return Page();
        }

        // BEGIN DATABASE TRANSACTION

        await using var transaction = await _context.Database.BeginTransactionAsync();

        try
        {
            // PREVENT DUPLICATE EQUIPMENT NUMBERS

            bool equipmentNumberExists = await _context.Equipment.AnyAsync(e => e.EquipmentNumber.ToUpper() == Input.EquipmentNumber);

            if (equipmentNumberExists)
            {
                ModelState.AddModelError("Input.EquipmentNumber", "This equipment number already exists.");

                return Page();
            }

            DateTime now = _clock.UtcNowSeconds;

            // CREATE EQUIPMENT RECORD

            var equipment = new HeavyEquipmentMonitoring.Models.Equipment
            {
                EquipmentNumber = Input.EquipmentNumber,

                EquipmentType = Input.EquipmentType,

                EquipmentModel = Input.EquipmentModel,

                TotalEngineHours = Input.StartingEngineHours,

                EngineStatus = "Off",

                EngineStartedAt = null,

                EngineStatusChangedAt = now,

                LastTelemetryAt = null,

                OwnershipType = "Rental",

                IsReturnedRental = false,

                IsSold = false,

                IsOutOfService = false,

                IsManualOverride = false,

                ManualOverrideAt = null,

                NextEngineTransitionAt = null
            };

            _context.Equipment.Add(equipment);

            await _context.SaveChangesAsync();

            // CREATE RENTAL AGREEMENT RECORD

            var rental = new RentalEquipment
            {
                EquipmentID = equipment.EquipmentID,

                RentalCompany = Input.RentalCompany,

                RentalAgreementNumber = Input.RentalAgreementNumber,

                StartDate = startDateUtc,

                EndDate = null,

                RentalRate = Input.RentalRate,

                RateType = Input.RateType,

                StartingEngineHours = Input.StartingEngineHours,

                ReturningEngineHours = null,

                Notes = Input.Notes,

                ReturnCondition = null,

                ReturnNotes = null,

                CreatedAt = now,

                UpdatedAt = null,

                CreatedByUserID = userID,

                ReturnedByUserID = null
            };

            _context.RentalEquipment.Add(rental);

            await _context.SaveChangesAsync();

            // COMMIT BOTH RECORDS

            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();

            ModelState.AddModelError(string.Empty, "The rental could not be saved. No rental records were created.");

            return Page();
        }

        TempData["SuccessMessage"] = $"Heavy rental {Input.EquipmentNumber} was created successfully.";

        return RedirectToPage("./Index");
    }

    // OPTIONAL STRING NORMALIZATION

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    // HEAVY RENTAL INPUT MODEL

    public class HeavyRentalInput
    {
        [Required]
        [MaxLength(50)]
        [Display(Name = "Equipment Number")]
        public string EquipmentNumber {get; set;} = string.Empty;

        [Required]
        [MaxLength(100)]
        [Display(Name = "Equipment Type")]
        public string EquipmentType {get; set;} = string.Empty;

        [Required]
        [MaxLength(100)]
        [Display(Name = "Equipment Model")]
        public string EquipmentModel {get; set;} = string.Empty;

        [Required]
        [Range(0, double.MaxValue)]
        [Display(Name = "Starting Engine Hours")]
        public double StartingEngineHours {get; set;}

        [Required]
        [MaxLength(150)]
        [Display(Name = "Rental Company")]
        public string RentalCompany {get; set;} = string.Empty;

        [MaxLength(100)]
        [Display(Name = "Rental Agreement Number")]
        public string? RentalAgreementNumber {get; set;}

        [Required]
        [Display(Name = "Start Date and Time")]
        public DateTime StartDate {get; set;}

        [Range(typeof(decimal), "0", "9999999999999999.99")]
        [Display(Name = "Rental Rate")]
        public decimal? RentalRate {get; set;}

        [MaxLength(20)]
        [Display(Name = "Rate Type")]
        public string? RateType {get; set;}

        [MaxLength(2000)]
        public string? Notes {get; set;}
    }
}
