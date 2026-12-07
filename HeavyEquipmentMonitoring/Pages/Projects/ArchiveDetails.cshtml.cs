using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;

namespace HeavyEquipmentMonitoring.Pages.Projects;

[Authorize]
public class ArchiveDetailsModel : PageModel
{
    private readonly ApplicationDbContext _context;

    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

    public ArchiveDetailsModel( ApplicationDbContext context)
    {
        _context = context;
    }

    public Project Project {get; private set;} = new();
    public List<OwnedEquipmentHistoryRow> OwnedEquipmentList {get; private set;} = new();
    public List<HeavyRentalHistoryRow> HeavyRentalList {get; private set;} = new();
    public List<SmallRentalHistoryRow> SmallRentalList {get; private set;} = new();
    public int OwnedEquipmentCount => OwnedEquipmentList.Select(e => e.EquipmentID).Distinct().Count();
    public int HeavyRentalCount => HeavyRentalList.Where(r => r.RentalEquipmentID > 0).Select(r => r.RentalEquipmentID).Distinct().Count();
    public int SmallRentalCount => SmallRentalList.Select(r => r.SmallRentalID).Distinct().Count();
    public bool HasAssignmentConflict {get; private set;}
    public bool HasRentalHistoryConflict {get; private set;}
    public bool HasInvalidProjectDates => Project.StartDate == default || !Project.EndDate.HasValue || Project.EndDate.Value == default || Project.EndDate.Value.Date < Project.StartDate.Date;

    // PROJECT ANALYTICS
    public double TotalProjectEngineHours {get; private set;}
    public List<string> TopEquipmentLabels {get; private set;} = new();
    public List<double> TopEquipmentHours {get; private set;} = new();
    public List<string> CrewLabels {get; private set;} = new();
    public List<double> CrewEngineHours {get; private set;} = new();

