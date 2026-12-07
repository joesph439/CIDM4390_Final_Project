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

[Authorize]
public class EditHeavyModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private readonly RentalStatusService _rentalStatusService;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    private bool HasManagementPermission()
    {
        return User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff");
    }
    public EditHeavyModel( ApplicationDbContext context, SimulationClock clock, RentalStatusService rentalStatusService)
    {
        _context = context;
        _clock = clock;
        _rentalStatusService = rentalStatusService;
    }
    

    // EXISTING RENTAL AND EQUIPMENT RECORDS
    public RentalEquipment RentalRecord {get; private set;} = null!;
    public EquipmentEntity EquipmentRecord {get; private set;} = null!;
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
    // RENTAL MANAGEMENT PERMISSIONS
    public bool CanManageRental { get; private set; }

    // RETURN REQUIREMENTS

    public bool IsRentalActive {get; private set;}
    public bool IsEngineOff {get; private set;}
    public bool HasValidReturningHours {get; private set;}
    public int ActiveSessionCount {get; private set;}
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
    public HeavyRentalReturnInput ReturnInput {get; set;} = new();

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

        PopulateEditInput();

        return Page();
    }


// PROCESS HEAVY RENTAL RETURN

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
            return RedirectToPage("./HeavyDetails", new { id });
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

        if (!ReturnConditions.Contains(ReturnInput.ReturnCondition))
        {
            ModelState.AddModelError("ReturnInput.ReturnCondition", "Select a valid return condition.");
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

            if (now < RentalRecord.StartDate
                || now < RentalRecord.CreatedAt
                || (RentalRecord.UpdatedAt.HasValue && now < RentalRecord.UpdatedAt.Value)
                || (EquipmentRecord.EngineStatusChangedAt.HasValue && now < EquipmentRecord.EngineStatusChangedAt.Value)
                || (EquipmentRecord.LastTelemetryAt.HasValue && now < EquipmentRecord.LastTelemetryAt.Value))
            {
                ModelState.AddModelError(string.Empty, "The simulation clock is earlier than " +"the rental or equipment timestamps.");

                return Page();
            }

            int equipmentID = EquipmentRecord.EquipmentID;

            // VERIFY PROJECT ASSIGNMENT HISTORY

            bool invalidAssignmentHistory = await _context.ProjectEquipment.AnyAsync(a =>

                a.EquipmentID == equipmentID
                && (a.AssignedDate > now
                || (a.RemovedDate.HasValue
                && (a.RemovedDate.Value > now|| a.RemovedDate.Value < a.AssignedDate)
                    )
                ));

            if (invalidAssignmentHistory)
            {
                ModelState.AddModelError(string.Empty, "The equipment contains invalid " + "project assignment timestamps.");

                return Page();
            }

            // VERIFY OPERATOR SESSION HISTORY

            bool invalidSessionHistory = await _context.EquipmentSession.AnyAsync(s => s.EquipmentID == equipmentID
                && (s.StartTime > now
                    || (s.EndTime.HasValue
                        && (s.EndTime.Value > now || s.EndTime.Value < s.StartTime)
                    )
                ));

            if (invalidSessionHistory)
            {
                ModelState.AddModelError(string.Empty, "The equipment contains invalid " + "operator session timestamps.");

                return Page();
            }

            // CAPTURE FINAL ENGINE HOURS

            double returningHours = EquipmentRecord.TotalEngineHours;

            // CLOSE RENTAL AGREEMENT

            int updatedRentalRows = await _context.RentalEquipment.Where(r => r.RentalEquipmentID == id && r.EquipmentID == equipmentID && r.EndDate == null && r.UpdatedAt == RentalRecord.UpdatedAt)

                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(r => r.EndDate, (DateTime?)now)
                    .SetProperty(r => r.ReturningEngineHours, (double?)returningHours)
                    .SetProperty(r => r.ReturnCondition, ReturnInput.ReturnCondition)
                    .SetProperty(r => r.ReturnNotes, ReturnInput.ReturnNotes)
                    .SetProperty(r => r.ReturnedByUserID, userID)
                    .SetProperty(r => r.UpdatedAt, (DateTime?)now)
                );

            if (updatedRentalRows != 1)
            {
                ModelState.AddModelError(string.Empty, "The rental was changed or returned " + "by another employee. Reload the page.");

                return Page();
            }

            // MARK EQUIPMENT AS RETURNED RENTAL

            int updatedEquipmentRows = await _context.Equipment
                .Where(e =>
                    e.EquipmentID == equipmentID

                    && e.OwnershipType == "Rental"

                    && !e.IsReturnedRental

                    && !e.IsSold

                    && !e.IsOutOfService

                    && e.EngineStatus == "Off"

                    && e.EngineStartedAt == null

                    && e.TotalEngineHours == returningHours)

                .ExecuteUpdateAsync(setters => setters

                    .SetProperty(e => e.IsReturnedRental, true)

                    .SetProperty(e => e.IsManualOverride, false)

                    .SetProperty(e => e.ManualOverrideAt, (DateTime?)null)

                    .SetProperty(e => e.NextEngineTransitionAt, (DateTime?)null)
                );

            if (updatedEquipmentRows != 1)
            {
                // ROLLBACK BOTH DATABASE OPERATIONS

                await transaction.RollbackAsync();

                ModelState.AddModelError(string.Empty, "The equipment status changed before " + "the rental return could be completed.");

                return Page();
            }

            // COMMIT BOTH DATABASE CHANGES

            await transaction.CommitAsync();
        }

        catch (Exception ex) when ( ex is DbUpdateException || ex is System.Data.Common.DbException)
        {
            _context.ChangeTracker.Clear();

            if (!await LoadRentalAsync(id))
            {
                return NotFound();
            }

            PopulateEditInput();

            ModelState.AddModelError(string.Empty, "The rental return could not be completed. " + "Please refresh the page and try again.");

            return Page();
        }

        // SUCCESS NOTIFICATION

        TempData["SuccessMessage"] = $"Heavy rental {EquipmentRecord.EquipmentNumber} " + "was successfully returned to the rental company.";

        return RedirectToPage("./Index");
    }

    // SAVE RENTAL CHANGES

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (!HasManagementPermission())
        {
            return Forbid();
        }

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

        if (!await TryUpdateModelAsync(Input, nameof(Input)) || !ModelState.IsValid)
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

        CurrentProjectName = "Unassigned";

        CurrentCrewType = "—";

        HasAssignmentConflict = false;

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

        await LoadReturnRequirementsAsync();

        return true;
    }

        // VALIDATE HEAVY RENTAL RETURN REQUIREMENTS
        private async Task LoadReturnRequirementsAsync()
        {
            CanManageRental = HasManagementPermission();

            IsRentalActive = RentalRecord.EndDate == null && EquipmentRecord.OwnershipType == "Rental" && !EquipmentRecord.IsReturnedRental;

            IsEngineOff = EquipmentRecord.EngineStatus == "Off" && EquipmentRecord.EngineStartedAt == null;

            // CHECK ACTIVE OPERATOR SESSIONS

            ActiveSessionCount = await _context.EquipmentSession.CountAsync(s => s.EquipmentID == EquipmentRecord.EquipmentID && s.EndTime == null);

            // CHECK ACTIVE PROJECT ASSIGNMENTS

            ActiveAssignmentCount = await _context.ProjectEquipment.CountAsync(a => a.EquipmentID == EquipmentRecord.EquipmentID  && a.RemovedDate == null);

            // VALIDATE FINAL ENGINE HOURS

            HasValidReturningHours = double.IsFinite(RentalRecord.StartingEngineHours) && double.IsFinite(EquipmentRecord.TotalEngineHours) 
            && RentalRecord.StartingEngineHours >= 0 && EquipmentRecord.TotalEngineHours >= RentalRecord.StartingEngineHours;

            // RESET RETURN VALIDATION

            CanReturnRental = false;

            ReturnBlockedReason = string.Empty;

            // VALIDATE RENTAL STATUS

            if (!IsRentalActive)
            {
                ReturnBlockedReason = "The rental is not active or its equipment " + "ownership information is inconsistent.";
            }

            // VALIDATE EQUIPMENT ARCHIVE STATUS

            else if (EquipmentRecord.IsSold || EquipmentRecord.IsOutOfService)
            {
                ReturnBlockedReason = "Archived equipment must be reviewed " + "before processing a rental return.";
            }

            // VALIDATE ENGINE STATUS

            else if (!IsEngineOff)
            {
                ReturnBlockedReason = "The equipment engine must be off " + "before returning the rental.";
            }

            // VALIDATE OPERATOR SESSIONS

            else if (ActiveSessionCount > 0)
            {
                ReturnBlockedReason = "All active operator sessions must be ended " + "before returning the rental.";
            }

            // VALIDATE PROJECT ASSIGNMENTS

            else if (ActiveAssignmentCount > 0)
            {
                ReturnBlockedReason = "The equipment must be removed from its " + "project before returning the rental.";
            }

            // VALIDATE ENGINE HOURS

            else if (!HasValidReturningHours)
            {
                ReturnBlockedReason = "The returning engine hours are invalid.";
            }

            // ALL OPERATIONAL REQUIREMENTS SATISFIED

            else
            {
                CanReturnRental = true;
            }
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

    // RETURN RENTAL INPUT MODEL
    public class HeavyRentalReturnInput
    {
        [Required(ErrorMessage = "Select a return condition.")]
        [MaxLength(100)]
        [Display(Name = "Return Condition")]
        public string ReturnCondition {get; set;}  = string.Empty;

        [MaxLength(2000)]
        [Display(Name = "Return Notes")]
        public string? ReturnNotes {get; set;}

        [Display(Name = "Confirm Rental Return")]
        public bool ConfirmReturn {get; set;}
    }

    private void PopulateEditInput()
    {
        Input = new HeavyRentalEditInput
        {
            RentalCompany = RentalRecord.RentalCompany,

            RentalAgreementNumber = RentalRecord.RentalAgreementNumber,

            RentalRate = RentalRecord.RentalRate,

            RateType = RentalRecord.RateType,

            Notes = RentalRecord.Notes
        };
    }
}
