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
public class HeavyDetailsModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    private readonly RentalStatusService _rentalStatusService;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

    public HeavyDetailsModel(ApplicationDbContext context, SimulationClock clock, RentalStatusService rentalStatusService)
    {
        _context = context;
        _clock = clock;
        _rentalStatusService = rentalStatusService;
    }

    // RENTAL AND EQUIPMENT RECORDS

    public RentalEquipment RentalRecord {get; private set;} = null!;

    public EquipmentEntity EquipmentRecord {get; private set;} = null!;

    // RENTAL STATUS

    public string RentalStatus {get; private set;} = string.Empty;
    public bool IsActive {get; private set;}
    public bool CanManageRentals {get; private set;}

    // RENTAL DURATION

    public double DaysRented {get; private set;}
    public string FormattedDuration {get; private set;} = string.Empty;
    public bool HasInvalidRentalDates {get; private set;}

    // ENGINE HOURS

    public double StartingEngineHours {get; private set;}
    public double? CurrentEngineHours {get; private set;}
    public double? ReturningEngineHours {get; private set;}
    public double? RentalHoursUsed {get; private set;}
    public bool HasInvalidEngineHours {get; private set;}

    // PROJECT ASSIGNMENT

    public int? CurrentProjectID {get; private set;}
    public string CurrentProjectName {get; private set;} = "Unassigned";
    public string CurrentCrewType {get; private set;} = "—";
    public bool HasAssignmentConflict {get; private set;}
    public List<ProjectHistoryRow> ProjectHistory {get; private set;} = new();

    // USER ACCOUNTABILITY

    public string CreatedByName {get; private set;} = "Unknown User";
    public string ReturnedByName {get; private set;} = "—";

    // LOAD HEAVY RENTAL DETAILS

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        // LOAD RENTAL RECORD

        var rental = await _context.RentalEquipment.AsNoTracking().FirstOrDefaultAsync(r => r.RentalEquipmentID == id);

        if (rental == null)
        {
            return NotFound();
        }

        RentalRecord = rental;

        // LOAD EQUIPMENT RECORD

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == rental.EquipmentID);

        if (equipment == null)
        {
            return NotFound();
        }

        EquipmentRecord = equipment;

        // DETERMINE RENTAL STATUS

        RentalStatus = _rentalStatusService.GetRentalStatus(RentalRecord.EndDate);

        IsActive = _rentalStatusService.IsActive(RentalRecord.EndDate);

        CanManageRentals = User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff");

        CalculateRentalDuration();

        CalculateEngineHours();

        await LoadProjectHistoryAsync();

        await LoadUserInformationAsync();

        return Page();
    }

    // CALCULATE RENTAL DURATION

    private void CalculateRentalDuration()
    {
        DateTime effectiveEndDate = RentalRecord.EndDate ?? _clock.UtcNow;

        if (RentalRecord.StartDate == default || effectiveEndDate < RentalRecord.StartDate)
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

    // CALCULATE RENTAL ENGINE HOURS

    private void CalculateEngineHours()
    {
        StartingEngineHours = RentalRecord.StartingEngineHours;

        ReturningEngineHours = RentalRecord.ReturningEngineHours;

        CurrentEngineHours = IsActive ? EquipmentRecord.TotalEngineHours : null;

        double? endingHours = IsActive ? CurrentEngineHours : ReturningEngineHours;

        if (!double.IsFinite(StartingEngineHours)
            || StartingEngineHours < 0
            || !endingHours.HasValue
            || !double.IsFinite(endingHours.Value)
            || endingHours.Value < StartingEngineHours)
        {
            HasInvalidEngineHours = true;

            RentalHoursUsed = null;
            return;
        }

        RentalHoursUsed = endingHours.Value - StartingEngineHours;
    }

    // LOAD PROJECT ASSIGNMENT HISTORY

    private async Task LoadProjectHistoryAsync()
    {
        DateTime rentalStart = RentalRecord.StartDate;

        DateTime rentalEnd = RentalRecord.EndDate ?? _clock.UtcNow;

        // ONLY INCLUDE ASSIGNMENTS THAT OVERLAP
        // THIS SPECIFIC RENTAL AGREEMENT

        ProjectHistory = await (
            from assignment in _context.ProjectEquipment.AsNoTracking()
            join project in _context.Project.AsNoTracking()
                on assignment.ProjectID
                equals project.ProjectID
            where assignment.EquipmentID == RentalRecord.EquipmentID
                && assignment.AssignedDate < rentalEnd
                && (assignment.RemovedDate == null || assignment.RemovedDate > rentalStart)
            orderby assignment.AssignedDate descending

            select new ProjectHistoryRow
            {
                ProjEquipID = assignment.ProjEquipID,

                ProjectID = project.ProjectID,

                ProjectName = project.ProjectName,

                ProjectStatus = project.ProjectStatus,

                CrewType = assignment.CrewType,

                AssignedDate = assignment.AssignedDate,

                RemovedDate = assignment.RemovedDate
            }
        ).ToListAsync();

        // RETURNED RENTALS HAVE NO CURRENT ASSIGNMENT

        if (!IsActive)
        {
            CurrentProjectName = "Not Assigned";

            return;
        }

        // CHECK CURRENT ASSIGNMENTS

        var currentAssignments = ProjectHistory.Where(p => p.RemovedDate == null).ToList();

        if (currentAssignments.Count > 1)
        {
            HasAssignmentConflict = true;

            CurrentProjectName = "Assignment Conflict";

            return;
        }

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
            .FirstOrDefaultAsync()
            ?? "Unknown User";

        if (!string.IsNullOrWhiteSpace(
            RentalRecord.ReturnedByUserID))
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

        string timeZoneLabel = _centralTimeZone.IsDaylightSavingTime(utc) ? "CDT" : "CST";

        return centralTime.ToString("MM/dd/yyyy hh:mm:ss tt") + " " + timeZoneLabel;
    }

    // FORMAT ENGINE HOURS TO TWO DECIMAL PLACES

    public string FormatEngineHours(double? hours)
    {
        return hours.HasValue ? hours.Value.ToString("N2") : "—";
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
        public int ProjEquipID {get; set;}
        public int ProjectID {get; set;}
        public string ProjectName {get; set;} = string.Empty;
        public string ProjectStatus {get; set;} = string.Empty;
        public string CrewType {get; set;} = string.Empty;
        public DateTime AssignedDate {get; set;}
        public DateTime? RemovedDate {get; set;}
    }
}
