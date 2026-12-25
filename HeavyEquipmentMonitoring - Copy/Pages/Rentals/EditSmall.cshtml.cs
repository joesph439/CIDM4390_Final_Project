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

[Authorize]
public class EditSmallModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private readonly RentalStatusService _rentalStatusService;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

    public EditSmallModel(ApplicationDbContext context, SimulationClock clock, RentalStatusService rentalStatusService)
    {
        _context = context;
        _clock = clock;
        _rentalStatusService = rentalStatusService;
    }
    private bool HasManagementPermission()
    {
        return User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff");
    }

    // EXISTING RENTAL RECORD

    public SmallRental RentalRecord {get; private set;} = null!;
    public SmallRentalEditInput Input {get; set;} = new();

    public List<string> RateTypes {get;} = new()
    {
        "Daily",
        "Weekly",
        "Monthly"
    };
    public string RentalStatus {get; private set;} = string.Empty;
    public string CurrentProjectName {get; private set;} = "Unassigned";
    public string CurrentCrewType {get; private set;}  = "—";
    public bool HasAssignmentConflict {get; private set;}
    public bool CanManageRental {get; private set;}

    // RETURN REQUIREMENTS

    public bool IsRentalActive { get; private set;}
    public int ActiveAssignmentCount {get; private set;}
    public bool CanReturnRental {get; private set;}
    public string ReturnBlockedReason {get; private set;} = string.Empty;

    // RETURN CONDITION OPTIONS
    public List<string> ReturnConditions {get;} = new()
    {
        "Good Condition",
        "Fair Condition",
        "Damaged",
        "Mechanical Issues"
    };

    // RETURN FORM INPUT
    public SmallRentalReturnInput ReturnInput {get; set;} = new();

    // LOAD EDIT PAGE

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!HasManagementPermission())
        {
            return Forbid();
        }

        if (!await LoadRentalAsync(id))
        {
            return NotFound();
        }

        // RETURNED RENTALS ARE READ-ONLY

        if (!_rentalStatusService.IsActive( RentalRecord.EndDate))
        {
            return RedirectToPage("./SmallDetails", new { id });
        }

        // POPULATE EXISTING RENTAL INFORMATION

        PopulateEditInput();

        return Page();
    }

    // PROCESS SMALL RENTAL RETURN

    public async Task<IActionResult> OnPostReturnAsync(int id)
    {
        // VERIFY EMPLOYEE PERMISSIONS

        if (!HasManagementPermission())
        {
            return Forbid();
        }

        string? userID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            return Challenge();
        }

        // LOAD RENTAL INFORMATION

        if (!await LoadRentalAsync(id))
        {
            return NotFound();
        }

        PopulateEditInput();

        // PREVENT DUPLICATE RETURNS

        if (RentalRecord.EndDate.HasValue)
        {
            return RedirectToPage("./SmallDetails", new { id });
        }

        // BIND RETURN FORM ONLY

        if (!await TryUpdateModelAsync( ReturnInput, nameof(ReturnInput)) || !ModelState.IsValid)
        {
            return Page();
        }

        // NORMALIZE RETURN INFORMATION

        ReturnInput.ReturnCondition = ReturnInput.ReturnCondition.Trim();

        ReturnInput.ReturnNotes = NormalizeOptional(ReturnInput.ReturnNotes);

        // VALIDATE RETURN CONDITION

        if (!ReturnConditions.Contains( ReturnInput.ReturnCondition))
        {
            ModelState.AddModelError( "ReturnInput.ReturnCondition", "Select a valid return condition.");
        }

        // VALIDATE EMPLOYEE CONFIRMATION

        if (!ReturnInput.ConfirmReturn)
        {
            ModelState.AddModelError("ReturnInput.ConfirmReturn", "You must confirm the rental return.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // VALIDATE RETURN REQUIREMENTS

        if (!CanReturnRental)
        {
            ModelState.AddModelError(string.Empty, ReturnBlockedReason);

            return Page();
        }

        try
        {
            // BEGIN RETURN TRANSACTION

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // RELOAD CURRENT DATABASE INFORMATION

            if (!await LoadRentalAsync(id))
            {
                return NotFound();
            }

            PopulateEditInput();

            // REVALIDATE RETURN REQUIREMENTS

            if (!CanReturnRental)
            {
                ModelState.AddModelError(string.Empty, ReturnBlockedReason);

                return Page();
            }

        // CAPTURE SIMULATED RETURN TIMESTAMP

        DateTime now = _clock.UtcNowSeconds;

        // VALIDATE RENTAL TIMESTAMPS

        if (RentalRecord.StartDate == default
            || now < RentalRecord.StartDate
            || now < RentalRecord.CreatedAt
            || (RentalRecord.UpdatedAt.HasValue && now < RentalRecord.UpdatedAt.Value))
        {
            ModelState.AddModelError(string.Empty, "The rental timestamps are invalid " + "or later than the simulation clock.");

            return Page();
        }

        // VERIFY PROJECT ASSIGNMENT HISTORY

        bool invalidAssignmentHistory = await _context.SmallRentalAssignment.AnyAsync(a => a.SmallRentalID == id
                    && (a.AssignedDate < RentalRecord.StartDate
                        || a.AssignedDate < RentalRecord.CreatedAt
                        || a.AssignedDate > now
                        || (a.RemovedDate.HasValue  && (a.RemovedDate.Value > now
                        || a.RemovedDate.Value < a.AssignedDate
                            )
                        )
                    ));

        if (invalidAssignmentHistory)
        {
            ModelState.AddModelError( string.Empty, "The rental contains invalid project " + "assignment timestamps.");

            return Page();
        }

        // CLOSE SMALL RENTAL AGREEMENT

        int updatedRentalRows = await _context.SmallRental
                .Where(r =>
                    r.SmallRentalID == id
                    && r.EndDate == null
                    && r.UpdatedAt == RentalRecord.UpdatedAt
                    && !_context.SmallRentalAssignment.Any(a => a.SmallRentalID == r.SmallRentalID && a.RemovedDate == null))

                .ExecuteUpdateAsync(setters => setters

                    .SetProperty( r => r.EndDate, (DateTime?)now)

                    .SetProperty( r => r.ReturnCondition, ReturnInput.ReturnCondition)

                    .SetProperty( r => r.ReturnNotes, ReturnInput.ReturnNotes)

                    .SetProperty( r => r.ReturnedByUserID, userID)

                    .SetProperty( r => r.UpdatedAt, (DateTime?)now)
                );

            if (updatedRentalRows != 1)
            {
                await transaction.RollbackAsync();

                ModelState.AddModelError(string.Empty, "The rental was changed, assigned, " + "or returned by another employee. " + "Reload the page before continuing.");

                return Page();
            }

            // COMMIT RENTAL RETURN

            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is System.Data.Common.DbException)
        {
            _context.ChangeTracker.Clear();

            if (!await LoadRentalAsync(id))
            {
                return NotFound();
            }

            if (RentalRecord.EndDate.HasValue)
            {
                return RedirectToPage("./SmallDetails", new { id });
            }

            PopulateEditInput();

            ModelState.AddModelError(string.Empty, "The rental return could not be completed. " + "Please refresh the page and try again.");

            return Page();
        }

        // SUCCESS NOTIFICATION

        TempData["SuccessMessage"] = $"Small rental {RentalRecord.RentalNumber} " + "was successfully returned to the rental company.";

        return RedirectToPage("./Index");
    }


    // SAVE RENTAL CHANGES
    public async Task<IActionResult> OnPostAsync(int id)
    {
        string? userID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userID))
        {
            return Challenge();
        }

        if (!await LoadRentalAsync(id))
        {
            return NotFound();
        }

        // PREVENT EDITING RETURNED RENTALS

        if (!_rentalStatusService.IsActive( RentalRecord.EndDate))
        {
            return RedirectToPage("./SmallDetails", new { id });
        }

        if (!await TryUpdateModelAsync(Input, nameof(Input)) || !ModelState.IsValid)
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

        // VALIDATE REQUIRED FIELDS

        if (string.IsNullOrWhiteSpace(Input.RentalNumber))
        {
            ModelState.AddModelError("Input.RentalNumber", "Rental number is required.");
        }

        if (string.IsNullOrWhiteSpace(Input.EquipmentType))
        {
            ModelState.AddModelError("Input.EquipmentType", "Equipment type is required.");
        }

        if (string.IsNullOrWhiteSpace( Input.RentalCompany))
        {
            ModelState.AddModelError("Input.RentalCompany", "Rental company is required.");
        }

        if (string.IsNullOrWhiteSpace(Input.Notes))
        {
            ModelState.AddModelError("Input.Notes", "Rental notes are required for small equipment.");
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

            if (string.IsNullOrWhiteSpace(Input.RateType)|| !RateTypes.Contains(Input.RateType))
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

        // CHECK FOR DUPLICATE ACTIVE RENTAL NUMBERS

        bool duplicateRentalNumber = await _context.SmallRental.AsNoTracking().AnyAsync(r => r.SmallRentalID != id && r.EndDate == null && r.RentalNumber.ToUpper() == Input.RentalNumber);

        if (duplicateRentalNumber)
        {
            ModelState.AddModelError("Input.RentalNumber", "This rental number is already being used by another active small rental.");

            return Page();
        }

        // SIMULATED OPERATIONAL TIMESTAMP

        DateTime now = _clock.UtcNowSeconds;

        if (now < RentalRecord.CreatedAt || now < RentalRecord.StartDate || (RentalRecord.UpdatedAt.HasValue && now < RentalRecord.UpdatedAt.Value))
        {
            ModelState.AddModelError(string.Empty, "The simulation clock is earlier than the rental record timestamps.");

            return Page();
        }

        // CHECK WHETHER INFORMATION CHANGED

        bool hasChanges =

            RentalRecord.RentalNumber != Input.RentalNumber

            || RentalRecord.EquipmentType != Input.EquipmentType

            || RentalRecord.EquipmentModel != Input.EquipmentModel

            || RentalRecord.SerialNumber != Input.SerialNumber

            || RentalRecord.RentalCompany != Input.RentalCompany

            || RentalRecord.RentalAgreementNumber != Input.RentalAgreementNumber

            || RentalRecord.RentalRate != Input.RentalRate

            || RentalRecord.RateType != Input.RateType

            || RentalRecord.Notes != Input.Notes;

        if (!hasChanges)
        {
            TempData["SuccessMessage"] = "No rental changes were necessary.";

            return RedirectToPage("./Index");
        }

        // UPDATE ONLY APPROVED FIELDS

        try
        {
            int updatedRows = await _context.SmallRental

                .Where(r => r.SmallRentalID == id && r.EndDate == null && r.UpdatedAt == RentalRecord.UpdatedAt)

                .ExecuteUpdateAsync(setters => setters

                    .SetProperty(r => r.RentalNumber, Input.RentalNumber)

                    .SetProperty(r => r.EquipmentType, Input.EquipmentType)

                    .SetProperty(r => r.EquipmentModel, Input.EquipmentModel)

                    .SetProperty(r => r.SerialNumber, Input.SerialNumber)

                    .SetProperty(r => r.RentalCompany, Input.RentalCompany)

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
            ModelState.AddModelError(string.Empty, "The rental changes could not be saved. Verify that the rental number is unique and try again.");

            return Page();
        }

        TempData["SuccessMessage"] = $"Small rental {Input.RentalNumber} was updated successfully.";

        return RedirectToPage("./Index");
    }

    // LOAD EXISTING RENTAL INFORMATION

    private async Task<bool> LoadRentalAsync(int id)
    {
        if (id <= 0)
        {
            return false;
        }

        var rental = await _context.SmallRental.AsNoTracking().FirstOrDefaultAsync(r => r.SmallRentalID == id);

        if (rental == null)
        {
            return false;
        }

        RentalRecord = rental;

        RentalStatus = _rentalStatusService.GetRentalStatus(RentalRecord.EndDate);

        // LOAD CURRENT PROJECT ASSIGNMENT

        CurrentProjectName = "Unassigned";

        CurrentCrewType = "—";

        HasAssignmentConflict = false;

        var assignments = await (

            from assignment in _context.SmallRentalAssignment.AsNoTracking()

            join project in _context.Project.AsNoTracking()

                on assignment.ProjectID
                equals project.ProjectID

            where assignment.SmallRentalID == id && assignment.RemovedDate == null

            select new
            {
                project.ProjectName,
                assignment.CrewType
            }

        ).ToListAsync();

        // CHECK FOR INVALID ASSIGNMENTS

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

        await LoadReturnRequirementsAsync();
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

        DateTime utc = DateTime.SpecifyKind( utcDate.Value, DateTimeKind.Utc);

        DateTime centralTime = TimeZoneInfo.ConvertTimeFromUtc(utc, _centralTimeZone);

        string timeZoneLabel = _centralTimeZone.IsDaylightSavingTime(utc) ? "CDT" : "CST";

        return centralTime.ToString("MM/dd/yyyy hh:mm:ss tt") + " " + timeZoneLabel;
    }

    // EDITABLE INPUT MODEL

    public class SmallRentalEditInput
    {
        [Required]
        [MaxLength(50)]
        [Display(Name = "Rental Number")]
        public string RentalNumber {get; set;} = string.Empty;

        [Required]
        [MaxLength(100)]
        [Display(Name = "Equipment Type")]
        public string EquipmentType {get; set;} = string.Empty;

        [MaxLength(100)]
        [Display(Name = "Equipment Model")]
        public string? EquipmentModel {get; set;}

        [MaxLength(100)]
        [Display(Name = "Serial Number")]
        public string? SerialNumber {get; set;}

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

        [Required]
        [MaxLength(2000)]
        [Display(Name = "Rental Notes")]
        public string Notes {get; set;} = string.Empty;
    }
    // RETURN RENTAL INPUT MODEL

    public class SmallRentalReturnInput
    {
        [Required(ErrorMessage = "Select a return condition.")]
        [MaxLength(100)]
        [Display(Name = "Return Condition")]
        public string ReturnCondition {get; set;} = string.Empty;

        [MaxLength(2000)]
        [Display(Name = "Return Notes")]
        public string? ReturnNotes {get; set;}

        [Display(Name = "Confirm Rental Return")]
        public bool ConfirmReturn {get; set;}
    }

    private void PopulateEditInput()
    {
        Input = new SmallRentalEditInput
        {
        RentalNumber = RentalRecord.RentalNumber,

        EquipmentType = RentalRecord.EquipmentType,

        EquipmentModel = RentalRecord.EquipmentModel,

        SerialNumber = RentalRecord.SerialNumber,

        RentalCompany = RentalRecord.RentalCompany,

        RentalAgreementNumber = RentalRecord.RentalAgreementNumber,

        RentalRate = RentalRecord.RentalRate,

        RateType = RentalRecord.RateType,

        Notes = RentalRecord.Notes ?? string.Empty
        };
    }


    // VALIDATE SMALL RENTAL RETURN REQUIREMENTS

    private async Task LoadReturnRequirementsAsync()
    {
        CanManageRental = HasManagementPermission();

        IsRentalActive = _rentalStatusService.IsActive(RentalRecord.EndDate);

        // CHECK ACTIVE PROJECT ASSIGNMENTS

        ActiveAssignmentCount = await _context.SmallRentalAssignment.CountAsync(a =>a.SmallRentalID == RentalRecord.SmallRentalID && a.RemovedDate == null);

        // RESET RETURN VALIDATION

        CanReturnRental = false;

        ReturnBlockedReason = string.Empty;

        // VALIDATE RENTAL STATUS

        if (!IsRentalActive)
        {
            ReturnBlockedReason = "This rental agreement has already been closed.";
        }

        // VALIDATE ASSIGNMENT CONFLICTS

        else if (ActiveAssignmentCount > 1)
        {
            ReturnBlockedReason = "Multiple active project assignments were " + "detected. Resolve the assignment conflict " + "before returning this rental.";
        }

        // VALIDATE PROJECT ASSIGNMENT

        else if (ActiveAssignmentCount > 0)
        {
            ReturnBlockedReason = "The rental must be removed from its project " + "before being returned to the rental company.";
        }

        // ALL OPERATIONAL REQUIREMENTS SATISFIED

        else
        {
            CanReturnRental = true;
        }
    }
}
