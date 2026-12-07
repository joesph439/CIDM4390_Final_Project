using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Authorization;

namespace HeavyEquipmentMonitoring.Pages.Projects;

[Authorize]
public class DetailsModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    
    // Most Used Equipment Chart
    public List<string> TopEquipmentLabels {get; set;} = new();
    public List<double> TopEquipmentHours {get; set;} = new();
    public double TotalProjectEngineHours {get; set;}

    // Engine Hours by Crew Chart
    public List<string> CrewLabels {get; set;} = new();
    public List<double> CrewEngineHours {get; set;} = new();
    public DetailsModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public Project Project {get; set;} = new();
    public List<ProjectEquipmentRow> EquipmentList {get; set;} = new();

    // Small Rental Equipment
    public List<SmallRentalRow> SmallRentalList {get; set;} = new();
    public int AssignedSmallRentals{get; set;}
    public bool CanManageSmallRentals {get; private set;}

    // Project summary counts

    public int AssignedEquipment {get; set;}
    public int RunningEquipment {get; set;}
    public int IdleEquipment {get; set;}
    public int MaintenanceEquipment {get; set;}
    public int OffEquipment {get; set;}

    // Equipment table structure

    public class ProjectEquipmentRow
    {
        public int ProjEquipID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string CrewType {get; set;} = string.Empty;
        public double TotalEngineHours {get; set;}
        public string EngineStatus {get; set;} = string.Empty;
        public DateTime AssignedDate {get; set;}
    }
    // Small Rental Equipment table structure

    public class SmallRentalRow
    {
    public int SmallRentalAssignmentID { get; set; }
    public int SmallRentalID {get; set;}
    public string RentalNumber {get; set;} = string.Empty;
    public string EquipmentType {get; set;} = string.Empty;
    public string? EquipmentModel {get; set;}
    public string? SerialNumber {get; set;}
    public string RentalCompany {get; set;} = string.Empty;
    public string CrewType {get; set;} = string.Empty;
    public DateTime AssignedDate {get; set;}
    public DateTime RentalStartDate {get; set;}
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        // Retrieve selected project

        var project = await _context.Project.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectID == id);

        if (project == null)
        {
            return NotFound();
        }

        // Completed projects use the historical dashboard.

        if (project.ProjectStatus == "Completed")
        {
            return RedirectToPage("./ArchiveDetails", new { id = project.ProjectID });
        }

        Project = project;

        // Small Rental management permissions

        CanManageSmallRentals = Project.ProjectStatus == "Active"&& (User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff"));

        // Retrieve equipment currently assigned

        EquipmentList = await
            (from pe in _context.ProjectEquipment.AsNoTracking()

             join e in _context.Equipment.AsNoTracking()

             on pe.EquipmentID equals e.EquipmentID

             where pe.ProjectID == id
                   && pe.RemovedDate == null
                   && !e.IsSold
                   && !e.IsOutOfService
                   && !e.IsReturnedRental

             orderby pe.CrewType, e.EquipmentNumber

             select new ProjectEquipmentRow
             {
                 ProjEquipID = pe.ProjEquipID,

                 EquipmentID = e.EquipmentID,

                 EquipmentNumber = e.EquipmentNumber.ToString(),

                 EquipmentType = e.EquipmentType,

                 EquipmentModel = e.EquipmentModel,

                 CrewType = pe.CrewType,

                 TotalEngineHours = (double)e.TotalEngineHours,

                 EngineStatus = e.EngineStatus,

                 AssignedDate = pe.AssignedDate

             }).ToListAsync();

        // Calculate project equipment summary

        AssignedEquipment = EquipmentList.Count;
        RunningEquipment = EquipmentList.Count(e => e.EngineStatus == "Running");
        IdleEquipment = EquipmentList.Count(e => e.EngineStatus == "Idle");
        MaintenanceEquipment = EquipmentList.Count(e => e.EngineStatus == "Maintenance");
        OffEquipment = EquipmentList.Count(e => e.EngineStatus == "Off");

        await LoadSmallRentalsAsync(Project.ProjectID);
        await LoadEquipmentAnalyticsAsync(Project.ProjectID);
        await LoadCrewAnalyticsAsync(Project.ProjectID);

        return Page();
    }


    private async Task LoadSmallRentalsAsync(int projectID)
    {
        SmallRentalList = await
        (
            from assignment in _context.SmallRentalAssignment.AsNoTracking()

            join rental in _context.SmallRental.AsNoTracking()

                on assignment.SmallRentalID equals rental.SmallRentalID

            where assignment.ProjectID == projectID && assignment.RemovedDate == null && rental.EndDate == null

            orderby assignment.CrewType, rental.RentalNumber

            select new SmallRentalRow
            {
                SmallRentalAssignmentID = assignment.SmallRentalAssignmentID,

                SmallRentalID = rental.SmallRentalID,

                RentalNumber = rental.RentalNumber,

                EquipmentType = rental.EquipmentType,

                EquipmentModel = rental.EquipmentModel,

                SerialNumber = rental.SerialNumber,

                RentalCompany = rental.RentalCompany,

                CrewType = assignment.CrewType,

                AssignedDate = assignment.AssignedDate,

                RentalStartDate = rental.StartDate
            }

        ).ToListAsync();

        AssignedSmallRentals = SmallRentalList.Count;
    }


    private async Task LoadEquipmentAnalyticsAsync(int projectID)
    {
        var equipmentUsage = await (
            from telemetry in _context.EquipmentTelemetry.AsNoTracking()

            join assignment in _context.ProjectEquipment.AsNoTracking()
                on telemetry.ProjEquipID equals (int?)assignment.ProjEquipID

            join equipment in _context.Equipment.AsNoTracking()
                on telemetry.EquipmentID equals equipment.EquipmentID

            where assignment.ProjectID == projectID && telemetry.EngineOnSeconds > 0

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

        // Calculate total project engine hours

        TotalProjectEngineHours = equipmentUsage.Sum(e => e.TotalEngineSeconds) / 3600.0;

        // Select the five most-used equipment units

        var topEquipment = equipmentUsage.OrderByDescending(e => e.TotalEngineSeconds)
        .ThenBy(e => e.EquipmentID)
        .Take(5)
        .ToList();

        // Generate chart labels

        TopEquipmentLabels = topEquipment.Select(e => $"#{e.EquipmentNumber}").ToList();

        // Generate chart values

        TopEquipmentHours = topEquipment.Select(e => e.TotalEngineSeconds / 3600.0).ToList();
    }


    private async Task LoadCrewAnalyticsAsync(int projectID)
    {
        var crewUsage = await (
            from telemetry in _context.EquipmentTelemetry.AsNoTracking()

            join assignment in _context.ProjectEquipment.AsNoTracking()
                on telemetry.ProjEquipID equals (int?)assignment.ProjEquipID

            where assignment.ProjectID == projectID && telemetry.EngineOnSeconds > 0

            group telemetry by assignment.CrewType
            into crewGroup

            select new
            {
            CrewType = crewGroup.Key,
            TotalEngineSeconds = crewGroup.Sum(t => t.EngineOnSeconds)
            }
        ).ToListAsync();

        // Define all crew types

        CrewLabels = new List<string>
        {
            "DIRT",
            "ASPHALT",
            "CONCRETE",
            "UTILITIES"
        };

        // Calculate engine hours for each crew

        CrewEngineHours = CrewLabels.Select(crew => crewUsage
                .Where(c => c.CrewType == crew)
                .Sum(c => c.TotalEngineSeconds) / 3600.0)
            .ToList();
    }

    // Format UTC timestamps as Central Time

    public string FormatDateTime(DateTime? value)
    {
        if (!value.HasValue)
        {
            return "—";
        }

        DateTime utc = DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc(utc, CentralTimeZone);

        string abbreviation = CentralTimeZone.IsDaylightSavingTime(new DateTimeOffset(utc)) ? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }
}
