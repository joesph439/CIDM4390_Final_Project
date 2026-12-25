using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly MaintenanceStatusService _maintenanceStatusService;
    private readonly MaintenanceExpenseService _maintenanceExpenseService;
    private readonly SimulationClock _simulationClock;
    public IndexModel(ApplicationDbContext context, MaintenanceStatusService maintenanceStatusService, MaintenanceExpenseService maintenanceExpenseService, SimulationClock simulationClock)
    {
        _context = context;
        _maintenanceStatusService = maintenanceStatusService;
        _maintenanceExpenseService = maintenanceExpenseService;
        _simulationClock = simulationClock;
    }

    // Dashboard Summary Cards

    public int TotalRecords {get; set;}
    public int ScheduledMaintenance {get; set;}
    public int UpcomingMaintenance {get; set;}
    public int OverdueMaintenance {get; set;}
    public int InProgressMaintenance {get; set;}
    public int CompletedMaintenance {get; set;}
    public int CancelledMaintenance {get; set;}
    public decimal TotalMaintenanceCost {get; set;}
    public decimal MonthlyMaintenanceCost {get; set;}
    public string CurrentExpenseMonth {get; set;} = string.Empty;

    // Search and Filters

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? TypeFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter {get; set;}

    // Maintenance Records

    public List<MaintenanceRow> MaintenanceList {get; set;} = new();
    public int MatchingRecords { get; set; }

    // Maintenance Status Chart

    public List<string> MaintenanceStatusLabels {get; set;} = new();
    public List<int> MaintenanceStatusCounts  {get; set;} = new();

    // Maintenance Type Chart
    public List<string> MaintenanceTypeLabels {get; set;} = new();
    public List<int> MaintenanceTypeCounts {get; set;} = new();


    // Maintenance Cost Chart
    public List<string> MaintenanceCostLabels  {get; set;} = new();
    public List<decimal> MaintenanceCostValues {get; set;} = new();
    public class MaintenanceRow
    {
        public int MaintenanceID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string MaintenanceType {get; set;} = string.Empty;
        public string ServiceType {get; set;} = string.Empty;
        public string Priority {get; set;} = string.Empty;
        public double CurrentEngineHours {get; set;}
        public double? DueEngineHours {get; set;}
        public double? RemainingHours {get; set;}
        public string Status {get; set;} = string.Empty;
        public string DisplayStatus {get; set;} = string.Empty;
        public DateTime CreatedAt {get; set;}
        public DateTime? ServiceDate {get; set;}
        public decimal? ServiceCost {get; set;}
        public bool IsArchived {get; set;}
    }

    // Load Maintenance Dashboard

    public async Task OnGetAsync()
    {
        await LoadMaintenanceRecordsAsync();
        await LoadMonthlyExpensesAsync();
    }
    private async Task LoadMaintenanceRecordsAsync()
    {
        // Retrieve maintenance and equipment information

        var records = await (
            from maintenance in _context.Maintenance.AsNoTracking()

            join equipment in _context.Equipment.AsNoTracking()

                on maintenance.EquipmentID
                equals equipment.EquipmentID

            select new
            {
                Maintenance = maintenance,
                Equipment = equipment
            }

        ).ToListAsync();

        // Calculate maintenance display information

        var allRecords = records.Select(record =>
        {
            var maintenance = record.Maintenance;

            var equipment = record.Equipment;

            double currentHours = equipment.TotalEngineHours;

            return new MaintenanceRow
            {
                MaintenanceID = maintenance.MaintenanceID,

                EquipmentID = equipment.EquipmentID,

                EquipmentNumber = equipment.EquipmentNumber.ToString(),

                EquipmentType = equipment.EquipmentType,

                EquipmentModel = equipment.EquipmentModel,

                MaintenanceType = maintenance.MaintenanceType,

                ServiceType = maintenance.ServiceType,

                Priority = maintenance.Priority,

                CurrentEngineHours = currentHours,

                DueEngineHours = maintenance.DueEngineHours,

                RemainingHours =
                    maintenance.Status == "Completed" ||
                    maintenance.Status == "Cancelled" ? null
                    : _maintenanceStatusService.GetRemainingHours( maintenance, currentHours),

                Status = maintenance.Status,

                DisplayStatus = _maintenanceStatusService.GetDisplayStatus(maintenance, currentHours),

                CreatedAt = maintenance.CreatedAt,

                ServiceDate = maintenance.ServiceDate,

                ServiceCost = maintenance.ServiceCost,

                IsArchived = equipment.IsSold || equipment.IsOutOfService
            };
        }).ToList();

        // Include historical records for archived equipment

        var dashboardRecords = allRecords
            .Where(record =>
                !record.IsArchived ||
                record.Status == "Completed" ||
                record.Status == "Cancelled")
            .ToList();

        // Calculate summary statistics

        TotalRecords = dashboardRecords.Count;

        ScheduledMaintenance = dashboardRecords.Count(record => record.DisplayStatus == "Scheduled");

        UpcomingMaintenance = dashboardRecords.Count(record => record.DisplayStatus == "Upcoming");

        OverdueMaintenance = dashboardRecords.Count(record => record.DisplayStatus == "Overdue");

        InProgressMaintenance = dashboardRecords.Count(record => record.DisplayStatus == "In Progress");

        CompletedMaintenance = dashboardRecords.Count(record => record.DisplayStatus == "Completed");

        CancelledMaintenance = dashboardRecords.Count(record => record.DisplayStatus == "Cancelled");

        TotalMaintenanceCost = dashboardRecords.Where(record => record.Status == "Completed").Sum(record => record.ServiceCost ?? 0m);

        IEnumerable<MaintenanceRow> filteredRecords = dashboardRecords;

        // Load Maintenance Dashboard Analytics

        LoadMaintenanceAnalytics(dashboardRecords.ToList());

        // Search Filter

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim();

            filteredRecords = filteredRecords.Where(record =>

                    record.EquipmentNumber.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || record.EquipmentType.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || record.EquipmentModel.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || record.ServiceType.Contains(search, StringComparison.OrdinalIgnoreCase)

                    || record.MaintenanceType.Contains(search, StringComparison.OrdinalIgnoreCase)
            );
        }

        // Maintenance Type Filter

        if (!string.IsNullOrWhiteSpace(TypeFilter))
        {
            filteredRecords = filteredRecords.Where(record => record.MaintenanceType.Equals(TypeFilter, StringComparison.OrdinalIgnoreCase));
        }

        // Maintenance Status Filter

        if (!string.IsNullOrWhiteSpace(StatusFilter))
        {
            filteredRecords = filteredRecords.Where(record => record.DisplayStatus.Equals(StatusFilter, StringComparison.OrdinalIgnoreCase));
        }

        // Sort records by maintenance urgency

        MaintenanceList = filteredRecords

            .OrderBy(record => record.DisplayStatus switch
            {
                "Overdue" => 0,
                "In Progress" => 1,
                "Upcoming" => 2,
                "Scheduled" => 3,
                "Completed" => 4,
                "Cancelled" => 5,
                _ => 6
            })

            .ThenBy(record => record.RemainingHours ?? double.MaxValue)

            .ThenByDescending(record => record.CreatedAt)
            
            .ToList();

        MatchingRecords = MaintenanceList.Count;
    }
    private void LoadMaintenanceAnalytics(List<MaintenanceRow> records)
    {
        MaintenanceStatusLabels = new List<string>
        {
            "Scheduled",
            "Upcoming",
            "Overdue",
            "In Progress",
            "Completed",
            "Cancelled"
        };

        MaintenanceStatusCounts = MaintenanceStatusLabels.Select(status => records.Count(record => record.DisplayStatus == status)).ToList();

        MaintenanceTypeLabels = new List<string>
        {
            "Preventive",
            "Corrective",
            "Inspection"
        };

        MaintenanceTypeCounts = MaintenanceTypeLabels.Select(type => records.Count(record => record.MaintenanceType == type)).ToList();

        var equipmentCosts = records

        .Where(record => record.Status == "Completed" && record.ServiceCost.HasValue)

        .GroupBy(record => new {record.EquipmentID, record.EquipmentNumber})

        .Select(group => new
        {
            EquipmentNumber = group.Key.EquipmentNumber,

            TotalCost = group.Sum(record => record.ServiceCost ?? 0m)
        })

        .Where(record => record.TotalCost > 0)

        .OrderByDescending(record => record.TotalCost)

        .ThenBy(record => record.EquipmentNumber).Take(5).ToList();

        MaintenanceCostLabels = equipmentCosts.Select(record =>"#" + record.EquipmentNumber).ToList();

        MaintenanceCostValues = equipmentCosts.Select(record => record.TotalCost).ToList();
    }
    private async Task LoadMonthlyExpensesAsync()
    {
    DateTime currentDate = _simulationClock.LocalNow;

    CurrentExpenseMonth = currentDate.ToString("MMMM yyyy");

    MonthlyMaintenanceCost = await _maintenanceExpenseService.GetMonthlyTotalAsync(currentDate.Year, currentDate.Month);
    }
}
