using System.ComponentModel.DataAnnotations;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Inspections
{
    [Authorize(Roles = "Supervisor")]
    public class ReviewModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly SimulationClock _simulationClock;
        private readonly UserManager<ApplicationUser> _userManager;
        public ReviewModel(ApplicationDbContext context, SimulationClock simulationClock, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _simulationClock = simulationClock;
            _userManager = userManager;
        }

        public Inspection InspectionRecord {get; set;} = null!;
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string ProjectName {get; set;} = string.Empty;
        public string InspectorName {get; set;} = string.Empty;
        public string ReviewerName {get; set;} = string.Empty;
        public bool CanApprove {get; set;}
        public List<DailyInspection> Checklist {get; set;} = new();
        public int MonitorCount {get; set;}
        public int AttentionCount {get; set;}
        public int CriticalDefectCount {get; set;}

        // REVIEW INPUT

        [BindProperty]
        public ReviewInput Input {get; set;} = new();
        public class ReviewInput
        {
            public int InspectionID {get; set;}

            [Required(ErrorMessage = "Select a review decision.")]
            public string Decision {get; set;} = string.Empty;

            [Required(ErrorMessage = "Enter supervisor review notes.")]
            [MaxLength(2000)]
            public string ReviewNotes {get; set;} = string.Empty;
        }

        // PROJECT AUTHORIZATION
        private async Task<bool> CanReviewInspectionAsync(Inspection inspection, string userID)
        {
            // Prevent reviewing your own inspection.

            if (inspection.UserID == userID)
            {
                return false;
            }

            // Require a project assignment.

            if (!inspection.ProjEquipID.HasValue)
            {
                return false;
            }

            var assignment = await _context.ProjectEquipment.AsNoTracking().FirstOrDefaultAsync(p => p.ProjEquipID == inspection.ProjEquipID.Value && p.EquipmentID == inspection.EquipmentID);

            if (assignment == null)
            {
                return false;
            }

            // Supervisor must belong to the inspection project.

            return await _context.ProjectUser.AnyAsync(p => p.ProjectID == assignment.ProjectID && p.UserID == userID);
        }

        // LOAD REVIEW PAGE
        public async Task<IActionResult> OnGetAsync(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
            {
                return Challenge();
            }

            var inspection = await _context.Inspection.AsNoTracking().FirstOrDefaultAsync(i => i.InspectionID == id);

            if (inspection == null)
            {
                return NotFound();
            }

            if (!await CanReviewInspectionAsync(inspection, currentUser.Id))
            {
                return Forbid();
            }

            if (inspection.Status != "Pending Review" || inspection.ReviewStatus != "Pending" || inspection.CompletedAt == null)
            {
                TempData["ErrorMessage"] = "This inspection is not awaiting supervisor review.";

                return RedirectToPage("./Index");
            }

            var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == inspection.EquipmentID);

            if (equipment == null)
            {
                return NotFound();
            }

            // EQUIPMENT AND INSPECTION INFORMATION

            InspectionRecord = inspection;

            EquipmentNumber = equipment.EquipmentNumber.ToString();

            EquipmentType = equipment.EquipmentType;

            EquipmentModel = equipment.EquipmentModel;

            InspectorName = inspection.SignedByName ?? inspection.UserID;

            ReviewerName = currentUser.UserName ?? currentUser.Email ?? currentUser.Id;

            // PROJECT INFORMATION

            ProjectName = await (
                from assignment in _context.ProjectEquipment
                join project in _context.Project on assignment.ProjectID equals project.ProjectID
                where assignment.ProjEquipID == inspection.ProjEquipID
                select project.ProjectName
            ).FirstOrDefaultAsync() ?? "Unassigned";

            // LOAD CHECKLIST

            Checklist = await _context.DailyInspection.AsNoTracking().Where(d => d.InspectionID == id).OrderBy(d => d.DailyID).ToListAsync();

            MonitorCount = Checklist.Count(d => d.Status == "Monitor");

            AttentionCount = Checklist.Count(d => d.Status == "Attention");

            CriticalDefectCount = Checklist.Count(d => d.Severity == "Critical");

            CanApprove = !inspection.HasCriticalDefect && CriticalDefectCount == 0;

            // INITIALIZE REVIEW FORM

            Input = new ReviewInput
            {
                InspectionID = id
            };

            return Page();
        }

        // SUBMIT SUPERVISOR REVIEW
        public async Task<IActionResult> OnPostReviewAsync(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
            {
                return Challenge();
            }

            // VALIDATE REVIEW INPUT

            if (id <= 0 || Input.InspectionID != id)
            {
                return BadRequest("Invalid inspection ID.");
            }

            if (Input.Decision != "Approved" && Input.Decision != "Rejected")
            {
                ModelState.AddModelError("Input.Decision", "Select a valid review decision.");
            }

            if (string.IsNullOrWhiteSpace(Input.ReviewNotes))
            {
                ModelState.AddModelError("Input.ReviewNotes", "Supervisor review notes are required.");
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));

                return RedirectToPage("./Review", new { id });
            }

            // BEGIN TRANSACTION

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // LOAD INSPECTION

            var inspection = await _context.Inspection.FirstOrDefaultAsync(i => i.InspectionID == id);

            if (inspection == null)
            {
                return NotFound();
            }

            // VERIFY SUPERVISOR AUTHORIZATION

            if (!await CanReviewInspectionAsync(inspection, currentUser.Id))
            {
                return Forbid();
            }

            // PREVENT DUPLICATE REVIEWS

            if (inspection.Status != "Pending Review" || inspection.ReviewStatus != "Pending" || inspection.CompletedAt == null)
            {
                return BadRequest("This inspection is not awaiting review.");
            }


            // VERIFY ORIGINAL SIGNATURE

            if (!inspection.SignatureConfirmed || inspection.SignedAt == null || string.IsNullOrWhiteSpace(inspection.SignatureInitials))
            {
                return BadRequest("The original inspection signature is incomplete.");
            }


            // VERIFY REVIEW TIMESTAMP

            DateTime now = _simulationClock.UtcNowSeconds;

            if (now < inspection.CompletedAt.Value)
            {
                return BadRequest("The review timestamp cannot precede submission.");
            }


            // CHECK CRITICAL SAFETY DEFECTS

            bool hasCriticalDefect = inspection.HasCriticalDefect || await _context.DailyInspection.AnyAsync(d => d.InspectionID == id && d.Severity == "Critical");

            if (Input.Decision == "Approved" && hasCriticalDefect)
            {
                TempData["ErrorMessage"] = "Critical safety defects require corrective " + "action and verification before approval.";

                return RedirectToPage("./Review", new { id });
            }


            // PREVENT DUPLICATE PASSED INSPECTIONS

            if (Input.Decision == "Approved")
            {
                DateTime inspectionDate = inspection.InspectionDate.Date;

                DateTime nextDate = inspectionDate.AddDays(1);

                bool existingValidInspection = await _context.Inspection.AnyAsync(i =>
                        i.InspectionID != id &&
                        i.EquipmentID == inspection.EquipmentID &&
                        i.InspectionDate >= inspectionDate &&
                        i.InspectionDate < nextDate &&
                        i.CompletedAt != null &&
                        i.Status == "Passed" && !i.HasCriticalDefect);

                if (existingValidInspection)
                {
                    return BadRequest("A valid inspection already exists " + "for this equipment and inspection date.");
                }
            }

            // RECORD SUPERVISOR REVIEW

            inspection.ReviewedByUserID = currentUser.Id;

            inspection.ReviewedByName = currentUser.UserName ?? currentUser.Email ?? currentUser.Id;

            inspection.ReviewedAt = now;

            inspection.ReviewNotes = Input.ReviewNotes.Trim();

            inspection.ReviewStatus = Input.Decision;

            // UPDATE INSPECTION STATUS

            if (Input.Decision == "Approved")
            {
                inspection.Status = "Passed";
            }
            else
            {
                inspection.Status = "Failed";
            }

            // SAVE REVIEW

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            // DISPLAY REVIEW RESULT

            TempData["SuccessMessage"] = Input.Decision == "Approved" ? "Inspection approved successfully." : "Inspection rejected. Reinspection is required.";

            return RedirectToPage("./Index");
        }
    }
}
