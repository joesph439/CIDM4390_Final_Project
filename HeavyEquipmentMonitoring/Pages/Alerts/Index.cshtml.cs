using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Alerts;

[Authorize]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;

    public IndexModel(ApplicationDbContext context, SimulationClock clock)
    {
        _context = context;
        _clock = clock;
    }

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public string StatusFilter {get; set;} = "Active";

    [BindProperty(SupportsGet = true)]
    public int PageNumber {get; set;} = 1;
    public int PageSize {get;} = 25;
    public int TotalPages {get; set;}
    public int TotalMonitorAlerts {get; set;}
    public int HighAlerts {get; set;}
    public int CriticalAlerts {get; set;}
    public int ResolvedAlerts {get; set;}
    public int MatchingAlerts {get; set;}

    public List<AlertRow> AlertList {get; set;} = new();

    public class AlertRow
    {
        public int AlertID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string AlertCode {get; set;} = string.Empty;
        public string Severity {get; set;} = string.Empty;
        public string Message {get; set;} = string.Empty;
        public int? InspectionID {get; set;}
        public DateTime CreatedAt {get; set;}
        public DateTime? ResolvedAt {get; set;}
    }

    public async Task OnGetAsync()
    {
        DateTime cutoff = _clock.UtcNowSeconds.AddDays(-60);

        var query =
        (
            from alert in _context.Alert.AsNoTracking()

            join equipment in _context.Equipment.AsNoTracking()
                on alert.EquipmentID equals equipment.EquipmentID

            where (alert.Severity == "Monitor" && alert.CreatedAt > cutoff) || alert.Severity == "High" || alert.Severity == "Critical"

            select new AlertRow
            {
                AlertID = alert.AlertID,

                EquipmentID = equipment.EquipmentID,

                EquipmentNumber = equipment.EquipmentNumber,

                EquipmentType = equipment.EquipmentType,

                AlertCode = alert.AlertCode,

                Severity = alert.Severity,

                Message = alert.Message,

                InspectionID = alert.InspectionID,

                CreatedAt = alert.CreatedAt,

                ResolvedAt = alert.ResolvedAt
            }
        );

        // SUMMARY COUNTS

        TotalMonitorAlerts = await query.CountAsync(a => a.Severity == "Monitor");

        HighAlerts = await query.CountAsync(a => a.Severity == "High" && a.ResolvedAt == null);

        CriticalAlerts = await query.CountAsync(a => a.Severity == "Critical" && a.ResolvedAt == null);

        ResolvedAlerts = await query.CountAsync(a => a.Severity != "Monitor" && a.ResolvedAt != null);

        // FILTER ALERTS

        switch (StatusFilter)
        {
            case "Monitor":

                query = query.Where(a => a.Severity == "Monitor");

                break;

            case "Holds":

                query = query.Where(a => a.Severity != "Monitor" && a.ResolvedAt == null);

                break;

            case "History":

                query = query.Where(a => a.Severity != "Monitor" && a.ResolvedAt != null);

                break;

            case "All":
                break;

            default:

                StatusFilter = "Active";

                query = query.Where(a => a.Severity == "Monitor" || a.ResolvedAt == null);

                break;
        }

        // SEARCH

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim().ToLowerInvariant();

            query = query.Where(a =>
                a.EquipmentNumber.ToLower().Contains(search) ||
                a.EquipmentType.ToLower().Contains(search) ||
                a.Message.ToLower().Contains(search) ||
                a.AlertCode.ToLower().Contains(search));
        }

        MatchingAlerts = await query.CountAsync();

        TotalPages = Math.Max(1, (int)Math.Ceiling(MatchingAlerts / (double)PageSize));

        PageNumber = Math.Clamp(PageNumber, 1, TotalPages);

        AlertList = await query

            .OrderBy(a => a.ResolvedAt.HasValue)

            .ThenBy(a => a.Severity == "Critical" ? 0 : a.Severity == "High" ? 1 : 2)

            .ThenByDescending(a => a.CreatedAt)

            .ThenByDescending(a => a.AlertID)

            .Skip((PageNumber - 1) * PageSize)

            .Take(PageSize)

            .ToListAsync();
    }

    public string FormatDateTime(DateTime? timestamp)
    {
        if (!timestamp.HasValue)
        {
            return "—";
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        DateTime utc = DateTime.SpecifyKind(timestamp.Value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);

        string abbreviation = zone.IsDaylightSavingTime(new DateTimeOffset(utc)) ? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }
}