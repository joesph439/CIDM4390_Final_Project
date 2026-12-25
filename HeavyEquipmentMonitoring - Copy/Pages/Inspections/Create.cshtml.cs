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
public class CreateModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    private readonly InspectionChecklistService _inspectionChecklistService;
    private readonly UserManager<ApplicationUser> _userManager;
    public CreateModel(ApplicationDbContext context, SimulationClock simulationClock, InspectionChecklistService inspectionChecklistService, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _simulationClock = simulationClock;
        _inspectionChecklistService = inspectionChecklistService;
        _userManager = userManager;
    }

    // FORM INPUT

    [BindProperty]
    public InspectionInput Input {get; set;} = new();


    public class InspectionInput
    {
        [Required(ErrorMessage = "Please select equipment.")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select valid equipment.")]
        public int EquipmentID {get; set;}
    }

    // PAGE DATA

    public DateTime CurrentInspectionDate {get; set;}
    public string InspectorName {get; set;} = string.Empty;
    public List<EquipmentOption> EquipmentList {get; set;} = new();
    public IReadOnlyList<string> ChecklistItems {get; set;} = Array.Empty<string>();
    public class EquipmentOption
    {
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public double TotalEngineHours {get; set;}
        public string EngineStatus {get; set;} = string.Empty;
    }

    // GET REQUEST
    public async Task<IActionResult> OnGetAsync(int? equipmentID)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        if (equipmentID.HasValue)
        {
            Input.EquipmentID = equipmentID.Value;
        }

        await LoadPageDataAsync(user);
        return Page();
    }

    // POST REQUEST
    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        await LoadPageDataAsync(user);

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Capture one shared operational timestamp

        DateTime now = _simulationClock.UtcNowSeconds;

        TimeZoneInfo centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        DateTime inspectionDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(now, DateTimeKind.Utc), centralTimeZone).Date;

        DateTime nextDate = inspectionDate.AddDays(1);

        // Begin database transaction

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // VALIDATE EQUIPMENT

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == Input.EquipmentID);


        if (equipment == null)
        {
            ModelState.AddModelError("Input.EquipmentID", "The selected equipment was not found.");
            return Page();
        }


        if (equipment.IsSold || equipment.IsOutOfService)
        {
            ModelState.AddModelError("Input.EquipmentID", "Archived equipment cannot be inspected.");

            return Page();
        }

        // VALIDATE PROJECT ASSIGNMENT

        var activeAssignments = await
            (
                from assignment in _context.ProjectEquipment.AsNoTracking()

                join project in _context.Project.AsNoTracking()

                    on assignment.ProjectID
                    equals project.ProjectID

                where assignment.EquipmentID == equipment.EquipmentID && assignment.RemovedDate == null

                select new
                {
                    assignment.ProjEquipID,
                    project.ProjectStatus
                }
            )

            .ToListAsync();

        if (activeAssignments.Count > 1)
        {
            ModelState.AddModelError(string.Empty, "Equipment has conflicting project assignments.");

            return Page();
        }


        var activeAssignment = activeAssignments.FirstOrDefault();


        if (activeAssignment != null && activeAssignment.ProjectStatus != "Active")
        {
            ModelState.AddModelError(string.Empty, "Equipment is assigned to an inactive project.");
            return Page();
        }

        // CHECK TODAY'S INSPECTIONS

        var dailyInspections = await _context.Inspection.AsNoTracking().Where(i => i.EquipmentID == equipment.EquipmentID && i.InspectionDate >= inspectionDate && i.InspectionDate < nextDate).ToListAsync();

        // CHECK PENDING SUPERVISOR REVIEW

        bool hasPendingReview = dailyInspections.Any(i => i.Status == "Pending Review" || i.ReviewStatus == "Pending");
        
        if (hasPendingReview)
        {
            ModelState.AddModelError(string.Empty, "This equipment already has an inspection awaiting supervisor review.");
            return Page();
        }

        var latestSubmittedInspection = dailyInspections.Where(i => i.CompletedAt.HasValue && (i.Status == "Passed" || i.Status == "Failed")).OrderByDescending(i => i.CompletedAt).ThenByDescending(i => i.InspectionID).FirstOrDefault();

        bool hasValidInspection = latestSubmittedInspection != null && latestSubmittedInspection.Status == "Passed" && !latestSubmittedInspection.HasCriticalDefect;


        if (hasValidInspection)
        {
            ModelState.AddModelError(string.Empty, "This equipment already has a valid inspection today.");
            return Page();
        }

        // CHECK EXISTING DRAFT

        var existingDrafts = dailyInspections.Where(i => i.Status == "Draft").ToList();


        if (existingDrafts.Count > 1)
        {
            ModelState.AddModelError(string.Empty, "Multiple inspection drafts exist for this equipment.");
            return Page();
        }

        var existingDraft = existingDrafts.FirstOrDefault();

        if (existingDraft != null)
        {
            if (existingDraft.UserID != user.Id)
            {
                ModelState.AddModelError(string.Empty, "Another employee has already started today's inspection.");
                return Page();
            }

            // Load existing checklist records

            var existingChecklist = await _context.DailyInspection.Where(d => d.InspectionID == existingDraft.InspectionID).OrderBy(d => d.DailyID).ToListAsync();

            var currentChecklist = _inspectionChecklistService.GetChecklistItems();

            // Determine whether the draft uses
            // the current checklist format

            bool matchesCurrentChecklist = existingChecklist.Select(d => d.CheckListItem).SequenceEqual(currentChecklist);


            if (!matchesCurrentChecklist)
            {
                // Only replace completely unanswered drafts

                bool hasExistingResponses = existingChecklist.Any(d =>
                    d.Status != "Pending"
                    || d.Severity != "None"
                    || !string.IsNullOrWhiteSpace(d.Notes))
                || !string.IsNullOrWhiteSpace(existingDraft.Notes)

                || existingDraft.CompletedAt.HasValue

                || existingDraft.SignatureConfirmed

                || existingDraft.SignedAt.HasValue

                || !string.IsNullOrWhiteSpace(existingDraft.SignatureInitials);


                if (hasExistingResponses)
                {
                    ModelState.AddModelError(string.Empty, "This draft uses an older checklist and contains saved information. Its records have been preserved.");
                    return Page();
                }


                // Remove outdated unanswered checklist

                _context.DailyInspection.RemoveRange(existingChecklist);


                // Generate the new checklist

                foreach (string checklistItem in currentChecklist)
                {
                    var dailyInspection = new DailyInspection
                        {
                            InspectionID = existingDraft.InspectionID,

                            EquipmentID = existingDraft.EquipmentID,

                            UserID = existingDraft.UserID,

                            CheckListItem = checklistItem,

                            Status = "Pending",

                            Severity ="None",

                            Notes = null
                        };

                    _context.DailyInspection.Add(dailyInspection);
                }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Inspection draft #{existingDraft.InspectionID} updated to the current checklist.";
            }
            else
            {
                TempData["SuccessMessage"] = $"Existing inspection draft #{existingDraft.InspectionID} found.";
            }

            await transaction.CommitAsync();
            return RedirectToPage("./DailyInspection", new{ id = existingDraft.InspectionID});
        }

        // CREATE PARENT INSPECTION

        var inspection = new Inspection
        {
            EquipmentID = equipment.EquipmentID,

            UserID = user.Id,

            ProjEquipID = activeAssignment?.ProjEquipID,

            InspectionDate = inspectionDate,

            StartedAt = now,

            CompletedAt = null,

            Status = "Draft",

            EngineHoursAtInspection = null,

            HasCriticalDefect = false,

            Notes = null
        };

        _context.Inspection.Add(inspection);

        await _context.SaveChangesAsync();

        // CREATE CHECKLIST RESPONSES

        foreach (string checklistItem in _inspectionChecklistService.GetChecklistItems())
        {
            var dailyInspection = new DailyInspection
                {
                    InspectionID = inspection.InspectionID,

                    EquipmentID = equipment.EquipmentID,

                    UserID = user.Id,

                    CheckListItem = checklistItem,

                    Status = "Pending",

                    Severity = "None",

                    Notes = null
                };

            _context.DailyInspection.Add(dailyInspection);
        }


        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Inspection draft #{inspection.InspectionID} created successfully.";

        return RedirectToPage( "./DailyInspection", new {id = inspection.InspectionID});
    }

    // LOAD PAGE DATA

    private async Task LoadPageDataAsync(ApplicationUser user)
    {
        CurrentInspectionDate = _simulationClock.LocalNow.Date;

        InspectorName = user.UserName ?? user.Email ?? "Unknown Inspector";

        ChecklistItems = _inspectionChecklistService.GetChecklistItems();

        var equipmentRecords = await _context.Equipment.AsNoTracking().Where(e => !e.IsSold && !e.IsOutOfService).OrderBy(e => e.EquipmentNumber).ToListAsync();

        EquipmentList = equipmentRecords
                .Select(e => new EquipmentOption
                {
                    EquipmentID = e.EquipmentID,

                    EquipmentNumber = e.EquipmentNumber.ToString(),

                    EquipmentType = e.EquipmentType,

                    EquipmentModel = e.EquipmentModel,

                    TotalEngineHours = e.TotalEngineHours,

                    EngineStatus = e.EngineStatus
                })
                .ToList();
    }
}
