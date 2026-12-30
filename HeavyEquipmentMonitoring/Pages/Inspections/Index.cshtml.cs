using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Services;
using System.Security.Claims;
using HeavyEquipmentMonitoring.Models;

namespace HeavyEquipmentMonitoring.Pages.Inspections;

public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    public IndexModel(ApplicationDbContext context, SimulationClock simulationClock)
    {
        _context = context;
        _simulationClock = simulationClock;
    }
    public DateTime CurrentInspectionDate {get; set;}
    public int TotalEquipment {get; set;}
    public int InspectedToday {get; set;}
    public int NotInspected {get; set;}
    public int FailedInspections {get; set;}
    public int SafetyDefects {get; set;}
    public int DraftInspections {get; set;}
    public double CompliancePercentage {get; set;}
    public int PendingReviewInspections {get; set;}

    // SEARCH AND FILTERS

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public int? ProjectFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? CrewFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter {get; set;}

    // PAGINATION

    [BindProperty(SupportsGet = true)]
    public int PageNumber {get; set;} = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize {get; set;} = 25;
    public int MatchingEquipment {get; set;}
    public int TotalPages {get; set;}
    public int FirstDisplayedRecord {get; set;}
    public int LastDisplayedRecord {get; set;}
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;

    // DASHBOARD DATA
    public List<InspectionDashboardRow> InspectionList {get; set;} = new();
    public List<ProjectOption>  ProjectList {get; set;} = new();

    // PROJECT FILTER OPTIONS
    public class ProjectOption
    {
        public int ProjectID {get; set;}

        public string ProjectName {get; set;} = string.Empty;
    }

    // INSPECTION DASHBOARD ROW
    public class InspectionDashboardRow
    {
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public double TotalEngineHours {get; set;}
        public string EngineStatus {get; set;} = string.Empty;
        public int? ProjectID {get; set;}
        public string ProjectName {get; set;} = "Standby";
        public string CrewType {get; set;} = "Unassigned";
        public bool HasAssignmentConflict {get; set;}
        public int? InspectionID {get; set;}
        public string? InspectorName {get; set;}
        public DateTime? CompletedAt {get; set;}
        public double? EngineHoursAtInspection {get; set;}
        public string InspectionStatus {get; set;} = "Not Inspected";
        public bool HasValidInspection {get; set;}
        public bool HasCriticalDefect {get; set;}
        public bool HasDraftInspection {get; set;}
        public int? DraftInspectionID {get; set;}
        public bool CanContinueDraft {get; set;}
        public bool HasMultipleDrafts {get; set;}
        public bool HasPendingReview {get; set;}
        public bool CanReviewInspection {get; set;}
        public int? PendingReviewInspectionID {get; set;}
        public bool CanViewDetails {get; set;}
        
    }
    public async Task OnGetAsync()
    {
        CurrentInspectionDate = _simulationClock.LocalNow.Date;

        await LoadProjectsAsync();
        await LoadInspectionDashboardAsync();
    }

    // LOAD PROJECT FILTER OPTIONS
    private async Task LoadProjectsAsync()
    {
        ProjectList = await _context.Project.AsNoTracking()
            .Where(project => project.ProjectStatus == "Active")
            .OrderBy(project => project.ProjectName)
            .Select(project => new ProjectOption
            {
                ProjectID = project.ProjectID,
                ProjectName = project.ProjectName
            })
            .ToListAsync();
    }

    // LOAD INSPECTION DASHBOARD
    private async Task LoadInspectionDashboardAsync()
    {
        DateTime dayStart = CurrentInspectionDate;
        DateTime dayEnd = dayStart.AddDays(1);
        string? currentUserID = User.FindFirstValue(ClaimTypes.NameIdentifier);
        bool isSupervisor = User.IsInRole("Supervisor");
        bool isAdmin = User.IsInRole("Admin");
        var supervisorProjectIDs = new HashSet<int>();

        if (isSupervisor && currentUserID != null)
        {
            supervisorProjectIDs = (await _context.ProjectUser.AsNoTracking().Where(p => p.UserID == currentUserID).Select(p => p.ProjectID).ToListAsync()).ToHashSet();
        }

        // Retrieve Active Equipment

        var equipmentRecords = await _context.Equipment.AsNoTracking().Where(equipment => !equipment.IsSold && !equipment.IsOutOfService)
                .Select(equipment => new
                {
                    equipment.EquipmentID,
                    equipment.EquipmentNumber,
                    equipment.EquipmentType,
                    equipment.EquipmentModel,
                    equipment.TotalEngineHours,
                    equipment.EngineStatus
                })
                .ToListAsync();

        // Retrieve Current Project Assignments

        var assignmentRecords = await
            (
                from assignment in _context.ProjectEquipment.AsNoTracking()

                join project in _context.Project.AsNoTracking()

                    on assignment.ProjectID
                    equals project.ProjectID

                where assignment.RemovedDate == null

                select new
                {
                    assignment.ProjEquipID,
                    assignment.EquipmentID,
                    assignment.ProjectID,
                    project.ProjectName,
                    project.ProjectStatus,
                    assignment.CrewType
                }
            )
            .ToListAsync();


        var assignmentLookup = assignmentRecords.ToLookup(assignment => assignment.EquipmentID);

        // Retrieve Today's Inspections Only

        var inspectionRecords = await
            (
                from inspection in _context.Inspection.AsNoTracking()

                join user in _context.Users.AsNoTracking()

                    on inspection.UserID
                    equals user.Id
                    into inspectionUsers

                from inspector in inspectionUsers.DefaultIfEmpty()

                where inspection.InspectionDate >= dayStart && inspection.InspectionDate < dayEnd

                select new
                {
                    inspection.InspectionID,
                    inspection.EquipmentID,
                    inspection.Status,
                    inspection.CompletedAt,
                    inspection.EngineHoursAtInspection,
                    inspection.HasCriticalDefect,
                    InspectorName = inspector == null ? null: inspector.UserName ?? inspector.Email,
                    UserID = inspection.UserID,
                    inspection.ProjEquipID,
                    inspection.ReviewStatus,
                    
                }
            )
            .ToListAsync();


        var inspectionLookup = inspectionRecords.ToLookup(inspection => inspection.EquipmentID);

        // Build Equipment Inspection Rows

        var dashboardRecords = new List<InspectionDashboardRow>();

        foreach (var equipment in equipmentRecords)
        {
            var assignments = assignmentLookup[equipment.EquipmentID].ToList();

            var currentAssignment = assignments.Count == 1 ? assignments[0] : null;

            bool hasAssignmentConflict = assignments.Count > 1 || (currentAssignment != null && currentAssignment.ProjectStatus != "Active");

            var dailyInspections = inspectionLookup[equipment.EquipmentID].ToList();

            // Most Recent Submitted Inspection

            var latestInspection = dailyInspections
                    .Where(inspection => inspection.CompletedAt.HasValue&& (inspection.Status == "Passed"|| inspection.Status == "Failed" || inspection.Status == "Pending Review"))
                    .OrderByDescending(inspection => inspection.CompletedAt)
                    .ThenByDescending(inspection => inspection.InspectionID)
                    .FirstOrDefault();
            var pendingReviewInspection = dailyInspections
                    .Where(inspection =>inspection.Status == "Pending Review" && inspection.ReviewStatus == "Pending" && inspection.CompletedAt != null)
                    .OrderByDescending(inspection => inspection.CompletedAt)
                    .ThenByDescending(inspection => inspection.InspectionID)
                    .FirstOrDefault();

            bool hasPendingReview = pendingReviewInspection != null;
            bool canReviewInspection = false;

            if (isSupervisor && currentUserID != null && pendingReviewInspection != null && pendingReviewInspection.UserID != currentUserID &&  pendingReviewInspection.ProjEquipID.HasValue)
                {
                    int? inspectionProjectID = await _context.ProjectEquipment.AsNoTracking().Where(p => p.ProjEquipID == pendingReviewInspection.ProjEquipID.Value && p.EquipmentID == pendingReviewInspection.EquipmentID)
                        .Select(p => (int?)p.ProjectID)
                        .FirstOrDefaultAsync();

                    canReviewInspection = inspectionProjectID.HasValue && supervisorProjectIDs.Contains( inspectionProjectID.Value);
                }
            
            // IDENTIFY EXISTING DRAFT INSPECTIONS

            var draftInspections = dailyInspections.Where(i => i.Status == "Draft").ToList();

            bool hasDraftInspection = draftInspections.Count > 0;

            bool hasMultipleDrafts = draftInspections.Count > 1;

            var draftInspection = draftInspections.Count == 1 ? draftInspections[0] : null;

            bool canContinueDraft = draftInspection != null && currentUserID != null && draftInspection.UserID == currentUserID;

            bool hasCriticalDefect = latestInspection?.HasCriticalDefect == true || pendingReviewInspection?.HasCriticalDefect == true;

            bool hasValidInspection = latestInspection != null && latestInspection.Status == "Passed" && !hasCriticalDefect && !hasPendingReview;

            string inspectionStatus;
            

            if (hasCriticalDefect)
            {
                inspectionStatus = "Safety Defect";
            }
            else if (hasPendingReview)
            {
                inspectionStatus = "Pending Review";
            }
            else if (hasValidInspection)
            {
                inspectionStatus = "Inspected";
            }
            else if (latestInspection?.Status == "Failed")
            {
                inspectionStatus = "Failed";
            }
            else if (hasDraftInspection)
            {
                inspectionStatus = "Draft";
            }
            else
            {
                inspectionStatus = "Not Inspected";
            }

            // DETERMINE WHETHER THE USER CAN VIEW INSPECTION DETAILS

            bool canViewDetails = false;

            if (latestInspection != null && latestInspection.CompletedAt.HasValue && !string.IsNullOrWhiteSpace(currentUserID))
            {
                // ADMIN OR ORIGINAL INSPECTOR

                if (isAdmin || latestInspection.UserID == currentUserID)
                {
                    canViewDetails = true;
                }

                // SUPERVISOR ASSIGNED TO THE INSPECTION'S PROJECT

                else if (isSupervisor && latestInspection.ProjEquipID.HasValue)
                {
                    int? detailsProjectID = await _context.ProjectEquipment.AsNoTracking().Where(p =>
                        p.ProjEquipID == latestInspection.ProjEquipID.Value &&
                        p.EquipmentID == equipment.EquipmentID)
                    .Select(p => (int?)p.ProjectID)
                    .FirstOrDefaultAsync();

                    canViewDetails = detailsProjectID.HasValue && supervisorProjectIDs.Contains(detailsProjectID.Value);
                }
            }

            dashboardRecords.Add(new InspectionDashboardRow
                {
                    EquipmentID = equipment.EquipmentID,

                    EquipmentNumber = equipment.EquipmentNumber.ToString(),

                    EquipmentType = equipment.EquipmentType,

                    EquipmentModel = equipment.EquipmentModel,

                    TotalEngineHours = equipment.TotalEngineHours,

                    EngineStatus = equipment.EngineStatus,

                    ProjectID = currentAssignment?.ProjectID,

                    ProjectName = hasAssignmentConflict ? "Assignment Conflict" : currentAssignment?.ProjectName ?? "Standby",

                    CrewType = hasAssignmentConflict? "Unassigned": currentAssignment?.CrewType ?? "Unassigned",

                    HasAssignmentConflict = hasAssignmentConflict,

                    InspectionID = latestInspection?.InspectionID,

                    InspectorName = latestInspection?.InspectorName,

                    CompletedAt = latestInspection?.CompletedAt,

                    EngineHoursAtInspection = latestInspection?.EngineHoursAtInspection,

                    InspectionStatus = inspectionStatus,

                    HasValidInspection = hasValidInspection,

                    CanViewDetails = canViewDetails,

                    HasCriticalDefect = hasCriticalDefect,

                    HasDraftInspection = hasDraftInspection,

                    DraftInspectionID = draftInspection?.InspectionID,

                    CanContinueDraft = canContinueDraft,

                    HasMultipleDrafts = hasMultipleDrafts,

                    HasPendingReview = hasPendingReview,

                    CanReviewInspection = canReviewInspection,

                    PendingReviewInspectionID = pendingReviewInspection?.InspectionID,
                    
                });
        }


        // Calculate Dashboard Summary

        TotalEquipment = dashboardRecords.Count;

        InspectedToday = dashboardRecords.Count(record => record.HasValidInspection);

        NotInspected = TotalEquipment - InspectedToday;

        FailedInspections = dashboardRecords.Count(record => record.InspectionStatus == "Failed");

        SafetyDefects = dashboardRecords.Count(record => record.HasCriticalDefect);

        DraftInspections = dashboardRecords.Count(record => record.InspectionStatus == "Draft");

        CompliancePercentage = TotalEquipment == 0 ? 0 : Math.Round((double)InspectedToday / TotalEquipment * 100, 1);

        PendingReviewInspections = dashboardRecords.Count(r => r.HasPendingReview);

        // Apply Search Filters

        IEnumerable<InspectionDashboardRow> filteredRecords = dashboardRecords;

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim();

            filteredRecords = filteredRecords.Where(record =>

                    record.EquipmentNumber.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || record.EquipmentType.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || record.EquipmentModel.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || record.ProjectName.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || (record.InspectorName?.Contains(search, StringComparison.OrdinalIgnoreCase)?? false));
        }

        // Project Filter

        if (ProjectFilter.HasValue)
        {
            if (ProjectFilter.Value == 0)
            {
                filteredRecords = filteredRecords.Where(record => record.ProjectID == null && !record.HasAssignmentConflict);
            }
            else
            {
                filteredRecords = filteredRecords.Where(record => record.ProjectID == ProjectFilter.Value && !record.HasAssignmentConflict);
            }
        }

        // Crew Filter

        if (!string.IsNullOrWhiteSpace(CrewFilter)

            && CrewFilter != "All")
        {
            filteredRecords = filteredRecords.Where(record => string.Equals(record.CrewType, CrewFilter, StringComparison.OrdinalIgnoreCase));
        }


        // Inspection Status Filter

        if (!string.IsNullOrWhiteSpace(StatusFilter) && StatusFilter != "All")
        {
            if (StatusFilter == "Missing")
            {
                filteredRecords = filteredRecords.Where(record => !record.HasValidInspection);
            }
            else
            {
                filteredRecords = filteredRecords.Where(record => string.Equals(record.InspectionStatus, StatusFilter, StringComparison.OrdinalIgnoreCase));
            }
        }
        
        if (!string.IsNullOrWhiteSpace(StatusFilter))
        {
            if (StatusFilter == "Pending Review")
            {
                filteredRecords = filteredRecords.Where(r => r.HasPendingReview).ToList();
            }
            else
            {
                filteredRecords = filteredRecords.Where(r => r.InspectionStatus == StatusFilter).ToList();
            }
        }
        // Validate Page Size

        if (PageSize != 25 && PageSize != 50 && PageSize != 100)
        {
            PageSize = 25;
        }


        // Sort Equipment Records

        var sortedRecords = filteredRecords.OrderBy(record => record.HasAssignmentConflict ? -1 : record.InspectionStatus 
            switch
                {
                    "Safety Defect" => 0,
                    "Failed" => 1,
                    "Not Inspected" => 2,
                    "Draft" => 3,
                    "Inspected" => 4,
                    _ => 5
                })
                .ThenBy(record => record.EquipmentNumber).ThenBy(record => record.EquipmentID).ToList();

        // Calculate Pagination

        MatchingEquipment = sortedRecords.Count;

        TotalPages = (int)Math.Ceiling(MatchingEquipment / (double)PageSize);

        PageNumber = Math.Clamp(PageNumber, 1, Math.Max(1, TotalPages));

        InspectionList = sortedRecords.Skip((PageNumber - 1) * PageSize).Take(PageSize).ToList();

        FirstDisplayedRecord = MatchingEquipment == 0 ? 0 : (PageNumber - 1) * PageSize + 1;

        LastDisplayedRecord = Math.Min(PageNumber * PageSize, MatchingEquipment);
    }
    public DateTime ConvertToCentralTime(DateTime utcDate)
    {
        TimeZoneInfo centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        DateTime utcTimestamp = DateTime.SpecifyKind(utcDate, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utcTimestamp, centralTimeZone);
    }
}
