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
    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    public IndexModel(ApplicationDbContext context, SimulationClock clock)
    {
        _context = context;
        _clock = clock;
    }

    // SEARCH AND PAGINATION

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public int PageNumber {get; set;} = 1;
    public int PageSize {get;} = 25;
    public int TotalPages {get; set;}

    // SUMMARY COUNTS

    public int TotalMonitorAlerts {get; set;}
    public int MatchingAlerts {get; set;}
    public List<AlertRow> AlertList {get; set;} = new();

    // ALERT TABLE STRUCTURE

    public class AlertRow
    {
        public int AlertID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string AlertCode {get; set;} = string.Empty;
        public string Message {get; set;} = string.Empty;
        public int? InspectionID {get; set;}
        public DateTime CreatedAt {get; set;}
    }

    public async Task OnGetAsync()
    {
        DateTime cutoff = _clock.UtcNowSeconds.AddDays(-60);

        var query =
        (
            from alert in _context.Alert.AsNoTracking()

            join equipment in _context.Equipment.AsNoTracking()

                on alert.EquipmentID equals equipment.EquipmentID

            where alert.Severity == "Monitor" && alert.CreatedAt > cutoff

            select new AlertRow
            {
                AlertID = alert.AlertID,

                EquipmentID = equipment.EquipmentID,

                EquipmentNumber = equipment.EquipmentNumber,

                EquipmentType = equipment.EquipmentType,

                AlertCode = alert.AlertCode,

                Message = alert.Message,

                InspectionID = alert.InspectionID,

                CreatedAt = alert.CreatedAt
            }
        );

        TotalMonitorAlerts = await query.CountAsync();

        // SEARCH ALERTS

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim().ToLowerInvariant();

            query = query.Where(a =>
                a.EquipmentNumber.ToLower().Contains(search) ||
                a.EquipmentType.ToLower().Contains(search) ||
                a.AlertCode.ToLower().Contains(search) ||
                a.Message.ToLower().Contains(search));
        }

        MatchingAlerts = await query.CountAsync();

        // PAGINATION

        TotalPages = Math.Max(1, (int)Math.Ceiling(MatchingAlerts / (double)PageSize));

        PageNumber = Math.Clamp(PageNumber, 1, TotalPages);

        AlertList = await query

            .OrderByDescending(a => a.CreatedAt)

            .ThenByDescending(a => a.AlertID)

            .Skip((PageNumber - 1) * PageSize)

            .Take(PageSize)

            .ToListAsync();
    }

    // CENTRAL TIME DISPLAY

    public string FormatDateTime(DateTime value)
    {
        DateTime utc = DateTime.SpecifyKind(value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc(utc, CentralTimeZone);

        string abbreviation = CentralTimeZone.IsDaylightSavingTime(new DateTimeOffset(utc)) ? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }
}