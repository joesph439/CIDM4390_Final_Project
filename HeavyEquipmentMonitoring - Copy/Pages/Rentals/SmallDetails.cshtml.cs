using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Rentals;

[Authorize]
public class SmallDetailsModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private readonly RentalStatusService _rentalStatusService;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    public SmallDetailsModel(ApplicationDbContext context, SimulationClock clock, RentalStatusService rentalStatusService)
    {
        _context = context;
        _clock = clock;
        _rentalStatusService = rentalStatusService;
    }

    public SmallRental RentalRecord {get; private set;} = null!;
    public string RentalStatus {get; private set;} = string.Empty;
    public bool IsActive {get; private set;}
    public bool CanManageRentals {get; private set;}

    // RENTAL DURATION

    public double DaysRented {get; private set;}
    public string FormattedDuration {get; private set;} = string.Empty;
    public bool HasInvalidRentalDates {get; private set;}

    // CURRENT PROJECT ASSIGNMENT

    public int? CurrentProjectID {get; private set;}
    public string CurrentProjectName {get; private set;} = "Unassigned";
    public string CurrentCrewType {get; private set;} = "—";
    public bool HasAssignmentConflict {get; private set;}

    // PROJECT ASSIGNMENT HISTORY

    public List<ProjectHistoryRow> ProjectHistory {get; private set;} = new();
    public string CreatedByName {get; private set;} = "Unknown User";
    public string ReturnedByName {get; private set;} = "—";

    // LOAD SMALL RENTAL DETAILS

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        // LOAD SMALL RENTAL RECORD

        var rental = await _context.SmallRental.AsNoTracking().FirstOrDefaultAsync(r => r.SmallRentalID == id);

        if (rental == null)
        {
            return NotFound();
        }

        RentalRecord = rental;

        // DETERMINE RENTAL STATUS

        RentalStatus = _rentalStatusService.GetRentalStatus(RentalRecord.EndDate);

        IsActive = _rentalStatusService.IsActive(RentalRecord.EndDate);

        // CHECK MANAGEMENT PERMISSIONS

        CanManageRentals = User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff");

        CalculateRentalDuration();

        await LoadProjectHistoryAsync();

        await LoadUserInformationAsync();

        return Page();
    }

    // CALCULATE RENTAL DURATION

    private void CalculateRentalDuration()
    {
        DateTime now = _clock.UtcNow;

        DateTime effectiveEndDate = RentalRecord.EndDate ?? now;

        if (RentalRecord.StartDate == default || effectiveEndDate < RentalRecord.StartDate || effectiveEndDate > now)
        {
            HasInvalidRentalDates = true;

            FormattedDuration = "Invalid rental dates";

            return;
        }

        TimeSpan duration = effectiveEndDate - RentalRecord.StartDate;

        DaysRented = duration.TotalDays;

        FormattedDuration =
            $"{duration.Days}d " +
            $"{duration.Hours}h " +
            $"{duration.Minutes}m " +
            $"{duration.Seconds}s";
    }

    // LOAD PROJECT ASSIGNMENT HISTORY

    private async Task LoadProjectHistoryAsync()
    {
        ProjectHistory = await (
            from assignment in _context.SmallRentalAssignment.AsNoTracking()
            join project in _context.Project.AsNoTracking()
                on assignment.ProjectID
                equals project.ProjectID
            where assignment.SmallRentalID == RentalRecord.SmallRentalID
            orderby assignment.AssignedDate descending
            select new ProjectHistoryRow
            {
                SmallRentalAssignmentID = assignment.SmallRentalAssignmentID,

                ProjectID = project.ProjectID,

                ProjectName = project.ProjectName,

                ProjectStatus = project.ProjectStatus,

                CrewType = assignment.CrewType,

                AssignedDate = assignment.AssignedDate,

                RemovedDate = assignment.RemovedDate,

                AssignedByUserID = assignment.AssignedByUserID,

                RemovedByUserID = assignment.RemovedByUserID
            }

        ).ToListAsync();

        // LOAD ASSIGNMENT USER INFORMATION

        var userIDs = ProjectHistory
            .SelectMany(p => new[]
            {p.AssignedByUserID, p.RemovedByUserID})
            .OfType<string>()
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        if (userIDs.Count > 0)
        {
            var users = await _context.Users.AsNoTracking().Where(u => userIDs.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName ?? "Unknown User");

            foreach (var assignment in ProjectHistory)
            {
                assignment.AssignedByName = users.TryGetValue(assignment.AssignedByUserID, out var assignedBy) ? assignedBy : "Unknown User";

                if (!string.IsNullOrWhiteSpace(
                    assignment.RemovedByUserID))
                {
                    assignment.RemovedByName = users.TryGetValue(assignment.RemovedByUserID, out var removedBy) ? removedBy : "Unknown User";
                }
            }
        }

        // CHECK CURRENT ASSIGNMENTS

        var currentAssignments = ProjectHistory.Where(p => p.RemovedDate == null).ToList();

        if (!IsActive)
        {
            CurrentProjectName = "Not Assigned";

            HasAssignmentConflict = currentAssignments.Count > 0;

            return;
        }

        // CHECK FOR MULTIPLE ACTIVE ASSIGNMENTS

        if (currentAssignments.Count > 1)
        {
            HasAssignmentConflict = true;

            CurrentProjectName = "Assignment Conflict";

            return;
        }

        // LOAD CURRENT PROJECT AND CREW

        if (currentAssignments.Count == 1)
        {
            var assignment = currentAssignments[0];

            CurrentProjectID = assignment.ProjectID;

            CurrentProjectName = assignment.ProjectName;

            CurrentCrewType = assignment.CrewType;
        }
    }

    // LOAD USER ACCOUNTABILITY INFORMATION

    private async Task LoadUserInformationAsync()
    {
        CreatedByName = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == RentalRecord.CreatedByUserID)
            .Select(u => u.UserName)
            .FirstOrDefaultAsync() ?? "Unknown User";

        if (!string.IsNullOrWhiteSpace( RentalRecord.ReturnedByUserID))
        {
            ReturnedByName = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == RentalRecord.ReturnedByUserID)
                .Select(u => u.UserName)
                .FirstOrDefaultAsync()
                ?? "Unknown User";
        }
    }

    // FORMAT UTC TIMESTAMP AS CENTRAL TIME

    public string FormatDateTime(DateTime? utcDate)
    {
        if (!utcDate.HasValue)
        {
            return "—";
        }

        DateTime utc = DateTime.SpecifyKind(utcDate.Value, DateTimeKind.Utc);

        DateTime centralTime = TimeZoneInfo.ConvertTimeFromUtc(utc, _centralTimeZone);

        string timeZoneLabel =  _centralTimeZone.IsDaylightSavingTime(utc) ? "CDT" : "CST";

        return centralTime.ToString("MM/dd/yyyy hh:mm:ss tt") + " " + timeZoneLabel;
    }

    // FORMAT RENTAL RATE

    public string FormatRentalRate()
    {
        if (!RentalRecord.RentalRate.HasValue)
        {
            return "Not specified";
        }

        return RentalRecord.RentalRate.Value.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("en-US"));
    }

    // PROJECT HISTORY ROW MODEL

    public class ProjectHistoryRow
    {
        public int SmallRentalAssignmentID {get; set;}
        public int ProjectID {get; set;}
        public string ProjectName {get; set;} = string.Empty;
        public string ProjectStatus {get; set;} = string.Empty;
        public string CrewType {get; set;} = string.Empty;
        public DateTime AssignedDate {get; set;}
        public DateTime? RemovedDate {get; set;}
        public string AssignedByUserID {get; set;} = string.Empty;
        public string? RemovedByUserID {get; set;}
        public string AssignedByName {get; set;} = "Unknown User";
        public string RemovedByName {get; set;} = "—";
    }
}
