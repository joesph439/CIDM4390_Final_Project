using System.Security.Claims;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Inspections
{
    [Authorize]
    public class DetailsModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        public DetailsModel(ApplicationDbContext context)
        {
            _context = context;
        }
        public Inspection InspectionRecord {get; set;} = null!;
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string ProjectName {get; set;} = "Standby";
        public string CrewType {get; set;} = "Unassigned";
        public string InspectorName {get; set;} = string.Empty;
        public List<DailyInspection> Checklist {get; set;} = new();
        public int TotalQuestions {get; set;}
        public int NormalCount {get; set;}
        public int MonitorCount {get; set;}
        public int AttentionCount {get; set;}
        public int NotApplicableCount {get; set;}
        public int MinorDefectCount {get; set;}
        public int CriticalDefectCount {get; set;}
        public string DisplayStatus {get; set;} = string.Empty;

        // GET INSPECTION DETAILS
        public async Task<IActionResult> OnGetAsync(int id)
        {
            if (id <= 0)
            {
                return NotFound();
            }

            string? currentUserID = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(currentUserID))
            {
                return Challenge();
            }

            // LOAD INSPECTION

            var inspection = await _context.Inspection.AsNoTracking().FirstOrDefaultAsync(i => i.InspectionID == id);

            if (inspection == null)
            {
                return NotFound();
            }

            // PREVENT ACCESS TO UNCOMPLETED INSPECTIONS

            if (inspection.Status == "Draft" || inspection.CompletedAt == null)
            {
                return NotFound();
            }

            // VERIFY VIEW PERMISSION

            bool canView = inspection.UserID == currentUserID || User.IsInRole("Admin");

            if (!canView && User.IsInRole("Supervisor") && inspection.ProjEquipID.HasValue)
            {
                int? projectID = await _context.ProjectEquipment.AsNoTracking().Where(p =>
                        p.ProjEquipID == inspection.ProjEquipID.Value &&
                        p.EquipmentID == inspection.EquipmentID)
                    .Select(p => (int?)p.ProjectID)
                    .FirstOrDefaultAsync();

                if (projectID.HasValue)
                {
                    canView = await _context.ProjectUser.AsNoTracking().AnyAsync(p => p.ProjectID == projectID.Value && p.UserID == currentUserID);
                }
            }

            if (!canView)
            {
                return Forbid();
            }

            InspectionRecord = inspection;

            // LOAD EQUIPMENT INFORMATION

            var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == inspection.EquipmentID);

            if (equipment == null)
            {
                return NotFound();
            }

            EquipmentNumber = equipment.EquipmentNumber.ToString();
            EquipmentType = equipment.EquipmentType;
            EquipmentModel = equipment.EquipmentModel;

            // LOAD HISTORICAL PROJECT ASSIGNMENT

            if (inspection.ProjEquipID.HasValue)
            {
                var assignment = await
                    (from pe in _context.ProjectEquipment.AsNoTracking()
                     join p in _context.Project.AsNoTracking() on pe.ProjectID equals p.ProjectID
                     where pe.ProjEquipID == inspection.ProjEquipID.Value && pe.EquipmentID == inspection.EquipmentID
                     select new
                     {
                         p.ProjectName,
                         pe.CrewType
                     })
                    .FirstOrDefaultAsync();

                if (assignment != null)
                {
                    ProjectName = assignment.ProjectName;
                    CrewType = assignment.CrewType;
                }
                else
                {
                    ProjectName = "Assignment Unavailable";
                }
            }

            // LOAD INSPECTOR INFORMATION

            InspectorName = inspection.SignedByName ?? inspection.UserID;

            // LOAD CHECKLIST RESPONSES

            Checklist = await _context.DailyInspection.AsNoTracking().Where(d => d.InspectionID == inspection.InspectionID).OrderBy(d => d.DailyID).ToListAsync();

            // CALCULATE CHECKLIST SUMMARY

            TotalQuestions = Checklist.Count;

            NormalCount = Checklist.Count(d => d.Status == "Normal");

            MonitorCount = Checklist.Count(d => d.Status == "Monitor");

            AttentionCount = Checklist.Count(d => d.Status == "Attention");

            NotApplicableCount = Checklist.Count(d => d.Status == "N/A");

            MinorDefectCount = Checklist.Count(d => d.Status == "Attention" && d.Severity == "Minor");

            CriticalDefectCount = Checklist.Count(d => d.Status == "Attention" && (d.Severity == "High" || d.Severity == "Critical"));

            // DETERMINE DISPLAY STATUS

            if (inspection.HasCriticalDefect || CriticalDefectCount > 0)
            {
                DisplayStatus = "Safety Defect";
            }
            else if (inspection.Status == "Pending Review")
            {
                DisplayStatus = "Pending Review";
            }
            else if (inspection.Status == "Passed")
            {
                DisplayStatus = "Inspected";
            }
            else if (inspection.Status == "Failed")
            {
                DisplayStatus = "Failed";
            }
            else
            {
                DisplayStatus = inspection.Status;
            }

            return Page();
        }
    }
}