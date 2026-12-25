using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class HistoryModel : PageModel
{
    private readonly ApplicationDbContext _context;
    public HistoryModel(ApplicationDbContext context)
    {
        _context = context;
    }

    // Summary Cards

    public int TotalHistoryRecords {get; set;}
    public int CompletedServices {get; set;}
    public int CancelledServices {get; set;}
    public int MatchingRecords {get; set;}

    // Search and Filters

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? TypeFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public DateTime? FromDate {get; set;}

    [BindProperty(SupportsGet = true)]
    public DateTime? ToDate {get; set;}

    // Maintenance History Records

    public List<MaintenanceHistoryRow> HistoryList {get; set;} = new();

    public class MaintenanceHistoryRow
    {
        public int MaintenanceID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string MaintenanceType {get; set;} = string.Empty;
        public string ServiceType {get; set;} = string.Empty;
        public string Priority {get; set;} = string.Empty;
        public string Status {get; set;} = string.Empty;
        public DateTime CreatedAt {get; set;}
        public DateTime? StartedAt {get; set;}
        public DateTime? ServiceDate {get; set;}
        public DateTime? CancelledAt {get; set;}
        public DateTime? ClosedDate {get; set;}
        public double? HoursAtService {get; set;}
        public decimal? ServiceCost {get; set;}
        public string? CompletedByName {get; set;}
        public bool IsArchived {get; set;}
    }

    // Load Maintenance History Page

    public async Task OnGetAsync()
    {
        await LoadMaintenanceHistoryAsync();
    }

    // Load Historical Maintenance Records

    private async Task LoadMaintenanceHistoryAsync()
    {
        var records = await (

            from maintenance in _context.Maintenance.AsNoTracking()

            join equipment in _context.Equipment.AsNoTracking()
                on maintenance.EquipmentID equals equipment.EquipmentID

            join user in _context.Users.AsNoTracking()
                on maintenance.CompletedByUserID equals user.Id into completedUsers

            from completedUser in completedUsers.DefaultIfEmpty()

            where maintenance.Status == "Completed" || maintenance.Status == "Cancelled"

            select new
            {
                Maintenance = maintenance,

                Equipment = equipment,

                CompletedByName = completedUser == null ? null : completedUser.UserName  ?? completedUser.Email
            }

        ).ToListAsync();

        // Convert Database Records to History Rows

        var historyRecords = records.Select(record => new MaintenanceHistoryRow
            {
                MaintenanceID = record.Maintenance.MaintenanceID,

                EquipmentID = record.Equipment.EquipmentID,

                EquipmentNumber = record.Equipment.EquipmentNumber.ToString(),

                EquipmentType = record.Equipment.EquipmentType,

                EquipmentModel = record.Equipment.EquipmentModel,

                MaintenanceType = record.Maintenance.MaintenanceType,

                ServiceType = record.Maintenance.ServiceType,

                Priority = record.Maintenance.Priority,

                Status = record.Maintenance.Status,

                CreatedAt = record.Maintenance.CreatedAt,

                StartedAt = record.Maintenance.StartedAt,

                ServiceDate = record.Maintenance.ServiceDate,

                CancelledAt = record.Maintenance.CancelledAt,

                ClosedDate = record.Maintenance.Status == "Completed" ? record.Maintenance.ServiceDate : record.Maintenance.CancelledAt,

                HoursAtService = record.Maintenance.TotalEngineHours,

                ServiceCost = record.Maintenance.ServiceCost,

                CompletedByName = record.CompletedByName,

                IsArchived = record.Equipment.IsSold || record.Equipment.IsOutOfService

            }).ToList();

        // Calculate Unfiltered Summary Counts

        TotalHistoryRecords = historyRecords.Count;

        CompletedServices = historyRecords.Count(record => record.Status == "Completed");

        CancelledServices = historyRecords.Count(record => record.Status == "Cancelled");

        // Apply Search and Filters

        IEnumerable<MaintenanceHistoryRow> filteredRecords = historyRecords;

        // Search Equipment and Service Information

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim();

            filteredRecords = filteredRecords.Where(
                record =>
                    record.EquipmentNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || record.EquipmentType.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || record.EquipmentModel.Contains( search, StringComparison.OrdinalIgnoreCase)
                    || record.ServiceType.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (record.CompletedByName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            );
        }

        // Maintenance Type Filter

        if (!string.IsNullOrWhiteSpace(TypeFilter) && TypeFilter != "All")
        {
            filteredRecords = filteredRecords.Where(record => string.Equals(record.MaintenanceType, TypeFilter, StringComparison.OrdinalIgnoreCase));
        }

        // Maintenance Status Filter

        if (!string.IsNullOrWhiteSpace(StatusFilter) && StatusFilter != "All")
        {
            filteredRecords = filteredRecords.Where(record => string.Equals(record.Status, StatusFilter, StringComparison.OrdinalIgnoreCase));
        }

        // Validate Date Range

        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value.Date > ToDate.Value.Date)
        {
            ModelState.AddModelError(string.Empty, "The start date cannot be after the end date.");
        }

        // Reject Invalid Filter Values

        if (!ModelState.IsValid)
        {
            HistoryList = new();

            MatchingRecords = 0;

            return;
        }

        // Apply Date Filters Using Central Time

        if (FromDate.HasValue)
        {
            filteredRecords = filteredRecords.Where(record => record.ClosedDate.HasValue && ConvertToCentralTime(record.ClosedDate.Value).Date >= FromDate.Value.Date);
        }

        if (ToDate.HasValue)
        {
            filteredRecords = filteredRecords.Where(record => record.ClosedDate.HasValue && ConvertToCentralTime(record.ClosedDate.Value).Date <= ToDate.Value.Date);
        }

        // Sort Most Recent Records First

        HistoryList = filteredRecords.OrderByDescending(record => record.ClosedDate).ThenByDescending(record => record.MaintenanceID).ToList();

        MatchingRecords = HistoryList.Count;
    }

    // Convert Stored UTC Timestamps to Central Time

    public DateTime ConvertToCentralTime(DateTime utcDate)
    {
        TimeZoneInfo centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        DateTime utcTimestamp = DateTime.SpecifyKind(utcDate, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utcTimestamp, centralTimeZone);
    }
}
