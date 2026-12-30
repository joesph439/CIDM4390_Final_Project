using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Inspections;

[Authorize]
public class DailyInspectionModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly InspectionChecklistService _inspectionChecklistService;
    private readonly EngineHourService _engineHourService;
    private readonly SafetyHoldService _safetyHoldService;
    public DailyInspectionModel(ApplicationDbContext context, SimulationClock simulationClock, UserManager<ApplicationUser> userManager, 
    InspectionChecklistService inspectionChecklistService, EngineHourService engineHourService, SafetyHoldService safetyHoldService)
    {
        _context = context;
        _simulationClock = simulationClock;
        _userManager = userManager;
        _inspectionChecklistService = inspectionChecklistService;
        _engineHourService = engineHourService;
        _safetyHoldService = safetyHoldService;
    }

    // INSPECTION INFORMATION
    public int InspectionID {get; set;}
    public DateTime InspectionDate {get; set;}
    public DateTime StartedAt {get; set;}
    public string InspectionStatus {get; set;} = "Draft";
    public string InspectorName {get; set;} = string.Empty;
    public string InspectorUserID {get; set;} = string.Empty;

    // EQUIPMENT INFORMATION
    public int EquipmentID {get; set;}
    public string EquipmentNumber {get; set;} = string.Empty;
    public string EquipmentType {get; set;} = string.Empty;
    public string EquipmentModel {get; set;} = string.Empty;
    public string EngineStatus {get; set;} = string.Empty;
    public double CurrentEngineHours {get; set;}

    // PROJECT INFORMATION
    public int? ProjectID {get; set;}
    public string ProjectName {get; set;} = "Standby";
    public string CrewType {get; set;} = "Unassigned";

    // CHECKLIST INFORMATION
    public int TotalQuestions {get; set;}
    public int AnsweredQuestions {get; set;}
    public double CompletionPercentage {get; set;}
    public IReadOnlyList<string> ResponseOptions {get; set;} = Array.Empty<string>();
    public List<ChecklistQuestion> Checklist {get; set;} = new();
    public class ChecklistQuestion
    {
        public int DailyID {get; set;}
        public int QuestionNumber {get; set;}
        public string Question {get; set;} = string.Empty;
        public string Status {get; set;} = "Pending";
        public string Severity {get; set;} = "None";
        public string? Notes {get; set;}
    }

    // FORM INPUT

    [BindProperty]
    public InspectionInput Input {get; set;} = new();
    public class InspectionInput
    {
        public int InspectionID {get; set;}

        [Required(ErrorMessage = "Enter the current hour meter reading.")]
        public double? HourMeter {get; set;}

        [MaxLength(2000)]
        public string? GeneralNotes {get; set;}

        [MaxLength(10)]
        public string? SignatureInitials {get; set;}
        public bool SignatureConfirmed {get; set;}
        public List<ChecklistInput> Responses {get; set;} = new();
    }


    public class ChecklistInput
    {
        public int DailyID {get; set;}

        [MaxLength(20)]
        public string Status {get; set;} = "Pending";

        [MaxLength(20)]
        public string Severity {get; set;} = "None";

        [MaxLength(1000)]
        public string? Notes {get; set;}
    }

    // GET REQUEST

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }


        // Retrieve inspection

        var inspection = await _context.Inspection.AsNoTracking().FirstOrDefaultAsync(i => i.InspectionID == id);

        if (inspection == null)
        {
            return NotFound();
        }

        // Verify inspection ownership

        if (inspection.UserID != user.Id)
        {
            return Forbid();
        }

        // Only drafts can be edited

        if (inspection.Status != "Draft")
        {
            TempData["ErrorMessage"] = "Only draft inspections can be edited.";
            return RedirectToPage("./Index");
        }

        // Verify operational date

        DateTime currentDate = _simulationClock.LocalNow.Date;

        if (inspection.InspectionDate.Date != currentDate)
        {
            TempData["ErrorMessage"] = "This inspection belongs to a previous operational date.";
            return RedirectToPage("./Index");
        }


        // Retrieve equipment

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == inspection.EquipmentID);

        if (equipment == null)
        {
            return NotFound();
        }

        if (equipment.IsSold || equipment.IsOutOfService)
        {
            TempData["ErrorMessage"] = "Archived equipment cannot be inspected.";
            return RedirectToPage("./Index");
        }

        // LOAD INSPECTION INFORMATION

        InspectionID = inspection.InspectionID;

        InspectionDate = inspection.InspectionDate;

        StartedAt = inspection.StartedAt;

        InspectionStatus = inspection.Status;

        InspectorUserID = user.Id;

        InspectorName = user.UserName ?? user.Email ?? "Unknown Inspector";

        // LOAD EQUIPMENT INFORMATION

        EquipmentID = equipment.EquipmentID;

        EquipmentNumber = equipment.EquipmentNumber.ToString();

        EquipmentType = equipment.EquipmentType;

        EquipmentModel = equipment.EquipmentModel;

        EngineStatus = equipment.EngineStatus;

        CurrentEngineHours = equipment.TotalEngineHours;

        // LOAD HISTORICAL PROJECT ASSIGNMENT

        if (inspection.ProjEquipID.HasValue)
        {
            var projectInformation = await
                (
                    from assignment in _context.ProjectEquipment.AsNoTracking()

                    join project in _context.Project.AsNoTracking()

                        on assignment.ProjectID
                        equals project.ProjectID

                    where assignment.ProjEquipID == inspection.ProjEquipID.Value && assignment.EquipmentID == inspection.EquipmentID

                    select new
                    {
                        project.ProjectID,
                        project.ProjectName,
                        assignment.CrewType
                    }
                )
                .FirstOrDefaultAsync();

            if (projectInformation == null)
            {
                TempData["ErrorMessage"] = "The inspection project assignment could not be verified.";
                return RedirectToPage("./Index");
            }

            ProjectID = projectInformation.ProjectID;

            ProjectName =  projectInformation.ProjectName;

            CrewType = projectInformation.CrewType;
        }

        // LOAD CHECKLIST

        var checklistRecords = await _context.DailyInspection.AsNoTracking().Where(d => d.InspectionID == inspection.InspectionID).OrderBy(d => d.DailyID).ToListAsync();

        // Verify checklist ownership and equipment

        bool hasInvalidRecords = checklistRecords.Any(d => d.EquipmentID != inspection.EquipmentID || d.UserID != inspection.UserID);

        if (hasInvalidRecords)
        {
            TempData["ErrorMessage"] = "Inspection checklist records are inconsistent.";
            return RedirectToPage("./Index");
        }

        // Verify current checklist format

        var expectedChecklist = _inspectionChecklistService.GetChecklistItems();

        bool matchesCurrentChecklist = checklistRecords.Select(d => d.CheckListItem).SequenceEqual(expectedChecklist);

        if (!matchesCurrentChecklist)
        {
            TempData["ErrorMessage"] = "This draft uses an outdated or incomplete checklist. Open it through New Inspection to check whether it can be updated.";
            return RedirectToPage("./Index");
        }

        // PREPARE CHECKLIST DISPLAY

        Checklist = checklistRecords.Select((item, index) =>
                    new ChecklistQuestion
                    {
                        DailyID = item.DailyID,

                        QuestionNumber = index + 1,

                        Question = item.CheckListItem,

                        Status = item.Status,

                        Severity = item.Severity,

                        Notes = item.Notes
                    })
                .ToList();

        ResponseOptions = _inspectionChecklistService.GetResponseOptions();

        TotalQuestions = Checklist.Count;

        AnsweredQuestions = Checklist.Count(item => _inspectionChecklistService.IsValidResponse(item.Status));

        CompletionPercentage = TotalQuestions == 0 ? 0 : (double)AnsweredQuestions / TotalQuestions * 100;

        // PREPARE FORM INPUT

        Input = new InspectionInput
        {
            InspectionID = inspection.InspectionID,

            HourMeter = inspection.EngineHoursAtInspection,

            GeneralNotes = inspection.Notes,

            SignatureInitials = null,

            SignatureConfirmed = false,

            Responses = Checklist.Select(item =>
                        new ChecklistInput
                        {
                            DailyID = item.DailyID,

                            Status = item.Status,

                            Severity = item.Severity,

                            Notes = item.Notes
                        })
                    .ToList()
        };

        return Page();
    }
    

    public async Task<IActionResult> OnPostSaveDraftAsync(int id)
    {
        // AUTHENTICATED USER
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        // VALIDATE INSPECTION ID

        if (id <= 0 || Input.InspectionID != id)
        {
            return BadRequest("Invalid inspection ID.");
        }

        // DRAFT VALIDATION

        ModelState.Remove("Input.SignatureInitials");
        ModelState.Remove("Input.SignatureConfirmed");

        if (Input.HourMeter == null)
        {
            if (!ModelState.TryGetValue("Input.HourMeter", out var meterState) || string.IsNullOrWhiteSpace(meterState.AttemptedValue))
            {
                ModelState.Remove("Input.HourMeter");
            }
        }

        if (!ModelState.IsValid)
        {
            return BadRequest("The draft contains invalid input.");
        }

        // BEGIN DATABASE TRANSACTION

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // LOAD INSPECTION

        var inspection = await _context.Inspection.FirstOrDefaultAsync(i => i.InspectionID == id);

        if (inspection == null)
        {
            return NotFound();
        }

        // VERIFY DRAFT OWNERSHIP

        if (inspection.UserID != user.Id)
        {
            return Forbid();
        }

        // VERIFY INSPECTION STATUS

        if (inspection.Status != "Draft")
        {
            return BadRequest("Only draft inspections can be modified.");
        }

        // VERIFY OPERATIONAL DATE

        if (inspection.InspectionDate.Date != _simulationClock.LocalNow.Date)
        {
            return BadRequest( "This draft belongs to a previous " + "operational day.");
        }

        // LOAD EQUIPMENT

        var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == inspection.EquipmentID);

        if (equipment == null)
        {
            return NotFound();
        }

        if (equipment.IsSold || equipment.IsOutOfService)
        {
            return BadRequest("Archived equipment cannot be inspected.");
        }

        // VALIDATE PROVISIONAL HOUR METER

        if (Input.HourMeter.HasValue)
        {
            double enteredHours = Input.HourMeter.Value;

            if (!double.IsFinite(enteredHours) || enteredHours < 0)
            {
                return BadRequest("Invalid hour meter reading.");
            }

            if (enteredHours < equipment.TotalEngineHours)
            {
                return BadRequest("The hour meter reading cannot be " + "below the equipment's recorded hours.");
            }
        }

        // LOAD CHECKLIST RECORDS

        var checklist = await _context.DailyInspection.Where(d => d.InspectionID == id).OrderBy(d => d.DailyID).ToListAsync();

        // VERIFY CHECKLIST STRUCTURE

        var expectedQuestions = _inspectionChecklistService.GetChecklistItems();

        if (!checklist.Select(d => d.CheckListItem).SequenceEqual(expectedQuestions))
        {
            return BadRequest("The inspection checklist is invalid.");
        }

        if (checklist.Any(d => d.EquipmentID != inspection.EquipmentID || d.UserID != inspection.UserID))
        {
            return BadRequest("The checklist records are inconsistent.");
        }

        // VERIFY SUBMITTED CHECKLIST IDS

        if (Input.Responses == null || Input.Responses.Count != checklist.Count)
        {
            return BadRequest("The submitted checklist is incomplete.");
        }

        var submittedIDs = Input.Responses.Select(r => r.DailyID).ToList();

        if (submittedIDs.Distinct().Count() != submittedIDs.Count)
        {
            return BadRequest("Duplicate checklist records detected.");
        }

        var expectedIDs = checklist.Select(d => d.DailyID).ToHashSet();

        if (!expectedIDs.SetEquals(submittedIDs))
        {
            return BadRequest("Invalid checklist record IDs.");
        }

        // UPDATE CHECKLIST RESPONSES

        var responsesByID = Input.Responses.ToDictionary(r => r.DailyID);

        foreach (var item in checklist)
        {
            var response = responsesByID[item.DailyID];

            string status = string.IsNullOrWhiteSpace(response.Status) ? "Pending" : response.Status.Trim();

            string severity = string.IsNullOrWhiteSpace(response.Severity) ? "None" : response.Severity.Trim();

            string? notes = string.IsNullOrWhiteSpace(response.Notes) ? null : response.Notes.Trim();


            // Validate response

            if (status != "Pending" && !_inspectionChecklistService.IsValidResponse(status))
            {
                return BadRequest("Invalid checklist response.");
            }


            // Validate description length

            if (notes != null && notes.Length > 1000)
            {
                return BadRequest("Condition descriptions cannot " + "exceed 1000 characters.");
            }


            // Normalize severity and notes

            switch (status)
            {
                case "Pending":
                case "Normal":
                case "N/A":
                    severity = "None";
                    notes = null;
                    break;

                case "Monitor":
                    severity = "Minor";
                    break;

                case "Attention":
                    if (severity != "None" && severity != "Minor" && severity != "High" && severity != "Critical")
                    {
                        return BadRequest("Invalid defect severity.");
                    }
                    break;
            }


            // Update database record

            item.Status = status;

            item.Severity = severity;

            item.Notes = notes;
        }

        // UPDATE GENERAL INSPECTION NOTES

        string? generalNotes = string.IsNullOrWhiteSpace(Input.GeneralNotes) ? null : Input.GeneralNotes.Trim();

        if (generalNotes != null && generalNotes.Length > 2000)
        {
            return BadRequest("General notes cannot exceed " + "2000 characters.");
        }

        inspection.Notes = generalNotes;

        // SAVE PROVISIONAL HOUR METER

        inspection.EngineHoursAtInspection = Input.HourMeter;

        inspection.Status = "Draft";

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "Inspection draft saved successfully.";

        // RELOAD SAVED DRAFT
 
        return RedirectToPage("./DailyInspection", new {id = inspection.InspectionID});
    }

    // FINAL INSPECTION INPUT VALIDATION

    private bool ValidateFinalInspectionInput()
    {
        // HOUR METER VALIDATION

        if (!Input.HourMeter.HasValue)
        {
        ModelState.AddModelError("Input.HourMeter", "Enter the current equipment hour meter reading.");
        }
        else if (!double.IsFinite(Input.HourMeter.Value) || Input.HourMeter.Value < 0)
        {
        ModelState.AddModelError("Input.HourMeter", "Enter a valid non-negative hour meter reading.");
        }

        // CHECKLIST VALIDATION

        int expectedQuestionCount = _inspectionChecklistService.GetChecklistCount();

        if (Input.Responses == null || Input.Responses.Count != expectedQuestionCount)
        {
            ModelState.AddModelError("Input.Responses", "The inspection checklist is incomplete.");
            return false;
        }

        // DUPLICATE CHECKLIST RECORDS

        if (Input.Responses.Select(r => r.DailyID).Distinct().Count() != expectedQuestionCount)
        {
            ModelState.AddModelError("Input.Responses", "Duplicate checklist records were detected.");
        }

        // VALIDATE INDIVIDUAL RESPONSES

        int applicableResponses = 0;

        for (int i = 0; i < Input.Responses.Count; i++)
        {
            var response = Input.Responses[i];

            string statusKey = $"Input.Responses[{i}].Status";

            string notesKey = $"Input.Responses[{i}].Notes";

            string severityKey = $"Input.Responses[{i}].Severity";

            // VALID RESPONSE REQUIRED

            if (!_inspectionChecklistService.IsValidResponse(response.Status))
            {
                ModelState.AddModelError(statusKey, "Select an inspection response.");
                continue;
            }

            // COUNT APPLICABLE RESPONSES

            if (response.Status != "N/A")
            {
                applicableResponses++;
            }

            // CONDITION DESCRIPTION REQUIRED

            if (_inspectionChecklistService.RequiresNotes(response.Status))
            {
                if (string.IsNullOrWhiteSpace(response.Notes))
                {
                    ModelState.AddModelError(notesKey, "A condition description is required.");
                }
            }

            // DESCRIPTION LENGTH

            if (response.Notes?.Length > 1000)
            {
                ModelState.AddModelError(notesKey, "Condition descriptions cannot exceed 1000 characters.");
            }

            // ATTENTION SEVERITY VALIDATION

            if (response.Status == "Attention")
            {
                if (response.Severity != "Minor" && response.Severity != "High" && response.Severity != "Critical")
                {
                ModelState.AddModelError(severityKey, "Select Minor, High, or Critical severity.");
                }
            }
        }

        // PREVENT ALL N/A INSPECTIONS

        if (applicableResponses == 0)
        {
            ModelState.AddModelError("Input.Responses", "At least one applicable inspection response is required.");
        }

        // GENERAL NOTES VALIDATION

        if (Input.GeneralNotes?.Length > 2000)
        {
            ModelState.AddModelError("Input.GeneralNotes", "General notes cannot exceed 2000 characters.");
        }

        // ELECTRONIC SIGNATURE VALIDATION

        string initials = Input.SignatureInitials?.Trim() ?? string.Empty;

        if (!System.Text.RegularExpressions.Regex.IsMatch(initials, @"\A[A-Za-z]{2,10}\z"))
        {
        ModelState.AddModelError("Input.SignatureInitials", "Enter valid signature initials containing 2 to 10 letters.");
        }

        // INSPECTION CERTIFICATION

        if (!Input.SignatureConfirmed)
        {
        ModelState.AddModelError("Input.SignatureConfirmed", "You must certify the inspection before submitting.");
        }

        return ModelState.IsValid;
    }

    // EQUIPMENT HOUR METER ADJUSTMENT

    private async Task<bool> ApplyEquipmentHourAdjustmentAsync(Inspection inspection, HeavyEquipmentMonitoring.Models.Equipment equipment, DateTime now)
    {
        // REQUIRE AN ACTIVE DATABASE TRANSACTION

        if (_context.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("Equipment hour adjustments require a database transaction.");
        }

        // VALIDATE EQUIPMENT RELATIONSHIP

        if (inspection.EquipmentID != equipment.EquipmentID)
        {
            ModelState.AddModelError(string.Empty, "The inspection equipment does not match.");
            return false;
        }


        // VALIDATE EQUIPMENT STATUS

        if (equipment.IsSold || equipment.IsOutOfService)
        {
            ModelState.AddModelError(string.Empty, "Archived equipment cannot be inspected.");
            return false;
        }


        // VALIDATE HOUR METER

        if (!Input.HourMeter.HasValue || !double.IsFinite(Input.HourMeter.Value) || Input.HourMeter.Value < 0)
        {
            ModelState.AddModelError("Input.HourMeter", "Enter a valid equipment hour meter reading.");
            return false;
        }


        // RECORD PENDING SIMULATED ENGINE HOURS

        if (equipment.EngineStatus == "Running" || equipment.EngineStatus == "Idle")
        {
            if (!equipment.LastTelemetryAt.HasValue)
            {
                ModelState.AddModelError(string.Empty, "Equipment telemetry timestamp is missing.");
                return false;
            }

            DateTime lastTelemetryAt = DateTime.SpecifyKind(equipment.LastTelemetryAt.Value, DateTimeKind.Utc);

            if (now < lastTelemetryAt)
            {
                ModelState.AddModelError(string.Empty, "The equipment telemetry timestamp is invalid.");
                return false;
            }

            if ((now - lastTelemetryAt).TotalSeconds >= 1)
            {
                bool hoursRecorded = await _engineHourService.RecordEngineHoursAsync( equipment.EquipmentID, lastTelemetryAt, now);

                if (!hoursRecorded)
                {
                    ModelState.AddModelError(string.Empty, "Unable to synchronize equipment engine hours.");
                    return false;
                }

                await _context.Entry(equipment).ReloadAsync();
            }
        }

        // RETRIEVE LATEST EQUIPMENT HOURS

        double previousEngineHours = equipment.TotalEngineHours;

        double submittedEngineHours = Input.HourMeter.Value;

        // VALIDATE EXISTING EQUIPMENT HOURS

        if (!double.IsFinite(previousEngineHours) || previousEngineHours < 0)
        {
            ModelState.AddModelError( string.Empty, "The equipment has an invalid recorded hour meter.");
            return false;
        }

        // PREVENT DECREASING EQUIPMENT HOURS

        if (submittedEngineHours < previousEngineHours)
        {
            ModelState.AddModelError("Input.HourMeter", $"The hour meter cannot be below " + $"{previousEngineHours:R} hours.");
            return false;
        }

        // CALCULATE MANUAL HOUR ADJUSTMENT

        double hourAdjustment = submittedEngineHours - previousEngineHours;

        // RECORD INSPECTION HOUR HISTORY

        inspection.PreviousEngineHours = previousEngineHours;

        inspection.EngineHoursAtInspection = submittedEngineHours;

        inspection.EngineHourAdjustment = hourAdjustment;

        // UPDATE EQUIPMENT LIFETIME HOURS

        equipment.TotalEngineHours = submittedEngineHours;

        return true;
    }

    // FINAL INSPECTION SUBMISSION

    public async Task<IActionResult> OnPostSubmitAsync(int id)
    {
        // AUTHENTICATE CURRENT USER

        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
        {
            return Challenge();
        }

        // VALIDATE INSPECTION ID

        if (id <= 0 || Input.InspectionID != id)
        {
            return BadRequest("Invalid inspection ID.");
        }

        // VALIDATE SUBMITTED INPUT

        if (!ValidateFinalInspectionInput())
        {
            string errors = string.Join( " ", ModelState.Values.SelectMany(v => v.Errors).Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid inspection input." : e.ErrorMessage));
            TempData["ErrorMessage"] = errors;
            return RedirectToPage("./DailyInspection", new { id = id });
        }

        // BEGIN DATABASE TRANSACTION

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // GET OPERATIONAL TIMESTAMPS

        DateTime now = _simulationClock.UtcNowSeconds;

        DateTime inspectionDate =  _simulationClock.LocalNow.Date;

        // LOAD INSPECTION

        var inspection = await _context.Inspection.FirstOrDefaultAsync(i => i.InspectionID == id);

        if (inspection == null)
        {
            return NotFound();
        }

        // VERIFY INSPECTION OWNERSHIP

        if (inspection.UserID != currentUser.Id)
        {
            return Forbid();
        }

        // PREVENT RESUBMISSION

        if (inspection.Status != "Draft")
        {
            return BadRequest("This inspection has already been submitted.");
        }

        // VERIFY OPERATIONAL DATE

        if (inspection.InspectionDate.Date != inspectionDate)
        {
            return BadRequest("This inspection is not from the current operational day.");
        }

        if (now < inspection.StartedAt)
        {
            return BadRequest("The inspection submission timestamp is invalid.");
        }

        // LOAD EQUIPMENT

        var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == inspection.EquipmentID);

        if (equipment == null)
        {
            return NotFound("Equipment was not found.");
        }

        if (equipment.IsSold || equipment.IsOutOfService)
        {
            return BadRequest("Archived equipment cannot be inspected.");
        }


        // PREVENT DUPLICATE VALID INSPECTIONS

        DateTime nextInspectionDate = inspectionDate.AddDays(1);

        bool existingValidInspection = await _context.Inspection.AnyAsync(i =>
            i.InspectionID != id &&
            i.EquipmentID == equipment.EquipmentID &&
            i.InspectionDate >= inspectionDate &&
            i.InspectionDate < nextInspectionDate &&
            i.CompletedAt != null &&
            i.Status == "Passed" &&
            !i.HasCriticalDefect);

        if (existingValidInspection)
        {
            return BadRequest("This equipment already has a valid inspection today.");
        }


        // PREVENT CONFLICTING PENDING REVIEWS

        bool existingPendingReview = await _context.Inspection.AnyAsync(i =>
            i.InspectionID != id &&
            i.EquipmentID == equipment.EquipmentID &&
            i.InspectionDate >= inspectionDate &&
            i.InspectionDate < nextInspectionDate &&
            (i.Status == "Pending Review" || i.ReviewStatus == "Pending"));

        if (existingPendingReview)
        {
            return BadRequest("This equipment already has an inspection awaiting review.");
        }

        // LOAD EXISTING CHECKLIST RECORDS

        var dailyInspections = await _context.DailyInspection.Where(d => d.InspectionID == id).OrderBy(d => d.DailyID).ToListAsync();

        // VERIFY CHECKLIST STRUCTURE

        var expectedChecklist = _inspectionChecklistService.GetChecklistItems();

        if (!dailyInspections.Select(d => d.CheckListItem).SequenceEqual(expectedChecklist))
        {
            return BadRequest("The inspection checklist does not match the required checklist.");
        }


        // VERIFY CHECKLIST OWNERSHIP

        if (dailyInspections.Any(d => d.EquipmentID != inspection.EquipmentID || d.UserID != currentUser.Id))
        {
            return BadRequest("Invalid checklist record ownership.");
        }

        // VERIFY SUBMITTED CHECKLIST IDS

        var existingDailyIDs = dailyInspections.Select(d => d.DailyID).ToHashSet();

        var submittedDailyIDs = Input.Responses.Select(r => r.DailyID).ToHashSet();

        if (!existingDailyIDs.SetEquals(submittedDailyIDs))
        {
            return BadRequest("Invalid checklist records were submitted.");
        }

        // SYNCHRONIZE AND UPDATE EQUIPMENT HOURS

        bool hoursUpdated = await ApplyEquipmentHourAdjustmentAsync( inspection, equipment, now);

        if (!hoursUpdated)
        {
            await transaction.RollbackAsync();
            string errors = string.Join( " ", ModelState.Values.SelectMany(v => v.Errors).Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid equipment hour meter." : e.ErrorMessage));
            TempData["ErrorMessage"] = errors;
            return RedirectToPage("./DailyInspection", new { id = id });
        }

        // PREPARE CHECKLIST RESPONSES

        var submittedResponses = Input.Responses.ToDictionary(r => r.DailyID);

        bool requiresSupervisorReview = false;

        bool hasCriticalDefect = false;


        // SAVE CHECKLIST RESPONSES

        foreach (var dailyInspection in dailyInspections)
        {
            var response = submittedResponses[dailyInspection.DailyID];

            dailyInspection.Status = response.Status;

            switch (response.Status)
            {
                case "Normal":

                    dailyInspection.Severity = "None";
                    dailyInspection.Notes = null;
                    break;

                case "Monitor":

                    dailyInspection.Severity = "Minor";
                    dailyInspection.Notes = response.Notes?.Trim();
                    break;

                case "Attention":

                    dailyInspection.Severity = response.Severity;

                    dailyInspection.Notes = response.Notes?.Trim();

                    requiresSupervisorReview = true;

                    if (response.Severity == "High" || response.Severity == "Critical")
                    {
                        hasCriticalDefect = true;
                    }

                    break;

                case "N/A":

                    dailyInspection.Severity = "None";
                    dailyInspection.Notes = null;

                    break;
            }
        }

        // SAVE GENERAL INSPECTION NOTES

        inspection.Notes = string.IsNullOrWhiteSpace(Input.GeneralNotes) ? null : Input.GeneralNotes.Trim();

        // RECORD PERMANENT ELECTRONIC SIGNATURE

        inspection.SignatureInitials = Input.SignatureInitials!.Trim().ToUpperInvariant();

        inspection.SignedByName = currentUser.UserName ?? currentUser.Email ?? currentUser.Id;

        inspection.SignatureConfirmed = true;

        inspection.SignedAt = now;

        inspection.CompletedAt = now;

        // RECORD SAFETY DEFECT STATUS

        inspection.HasCriticalDefect = hasCriticalDefect;

        // DETERMINE FINAL INSPECTION STATUS

        if (requiresSupervisorReview)
        {
            inspection.Status = "Pending Review";
            inspection.ReviewStatus = "Pending";
        }
        else
        {
            inspection.Status = "Passed";
            inspection.ReviewStatus = "Not Required";
        }


        // INITIALIZE SUPERVISOR REVIEW FIELDS

        inspection.ReviewedByUserID = null;

        inspection.ReviewedByName = null;

        inspection.ReviewedAt = null;

        inspection.ReviewNotes = null;

        // GENERATE MONITOR ALERTS

        foreach (var item in dailyInspections)
        {
            if (item.Status != "Monitor")
            {
                continue;
            }

            var alert = new Alert
            {
                EquipmentID = equipment.EquipmentID,

                InspectionID = inspection.InspectionID,

                DailyID = item.DailyID,

                AlertCode = "INSP-MONITOR",

                Severity = "Monitor",

                Message = $"{item.CheckListItem}: {item.Notes}",

                CreatedAt = now,

                ResolvedAt = null,

                ResolvedByUserID = null,

                ResolutionNotes = null
            };

            _context.Alert.Add(alert);
        }
        
        // SAVE AND COMMIT DATABASE CHANGES

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

         // GENERATE HIGH AND CRITICAL SAFETY ALERTS

        if (hasCriticalDefect)
        {
            await _safetyHoldService.RecordInspectionAlertsAsync(inspection, equipment, dailyInspections, now);
        }

        // DISPLAY SUBMISSION RESULT

        if (hasCriticalDefect)
        {
            TempData["SuccessMessage"] = "Inspection submitted with a High or Critical safety defect. " + "Equipment has been placed on safety hold. " + "Mechanic sign-off is required before restoration.";
        }
        else if (requiresSupervisorReview)
        {
            TempData["SuccessMessage"] = "Inspection submitted successfully. " + "Supervisor review is required.";
        }
        else
        {
            TempData["SuccessMessage"] = "Daily inspection completed successfully.";
        }

        // RETURN TO INSPECTIONS DASHBOARD

        return RedirectToPage("./Index");
    }
}
