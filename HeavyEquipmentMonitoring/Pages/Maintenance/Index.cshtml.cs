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
    public IndexModel(ApplicationDbContext context, MaintenanceStatusService maintenanceStatusService)
    {
        _context = context;
        _maintenanceStatusService =
            maintenanceStatusService;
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
}
