using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages;

public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    public IndexModel(ApplicationDbContext context, SimulationClock simulationClock)
    {
        _context = context;
        _simulationClock = simulationClock;
    }

    // Fleet summary counts
    public int TotalEquipment {get; set;}
    public int ActiveProjects {get; set;}
    public int RunningEquipment {get; set;}
    public int IdleEquipment {get; set;}
    public int MaintenanceEquipment {get; set;}
    public int OffEquipment {get; set;}

    // Equipment assignment counts

    public int AssignedEquipment {get; set;}
    public int StandbyEquipment {get; set;}

    // Equipment by Project Table

    public List<EquipmentProjectRow> EquipmentList {get; set;} = new();
    public List<Project> ProjectList {get; set;} = new();
    public int MatchingEquipment {get; set;}

    // Dashboard Search and Filters

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public int? ProjectFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter {get; set;}

    // Project Engine Hours Chart

    [BindProperty(SupportsGet = true)]
    public int ChartDays {get; set;} = 7;
    public List<string> ChartLabels {get; set;} = new();
    public List<ProjectEngineHoursSeries> ProjectChartData{get; set;} = new();
    public double TotalProjectEngineHours {get; set;}
    public class ProjectEngineHoursSeries
    {
        public int ProjectID {get; set;}
        public string ProjectName {get; set;} = string.Empty;
        public List<double> EngineHours {get; set;} = new();
    }
    public class EquipmentProjectRow
    {
        public int EquipmentID {get; set;}
        public int ProjectID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string CrewType {get; set;} = string.Empty;
        public string ProjectName {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public double TotalEngineHours {get; set;}
        public string EngineStatus {get; set;} = string.Empty;
    }
    public async Task OnGetAsync()
    {
        // Retrieve available company equipment

        var equipmentList = await _context.Equipment.AsNoTracking().Where(e => !e.IsSold && !e.IsOutOfService).ToListAsync();

        // Calculate fleet summary counts

        TotalEquipment = equipmentList.Count;

        RunningEquipment = equipmentList.Count(e => e.EngineStatus == "Running");

        IdleEquipment = equipmentList.Count(e => e.EngineStatus == "Idle");

        MaintenanceEquipment = equipmentList.Count(e => e.EngineStatus == "Maintenance");

        OffEquipment = equipmentList.Count(e => e.EngineStatus == "Off");

        // Calculate active project count

        ActiveProjects = await _context.Project.AsNoTracking().CountAsync(p => p.ProjectStatus == "Active");

        // Retrieve current equipment assignments

        var assignedEquipmentIDs = await _context.ProjectEquipment
            .AsNoTracking()
            .Where(pe => pe.RemovedDate == null)
            .Select(pe => pe.EquipmentID)
            .Distinct()
            .ToListAsync();

        // Calculate assigned equipment

        AssignedEquipment = equipmentList.Count(e => assignedEquipmentIDs.Contains(e.EquipmentID));

        // Calculate standby equipment

        StandbyEquipment = TotalEquipment - AssignedEquipment;
        await LoadEquipmentByProjectAsync();
        await LoadProjectEngineHoursAsync();
    }

    private async Task LoadEquipmentByProjectAsync()
    {
        // Retrieve active projects for the filter
        ProjectList = await _context.Project.AsNoTracking().Where(p => p.ProjectStatus == "Active").OrderBy(p => p.ProjectName).ToListAsync();

        var equipmentQuery =
            from pe in _context.ProjectEquipment.AsNoTracking()

            join e in _context.Equipment.AsNoTracking()
                on pe.EquipmentID equals e.EquipmentID

            join p in _context.Project.AsNoTracking()
                on pe.ProjectID equals p.ProjectID

            where pe.RemovedDate == null
                && p.ProjectStatus == "Active"
                && !e.IsSold
                && !e.IsOutOfService

            select new EquipmentProjectRow
            {
                EquipmentID = e.EquipmentID,

                ProjectID = p.ProjectID,

                EquipmentNumber = e.EquipmentNumber.ToString(),

                CrewType = pe.CrewType,

                ProjectName = p.ProjectName,

                EquipmentType = e.EquipmentType,

                EquipmentModel = e.EquipmentModel,

                TotalEngineHours = (double)e.TotalEngineHours,

                EngineStatus = e.EngineStatus
            };

        // Apply search filter

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim().ToLower();

            equipmentQuery = equipmentQuery.Where(e =>
                e.EquipmentNumber.ToLower().Contains(search)
                || e.EquipmentType.ToLower().Contains(search)
                || e.EquipmentModel.ToLower().Contains(search)
                || e.CrewType.ToLower().Contains(search)
                || e.ProjectName.ToLower().Contains(search));
        }

        // Apply project filter

        if (ProjectFilter.HasValue)
        {
            equipmentQuery = equipmentQuery.Where(e => e.ProjectID == ProjectFilter.Value);
        }

        // Apply engine status filter

        if (!string.IsNullOrWhiteSpace(StatusFilter))
        {
            equipmentQuery = equipmentQuery.Where(e => e.EngineStatus == StatusFilter);
        }

        // Sort and retrieve matching equipment

        EquipmentList = await equipmentQuery
            .OrderBy(e => e.ProjectName)
            .ThenBy(e => e.CrewType)
            .ThenBy(e => e.EquipmentNumber)
            .ToListAsync();

        MatchingEquipment = EquipmentList.Count;
    }
    private async Task LoadProjectEngineHoursAsync()
    {
        // Validate selected chart period

        if (ChartDays != 7 &&
            ChartDays != 30 &&
            ChartDays != 90)
        {
            ChartDays = 7;
        }

        // Determine date range using simulation time

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        DateTime today = _simulationClock.LocalNow.Date;

        DateTime startDate = today.AddDays(-(ChartDays - 1));

        DateTime endDate = today.AddDays(1);

        DateTime startUtc = TimeZoneInfo.ConvertTimeToUtc(startDate, timeZone);

        DateTime endUtc = TimeZoneInfo.ConvertTimeToUtc(endDate, timeZone);

        // Generate chart date labels

        var dates = Enumerable.Range(0, ChartDays).Select(day => startDate.AddDays(day)).ToList();

        ChartLabels = dates
            .Select(date => date.ToString("MMM dd"))
            .ToList();

        // Retrieve project telemetry within selected period

        var telemetryRecords = await (
            from telemetry in _context.EquipmentTelemetry.AsNoTracking()

            join assignment in _context.ProjectEquipment.AsNoTracking()
                on telemetry.ProjEquipID equals (int?)assignment.ProjEquipID

            join project in _context.Project.AsNoTracking()
                on assignment.ProjectID equals project.ProjectID

            where telemetry.EndTime > startUtc
                && telemetry.StartTime < endUtc
                && telemetry.EngineOnSeconds > 0

            select new
            {
                project.ProjectID,
                project.ProjectName,
                telemetry.StartTime,
                telemetry.EndTime,
                telemetry.EngineOnSeconds
            }
        ).ToListAsync();

        // Group telemetry records by project

        var projectGroups = telemetryRecords.GroupBy(t => new
            {
                t.ProjectID,
                t.ProjectName
            })
            .OrderBy(g => g.Key.ProjectName);

        ProjectChartData.Clear();

        foreach (var projectGroup in projectGroups)
        {
            var series = new ProjectEngineHoursSeries
            {
                ProjectID = projectGroup.Key.ProjectID,
                ProjectName = projectGroup.Key.ProjectName
            };

            // Calculate engine hours for each calendar day

            foreach (var date in dates)
            {
                DateTime dayStartUtc =TimeZoneInfo.ConvertTimeToUtc(date, timeZone);

                DateTime dayEndUtc =TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1), timeZone);

                double dailySeconds = 0;

                foreach (var telemetry in projectGroup)
                {
                    DateTime overlapStart = telemetry.StartTime > dayStartUtc? telemetry.StartTime : dayStartUtc;

                    DateTime overlapEnd = telemetry.EndTime < dayEndUtc? telemetry.EndTime : dayEndUtc;

                    if (overlapEnd > overlapStart)
                    {
                        double intervalSeconds =(telemetry.EndTime - telemetry.StartTime).TotalSeconds;

                        if (intervalSeconds > 0)
                        {
                            double overlapSeconds = (overlapEnd - overlapStart).TotalSeconds;

                            dailySeconds += telemetry.EngineOnSeconds * (overlapSeconds / intervalSeconds);
                        }
                    }
                }

                series.EngineHours.Add(dailySeconds / 3600.0);
            }
            ProjectChartData.Add(series);
        }

        // Calculate total hours across all projects

        TotalProjectEngineHours = ProjectChartData.Sum(project => project.EngineHours.Sum());
    }
}
