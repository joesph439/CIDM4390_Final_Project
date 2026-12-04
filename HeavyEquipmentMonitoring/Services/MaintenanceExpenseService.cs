using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using System.Globalization;

namespace HeavyEquipmentMonitoring.Services;

public class MaintenanceExpenseService
{
    private readonly ApplicationDbContext _context;
    private readonly TimeZoneInfo _centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    public MaintenanceExpenseService( ApplicationDbContext context)
    {
        _context = context;
    }

    // Monthly Expense Record

    public class MonthlyExpense
    {
        public int Month {get; set;}
        public string MonthName {get; set;} = string.Empty;
        public int CompletedServices {get; set;}
        public decimal TotalCost {get; set;}
    }

    // Convert Central Time Boundary to UTC

    private DateTime ConvertToUtc(DateTime localDate)
    {
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate, DateTimeKind.Unspecified), _centralTimeZone);
    }

    // Convert UTC Timestamp to Central Time

    private DateTime ConvertToCentralTime( DateTime utcDate)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcDate, DateTimeKind.Utc), _centralTimeZone);
    }

    // Calculate Monthly Maintenance Cost

    public async Task<decimal> GetMonthlyTotalAsync( int year, int month)
    {
        DateTime localStart = new DateTime(year, month, 1);

        DateTime localEnd = localStart.AddMonths(1);

        DateTime utcStart = ConvertToUtc(localStart);

        DateTime utcEnd = ConvertToUtc(localEnd);

        var costs = await _context.Maintenance.AsNoTracking()
            .Where(m => m.Status == "Completed"
                && m.ServiceDate.HasValue
                && m.ServiceCost.HasValue
                && m.ServiceDate.Value >= utcStart
                && m.ServiceDate.Value < utcEnd)
            .Select(m => m.ServiceCost!.Value).ToListAsync();

        return costs.Sum();
    }

    // Calculate Monthly Breakdown for Selected Year

    public async Task<List<MonthlyExpense>> GetYearlyBreakdownAsync(int year)
    {
        DateTime localStart = new DateTime(year, 1, 1);

        DateTime localEnd = localStart.AddYears(1);

        DateTime utcStart = ConvertToUtc(localStart);

        DateTime utcEnd = ConvertToUtc(localEnd);

        var records = await _context.Maintenance.AsNoTracking()
            .Where(m => m.Status == "Completed"
                && m.ServiceDate.HasValue
                && m.ServiceCost.HasValue
                && m.ServiceDate.Value >= utcStart
                && m.ServiceDate.Value < utcEnd)

            .Select(m => new
            {
                ServiceDate = m.ServiceDate!.Value,
                ServiceCost = m.ServiceCost!.Value
            })

            .ToListAsync();

        var groupedRecords = records.GroupBy(record => ConvertToCentralTime(record.ServiceDate).Month)
            .ToDictionary(group => group.Key, group => new
                {
                    Count = group.Count(),
                    Total = group.Sum(record => record.ServiceCost)
                });

        var monthlyExpenses = new List<MonthlyExpense>();

        for (int month = 1; month <= 12; month++)
        {
            groupedRecords.TryGetValue( month, out var monthlyRecord);

            monthlyExpenses.Add(new MonthlyExpense
                {
                    Month = month,
                    MonthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month),
                    CompletedServices = monthlyRecord?.Count ?? 0,
                    TotalCost = monthlyRecord?.Total ?? 0m
                });
        }
        return monthlyExpenses;
    }

    // Retrieve Available Expense Years

    public async Task<List<int>> GetAvailableYearsAsync(int currentYear)
    {
        var serviceDates = await _context.Maintenance.AsNoTracking()
            .Where(m => m.Status == "Completed"
                && m.ServiceDate.HasValue
                && m.ServiceCost.HasValue)
            .Select(m => m.ServiceDate!.Value).Distinct().ToListAsync();

        var years = serviceDates.Select(date => ConvertToCentralTime(date).Year).Append(currentYear).Distinct().OrderByDescending(year => year).ToList();

        return years;
    }
}
