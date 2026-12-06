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
public class CreateSmallModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private readonly RentalStatusService _rentalStatusService;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

    public CreateSmallModel(ApplicationDbContext context, SimulationClock clock, RentalStatusService rentalStatusService)
    {
        _context = context;
        _clock = clock;
        _rentalStatusService = rentalStatusService;
    }

    [BindProperty]
    public SmallRentalInput Input {get; set;} = new();

    public List<string> RateTypes {get;} = new()
    {
        "Daily",
        "Weekly",
        "Monthly"
    };

    // LOAD CREATE PAGE

    public void OnGet()
    {
        DateTime localNow = _clock.LocalNow;

        Input.StartDate = new DateTime(
            localNow.Year,
            localNow.Month,
            localNow.Day,
            localNow.Hour,
            localNow.Minute,
            localNow.Second);
    }

    // CREATE SMALL RENTAL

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

        Input.RentalNumber = Input.RentalNumber.Trim().ToUpperInvariant();

        Input.EquipmentType = Input.EquipmentType.Trim();

        Input.EquipmentModel = NormalizeOptional(Input.EquipmentModel);

        Input.SerialNumber = NormalizeOptional(Input.SerialNumber);

        Input.RentalCompany = Input.RentalCompany.Trim();

        Input.RentalAgreementNumber = NormalizeOptional(Input.RentalAgreementNumber);

        Input.RateType = NormalizeOptional(Input.RateType);

        Input.Notes = Input.Notes.Trim();

        // VALIDATE REQUIRED NOTES

        if (string.IsNullOrWhiteSpace(Input.Notes))
        {
            ModelState.AddModelError("Input.Notes", "Rental notes are required.");
        }

        // VALIDATE RENTAL RATE

        if (Input.RentalRate.HasValue)
        {
            if (Input.RentalRate.Value < 0)
            {
                ModelState.AddModelError("Input.RentalRate", "Rental rate cannot be negative.");
            }

            if (decimal.Round(Input.RentalRate.Value, 2)!= Input.RentalRate.Value)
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

        // VALIDATE LOCAL START DATE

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

        // CONVERT CENTRAL TIME TO UTC

        DateTime startDateUtc = TimeZoneInfo.ConvertTimeToUtc(localStartDate, _centralTimeZone);

        // VALIDATE RENTAL DATES

        if (!_rentalStatusService.AreRentalDatesValid(startDateUtc, null))
        {
            ModelState.AddModelError("Input.StartDate","Rental start date cannot be in the future.");

            return Page();
        }

        // CHECK FOR DUPLICATE ACTIVE RENTAL NUMBER

        bool rentalNumberExists = await _context.SmallRental.AnyAsync(r => r.RentalNumber.ToUpper() == Input.RentalNumber && r.EndDate == null);

        if (rentalNumberExists)
        {
            ModelState.AddModelError("Input.RentalNumber", "An active small rental already uses this rental number.");

            return Page();
        }

        // CREATE SMALL RENTAL RECORD

        DateTime now = _clock.UtcNowSeconds;

        var rental = new SmallRental
        {
            RentalNumber = Input.RentalNumber,

            EquipmentType = Input.EquipmentType,

            EquipmentModel = Input.EquipmentModel,

            SerialNumber = Input.SerialNumber,

            RentalCompany = Input.RentalCompany,

            RentalAgreementNumber = Input.RentalAgreementNumber,

            StartDate = startDateUtc,

            EndDate = null,

            RentalRate = Input.RentalRate,

            RateType = Input.RateType,

            Notes = Input.Notes,

            ReturnCondition = null,

            ReturnNotes = null,

            CreatedAt = now,

            UpdatedAt = null,

            CreatedByUserID = userID,

            ReturnedByUserID = null
        };

        // SAVE RENTAL

        try
        {
            _context.SmallRental.Add(rental);

            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "The small rental could not be saved. Verify that the rental number is not already in use.");

            return Page();
        }

        // SUCCESS MESSAGE

        TempData["SuccessMessage"] = $"Small rental {Input.RentalNumber} was created successfully.";

        return RedirectToPage("./Index");
    }

    // NORMALIZE OPTIONAL TEXT

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    // SMALL RENTAL INPUT MODEL

    public class SmallRentalInput
    {
        [Required]
        [MaxLength(50)]
        [Display(Name = "Rental Number")]
        public string RentalNumber {get; set;}  = string.Empty;

        [Required]
        [MaxLength(100)]
        [Display(Name = "Equipment Type")]
        public string EquipmentType {get; set;}  = string.Empty;

        [MaxLength(100)]
        [Display(Name = "Equipment Model")]
        public string? EquipmentModel {get; set;} 

        [MaxLength(100)]
        [Display(Name = "Serial Number")]
        public string? SerialNumber {get; set;} 

        [Required]
        [MaxLength(150)]
        [Display(Name = "Rental Company")]
        public string RentalCompany {get; set;}  = string.Empty;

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

        [Required(ErrorMessage = "Rental notes are required.")]
        [MaxLength(2000)]
        [Display(Name = "Rental Notes")]
        public string Notes {get; set;}  = string.Empty;
    }
}
