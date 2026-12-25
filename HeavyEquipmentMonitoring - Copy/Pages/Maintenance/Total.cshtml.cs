using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Maintenance;

public class TotalModel : PageModel
{
    private readonly MaintenanceExpenseService _maintenanceExpenseService;
    private readonly SimulationClock _simulationClock;
    public TotalModel(MaintenanceExpenseService maintenanceExpenseService, SimulationClock simulationClock)
    {
        _maintenanceExpenseService = maintenanceExpenseService;
        _simulationClock = simulationClock;
    }

    // Year Selection

    [BindProperty(SupportsGet = true)]
    public int? SelectedYear {get; set;}
    public int CurrentYear {get; set;}
    public int CurrentMonth {get; set;}
    public List<int> AvailableYears {get; set;} = new();

    // Financial Summary

    public decimal YearlyTotal {get; set;}
    public decimal MonthlyAverage {get; set;}
    public int TotalCompletedServices {get; set;}

    // Monthly Breakdown

    public List<MaintenanceExpenseService.MonthlyExpense> MonthlyExpenses {get; set;} = new();

    // Chart Data

    public List<string> MonthLabels {get; set;} = new();
    public List<decimal> MonthlyCostValues {get; set;} = new();

    // Load Total Expenses Page

    public async Task OnGetAsync()
    {
        DateTime currentDate = _simulationClock.LocalNow;

        CurrentYear = currentDate.Year;

        CurrentMonth = currentDate.Month;
        
        AvailableYears = await _maintenanceExpenseService.GetAvailableYearsAsync(CurrentYear);

        // Default to Current Simulation Year

        if (!SelectedYear.HasValue || !AvailableYears.Contains(SelectedYear.Value))
        {
            SelectedYear = CurrentYear;
            ModelState.Remove(nameof(SelectedYear));
        }

        // Load Monthly Expense Records

        MonthlyExpenses = await _maintenanceExpenseService.GetYearlyBreakdownAsync(SelectedYear.Value);

        // Calculate Yearly Financial Summary

        YearlyTotal = MonthlyExpenses.Sum(month => month.TotalCost);

        TotalCompletedServices = MonthlyExpenses.Sum(month => month.CompletedServices);

        MonthlyAverage = YearlyTotal / 12m;

        // Prepare Chart Data

        MonthLabels = MonthlyExpenses.Select(month => month.MonthName.Substring(0, 3)).ToList();

        MonthlyCostValues = MonthlyExpenses.Select(month => month.TotalCost).ToList();
    }
}