    // PAGE LOAD

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var project = await _context.Project.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectID == id);

        if (project == null)
        {
            return NotFound();
        }

        // Archive Details only accepts
        // completed projects.

        if (project.ProjectStatus != "Completed")
        {
            return RedirectToPage("./Details", new { id });
        }

        Project = project;

        await LoadHistoricalEquipmentAsync(id);

        await LoadSmallRentalHistoryAsync(id);

        await LoadEquipmentAnalyticsAsync(id);

        await LoadCrewAnalyticsAsync(id);

        await CheckAssignmentConflictsAsync(id);

        return Page();
    }

    // HISTORICAL HEAVY EQUIPMENT

    private async Task LoadHistoricalEquipmentAsync(int projectID)
    {

        var assignments = await (

            from assignment in _context.ProjectEquipment.AsNoTracking()

            join equipment in  _context.Equipment.AsNoTracking()

                on assignment.EquipmentID
                equals equipment.EquipmentID

            where assignment.ProjectID == projectID

            orderby assignment.CrewType, equipment.EquipmentNumber, assignment.AssignedDate

            select new
            {
                assignment.ProjEquipID,

                assignment.EquipmentID,

                EquipmentNumber = equipment.EquipmentNumber.ToString(),

                equipment.EquipmentType,

                equipment.EquipmentModel,

                equipment.OwnershipType,

                equipment.IsSold,

                equipment.IsOutOfService,

                assignment.CrewType,

                assignment.AssignedDate,

                assignment.RemovedDate
            }

        ).ToListAsync();

        // Retrieve recorded engine seconds
        // for each historical assignment.

        var assignmentUsage = await (

            from telemetry in
                _context.EquipmentTelemetry.AsNoTracking()

            join assignment in
                _context.ProjectEquipment.AsNoTracking()

                on telemetry.ProjEquipID
                equals (int?)assignment.ProjEquipID

            where assignment.ProjectID == projectID

                && telemetry.EquipmentID
                    == assignment.EquipmentID

                && telemetry.EngineOnSeconds > 0

            group telemetry by assignment.ProjEquipID

            into usageGroup

            select new
            {
                ProjEquipID = usageGroup.Key,

                TotalEngineSeconds = usageGroup.Sum(t => t.EngineOnSeconds)
            }

        ).ToDictionaryAsync(u => u.ProjEquipID, u => u.TotalEngineSeconds);

        // Retrieve rental agreements that overlap
        // historical project assignments.

        var rentalMatches = await (

            from assignment in _context.ProjectEquipment.AsNoTracking()

            join rental in _context.RentalEquipment.AsNoTracking()

                on assignment.EquipmentID
                equals rental.EquipmentID

            where assignment.ProjectID == projectID

                && ( rental.EndDate == null || assignment.AssignedDate  < rental.EndDate.Value)

                && (assignment.RemovedDate == null || assignment.RemovedDate.Value > rental.StartDate)

            select new
            {
                assignment.ProjEquipID,
                Rental = rental
            }

        ).ToListAsync();

        var rentalLookup = rentalMatches.ToLookup(r => r.ProjEquipID);

        // Separate owned equipment from rental equipment while preserving each assignment.

        foreach (var assignment in assignments)
        {
            long engineSeconds = assignmentUsage.TryGetValue( assignment.ProjEquipID, out long seconds) ? seconds : 0;

            double assignmentEngineHours = engineSeconds / 3600.0;

            var matchingRentals = rentalLookup[ assignment.ProjEquipID].ToList();

            if (matchingRentals.Count > 1)
            {
                HasRentalHistoryConflict = true;
            }

            // Historical heavy rental assignment.

            if (matchingRentals.Count > 0)
            {
                foreach (var match in matchingRentals)
                {
                    var rental = match.Rental;

                    bool assignmentWithinRental = assignment.AssignedDate >= rental.StartDate
                        && (!rental.EndDate.HasValue || ( assignment.RemovedDate.HasValue && assignment.RemovedDate.Value <= rental.EndDate.Value));

                    bool hasConflict = matchingRentals.Count != 1|| !assignmentWithinRental || !string.Equals(assignment.OwnershipType, "Rental", StringComparison.OrdinalIgnoreCase);

                    if (hasConflict)
                    {
                        HasRentalHistoryConflict = true;
                    }

                    HeavyRentalList.Add(new HeavyRentalHistoryRow
                        {
                            ProjEquipID = assignment.ProjEquipID,

                            EquipmentID = assignment.EquipmentID,

                            RentalEquipmentID = rental.RentalEquipmentID,

                            EquipmentNumber = assignment.EquipmentNumber,

                            EquipmentType = assignment.EquipmentType,

                            EquipmentModel = assignment.EquipmentModel,

                            RentalCompany = rental.RentalCompany,

                            RentalAgreementNumber = rental.RentalAgreementNumber,

                            CrewType = assignment.CrewType,

                            AssignedDate = assignment.AssignedDate,

                            RemovedDate = assignment.RemovedDate,

                            RentalStartDate = rental.StartDate,

                            RentalEndDate = rental.EndDate,

                            RentalStatus = rental.EndDate.HasValue ? "Returned" : "Active",

                            ProjectEngineHours = hasConflict ? null : assignmentEngineHours,

                            HasRentalConflict = hasConflict
                        });
                }

                continue;
            }

            if (!string.Equals(assignment.OwnershipType, "Owned", StringComparison.OrdinalIgnoreCase))
            {
                HasRentalHistoryConflict = true;

                HeavyRentalList.Add(new HeavyRentalHistoryRow
                    {
                        ProjEquipID = assignment.ProjEquipID,

                        EquipmentID = assignment.EquipmentID,

                        RentalEquipmentID = 0,

                        EquipmentNumber = assignment.EquipmentNumber,

                        EquipmentType = assignment.EquipmentType,

                        EquipmentModel = assignment.EquipmentModel,

                        RentalCompany = "Unknown",

                        CrewType = assignment.CrewType,

                        AssignedDate = assignment.AssignedDate,

                        RemovedDate = assignment.RemovedDate,

                        RentalStatus = "Unknown",

                        ProjectEngineHours = assignmentEngineHours,

                        HasRentalConflict = true
                    });

                continue;
            }

            // Historical company-owned equipment.

            OwnedEquipmentList.Add(new OwnedEquipmentHistoryRow
                {
                    ProjEquipID = assignment.ProjEquipID,

                    EquipmentID = assignment.EquipmentID,

                    EquipmentNumber = assignment.EquipmentNumber,

                    EquipmentType = assignment.EquipmentType,

                    EquipmentModel = assignment.EquipmentModel,

                    CrewType = assignment.CrewType,

                    AssignedDate = assignment.AssignedDate,

                    RemovedDate = assignment.RemovedDate,

                    ProjectEngineHours = assignmentEngineHours,

                    CurrentEquipmentStatus = assignment.IsSold ? "Sold" : assignment.IsOutOfService  ? "Out of Service" : "Company Owned"
                });
        }
    }

    // SMALL RENTAL HISTORY 

    private async Task LoadSmallRentalHistoryAsync(int projectID)
    {
        SmallRentalList = await (

            from assignment in  _context.SmallRentalAssignment.AsNoTracking()

            join rental in  _context.SmallRental.AsNoTracking()

                on assignment.SmallRentalID
                equals rental.SmallRentalID

            where assignment.ProjectID == projectID

            orderby assignment.CrewType,  rental.RentalNumber, assignment.AssignedDate

            select new SmallRentalHistoryRow
            {
                SmallRentalAssignmentID = assignment.SmallRentalAssignmentID,

                SmallRentalID = rental.SmallRentalID,

                RentalNumber = rental.RentalNumber,

                EquipmentType = rental.EquipmentType,

                EquipmentModel = rental.EquipmentModel,

                SerialNumber = rental.SerialNumber,

                RentalCompany = rental.RentalCompany,

                RentalAgreementNumber = rental.RentalAgreementNumber,

                CrewType = assignment.CrewType,

                AssignedDate = assignment.AssignedDate,

                RemovedDate = assignment.RemovedDate,

                RentalStartDate = rental.StartDate,

                RentalEndDate = rental.EndDate,

                RentalStatus = rental.EndDate.HasValue ? "Returned" : "Active"
            }

        ).ToListAsync();
    }

    // MOST USED EQUIPMENT ANALYTICS

    private async Task LoadEquipmentAnalyticsAsync(int projectID)
    {
        var equipmentUsage = await (

            from telemetry in  _context.EquipmentTelemetry.AsNoTracking()

            join assignment in _context.ProjectEquipment.AsNoTracking()

                on telemetry.ProjEquipID
                equals (int?)assignment.ProjEquipID

            join equipment in  _context.Equipment.AsNoTracking()

                on telemetry.EquipmentID
                equals equipment.EquipmentID

            where assignment.ProjectID == projectID && telemetry.EquipmentID  == assignment.EquipmentID && telemetry.EngineOnSeconds > 0

            group telemetry by new
            {
                equipment.EquipmentID,
                equipment.EquipmentNumber
            }

            into equipmentGroup

            select new
            {
                equipmentGroup.Key.EquipmentID,

                equipmentGroup.Key.EquipmentNumber,

                TotalEngineSeconds = equipmentGroup.Sum(t => t.EngineOnSeconds)
            }

        ).ToListAsync();

        // Total recorded project engine hours.

        TotalProjectEngineHours = equipmentUsage.Sum(e => e.TotalEngineSeconds) / 3600.0;

        // Top five most-used machines.

        var topEquipment = equipmentUsage.OrderByDescending(e => e.TotalEngineSeconds).ThenBy(e => e.EquipmentID).Take(5).ToList();

        TopEquipmentLabels = topEquipment.Select(e => $"#{e.EquipmentNumber}").ToList();

        TopEquipmentHours = topEquipment.Select(e => e.TotalEngineSeconds / 3600.0).ToList();
    }

    // ENGINE HOURS BY CREW

    private async Task LoadCrewAnalyticsAsync( int projectID)
    {
        var crewUsage = await (

            from telemetry in _context.EquipmentTelemetry.AsNoTracking()

            join assignment in _context.ProjectEquipment.AsNoTracking()

                on telemetry.ProjEquipID
                equals (int?)assignment.ProjEquipID

            where assignment.ProjectID == projectID && telemetry.EquipmentID == assignment.EquipmentID && telemetry.EngineOnSeconds > 0
            group telemetry by assignment.CrewType

            into crewGroup

            select new
            {
                CrewType = crewGroup.Key,

                TotalEngineSeconds = crewGroup.Sum(t => t.EngineOnSeconds)
            }

        ).ToListAsync();

        CrewLabels = new List<string>
        {
            "DIRT",
            "ASPHALT",
            "CONCRETE",
            "UTILITIES"
        };

        foreach (var crew in crewUsage)
        {
            string crewName = string.IsNullOrWhiteSpace(crew.CrewType)  ? "UNKNOWN" : crew.CrewType.Trim().ToUpperInvariant();

            if (!CrewLabels.Contains(crewName))
            {
                CrewLabels.Add(crewName);
            }
        }

        CrewEngineHours = CrewLabels

            .Select(crew => crewUsage
                .Where(c => (string.IsNullOrWhiteSpace(c.CrewType) ? "UNKNOWN" : c.CrewType.Trim().ToUpperInvariant()) == crew)
                .Sum(c => c.TotalEngineSeconds) / 3600.0)
            .ToList();
    }

    // ASSIGNMENT INTEGRITY

    private async Task CheckAssignmentConflictsAsync(int projectID)
    {
        bool heavyConflict = await _context.ProjectEquipment.AsNoTracking().AnyAsync(a => a.ProjectID == projectID && (a.RemovedDate == null|| a.RemovedDate.Value < a.AssignedDate));

        bool smallConflict = await _context.SmallRentalAssignment.AsNoTracking().AnyAsync(a =>a.ProjectID == projectID && ( a.RemovedDate == null || a.RemovedDate.Value < a.AssignedDate));

        HasAssignmentConflict = heavyConflict || smallConflict;
    }

    // FORMAT PROJECT CALENDAR DATES

    public string FormatProjectDate(DateTime? value)
    {
        if (!value.HasValue || value.Value == default)
        {
            return "—";
        }

        return value.Value.ToString("MM/dd/yyyy");
    }

    // FORMAT PROJECT DURATION

    public string FormatProjectDuration()
    {
        if (HasInvalidProjectDates)
        {
            return "Invalid Dates";
        }

        int days = (Project.EndDate!.Value.Date - Project.StartDate.Date).Days;

        return days == 1 ? "1 Day" : $"{days:N0} Days";
    }

    // FORMAT CENTRAL TIME
    public string FormatDateTime(DateTime? value)
    {
        if (!value.HasValue || value.Value == default)
        {
            return "—";
        }

        DateTime utc = DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc(utc, CentralTimeZone);

        string abbreviation = CentralTimeZone.IsDaylightSavingTime( new DateTimeOffset(utc)) ? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }

    // FORMAT ASSIGNMENT DURATION
    public string FormatAssignmentDuration(DateTime assignedDate, DateTime? removedDate)
    {
        if (!removedDate.HasValue)
        {
            return "Assignment Conflict";
        }

        if (assignedDate == default || removedDate.Value == default || removedDate.Value < assignedDate)
        {
            return "Invalid Dates";
        }

        TimeSpan duration = removedDate.Value - assignedDate;

        return $"{duration.Days}d " +
               $"{duration.Hours}h " +
               $"{duration.Minutes}m " +
               $"{duration.Seconds}s";
    }

    // FORMAT ENGINE HOURS

    public string FormatEngineHours(double? hours)
    {
        if (!hours.HasValue|| !double.IsFinite(hours.Value) || hours.Value < 0)
        {
            return "—";
        }

        return hours.Value.ToString("N2");
    }

    // COMPANY-OWNED EQUIPMENT HISTORY ROW

    public class OwnedEquipmentHistoryRow
    {
        public int ProjEquipID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string CrewType {get; set;} = string.Empty;
        public DateTime AssignedDate {get; set;}
        public DateTime? RemovedDate {get; set;}
        public double ProjectEngineHours {get; set;}
        public string CurrentEquipmentStatus {get; set;} = string.Empty;
    }

    // HEAVY RENTAL HISTORY ROW
    public class HeavyRentalHistoryRow
    {
        public int ProjEquipID {get; set;}
        public int EquipmentID {get; set;}
        public int RentalEquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string RentalCompany {get; set;} = string.Empty;
        public string? RentalAgreementNumber {get; set;}
        public string CrewType {get; set;} = string.Empty;
        public DateTime AssignedDate {get; set;}
        public DateTime? RemovedDate {get; set;}
        public DateTime? RentalStartDate {get; set;}
        public DateTime? RentalEndDate {get; set;}
        public string RentalStatus {get; set;} = string.Empty;
        public double? ProjectEngineHours {get; set;}
        public bool HasRentalConflict {get; set;}
    }

    // SMALL RENTAL HISTORY ROW

    public class SmallRentalHistoryRow
    {
        public int SmallRentalAssignmentID {get; set;}
        public int SmallRentalID {get; set;}
        public string RentalNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string? EquipmentModel {get; set;}
        public string? SerialNumber {get; set;}
        public string RentalCompany {get; set;} = string.Empty;
        public string? RentalAgreementNumber {get; set;}
        public string CrewType {get; set;}  = string.Empty;
        public DateTime AssignedDate {get; set;}
        public DateTime? RemovedDate {get; set;}
        public DateTime RentalStartDate {get; set;}
        public DateTime? RentalEndDate {get; set;}
        public string RentalStatus {get; set;} = string.Empty;
    }
}
