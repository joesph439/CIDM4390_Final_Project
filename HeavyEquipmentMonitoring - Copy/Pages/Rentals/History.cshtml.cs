using HeavyEquipmentMonitoring.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Rentals;

[Authorize]
public class HistoryModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
    public HistoryModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public int TotalReturnedRentals {get; private set;}
    public int ReturnedHeavyRentals {get; private set;}
    public int ReturnedSmallRentals {get; private set;}
    public int FilteredRentalCount => HeavyRentalHistory.Count + SmallRentalHistory.Count;

    // SEARCH AND FILTERS

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? RentalTypeFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? ReturnConditionFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? RentalCompanyFilter {get; set;}

    // FILTER OPTIONS

    public List<string> RentalTypes {get;} = new()
    {
        "Heavy",
        "Small"
    };

    public List<string> ReturnConditions {get;} = new();
    public List<string> RentalCompanies {get; private set;} = new();

    // RENTAL HISTORY COLLECTIONS

    public List<HeavyRentalHistoryRow> HeavyRentalHistory {get; private set;} = new();
    public List<SmallRentalHistoryRow> SmallRentalHistory {get; private set;} = new();

    // LOAD RENTAL HISTORY

    public async Task OnGetAsync()
    {
        // NORMALIZE FILTERS

        SearchString = NormalizeOptional(SearchString);

        RentalTypeFilter = NormalizeOptional(RentalTypeFilter);

        ReturnConditionFilter = NormalizeOptional(ReturnConditionFilter);

        RentalCompanyFilter = NormalizeOptional(RentalCompanyFilter);

        if (RentalTypeFilter != null && !RentalTypes.Contains(RentalTypeFilter))
        {
            RentalTypeFilter = null;
        }

        // LOAD SUMMARY COUNTS

        await LoadSummaryCountsAsync();

        // LOAD FILTER OPTIONS

        await LoadFilterOptionsAsync();

        // LOAD HEAVY RENTAL HISTORY

        if (RentalTypeFilter != "Small")
        {
            await LoadHeavyRentalHistoryAsync();
        }

        // LOAD SMALL RENTAL HISTORY

        if (RentalTypeFilter != "Heavy")
        {
            await LoadSmallRentalHistoryAsync();
        }
    }

    // SUMMARY COUNTS
    private async Task LoadSummaryCountsAsync()
    {
        ReturnedHeavyRentals = await _context.RentalEquipment.AsNoTracking().CountAsync(r => r.EndDate != null);

        ReturnedSmallRentals = await _context.SmallRental.AsNoTracking().CountAsync(r => r.EndDate != null);

        TotalReturnedRentals = ReturnedHeavyRentals + ReturnedSmallRentals;
    }

    // FILTER OPTIONS
    private async Task LoadFilterOptionsAsync()
    {
        var heavyCompanies = await _context.RentalEquipment.AsNoTracking().Where(r => r.EndDate != null).Select(r => r.RentalCompany).Distinct().ToListAsync();

        var smallCompanies = await _context.SmallRental.AsNoTracking().Where(r => r.EndDate != null).Select(r => r.RentalCompany).Distinct().ToListAsync();

        RentalCompanies = heavyCompanies.Concat(smallCompanies).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList();

        // LOAD HISTORICAL RETURN CONDITIONS

        var heavyConditions = await _context.RentalEquipment.AsNoTracking().Where(r => r.EndDate != null && r.ReturnCondition != null).Select(r => r.ReturnCondition!).Distinct().ToListAsync();

        var smallConditions = await _context.SmallRental.AsNoTracking().Where(r => r.EndDate != null && r.ReturnCondition != null).Select(r => r.ReturnCondition!).Distinct().ToListAsync();

        ReturnConditions.AddRange(heavyConditions.Concat(smallConditions).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c));
    }

    // HEAVY RENTAL HISTORY

    private async Task LoadHeavyRentalHistoryAsync()
    {
        var query =

            from rental in  _context.RentalEquipment.AsNoTracking()

            join equipment in _context.Equipment.AsNoTracking()

                on rental.EquipmentID
                equals equipment.EquipmentID

            join employee in  _context.Users.AsNoTracking()

                on rental.ReturnedByUserID
                equals employee.Id into returnedUsers

            from returnedUser in returnedUsers.DefaultIfEmpty()

            where rental.EndDate != null

            select new HeavyRentalHistoryRow
            {
                RentalEquipmentID = rental.RentalEquipmentID,

                EquipmentID = equipment.EquipmentID,

                EquipmentNumber = equipment.EquipmentNumber,

                EquipmentType = equipment.EquipmentType,

                EquipmentModel = equipment.EquipmentModel,

                RentalCompany = rental.RentalCompany,

                RentalAgreementNumber = rental.RentalAgreementNumber,

                StartDate = rental.StartDate,

                EndDate = rental.EndDate!.Value,

                StartingEngineHours = rental.StartingEngineHours,

                ReturningEngineHours = rental.ReturningEngineHours,

                RentalRate = rental.RentalRate,

                RateType = rental.RateType,

                ReturnCondition = rental.ReturnCondition,

                ReturnNotes =  rental.ReturnNotes,

                ReturnedByName = returnedUser == null ? "Unknown User" : returnedUser.UserName ?? "Unknown User",

                IsReturnedRental = equipment.IsReturnedRental,

                OwnershipType = equipment.OwnershipType
            };

        // SEARCH FILTER

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.ToUpperInvariant();

            query = query.Where(r =>

                r.EquipmentNumber.ToUpper().Contains(search)

                || r.EquipmentType.ToUpper().Contains(search)

                || r.EquipmentModel.ToUpper().Contains(search)

                || r.RentalCompany.ToUpper().Contains(search)

                || (r.RentalAgreementNumber ?? "").ToUpper().Contains(search)

                || (r.ReturnCondition ?? "").ToUpper().Contains(search)

                || r.ReturnedByName.ToUpper().Contains(search));
        }

        // RENTAL COMPANY FILTER

        if (!string.IsNullOrWhiteSpace(RentalCompanyFilter))
        {
            string company = RentalCompanyFilter.ToUpperInvariant();

            query = query.Where(r => r.RentalCompany.ToUpper() == company);
        }

        // RETURN CONDITION FILTER

        if (!string.IsNullOrWhiteSpace( ReturnConditionFilter))
        {
            string condition = ReturnConditionFilter.ToUpperInvariant();

            query = query.Where(r => (r.ReturnCondition ?? "").ToUpper() == condition);
        }

        // MOST RECENT RETURNS FIRST

        HeavyRentalHistory = await query.OrderByDescending(r => r.EndDate).ThenByDescending(r => r.RentalEquipmentID).ToListAsync();
    }

    // SMALL RENTAL HISTORY
    private async Task LoadSmallRentalHistoryAsync()
    {
        var query =

            from rental in _context.SmallRental.AsNoTracking()

            join employee in _context.Users.AsNoTracking()

                on rental.ReturnedByUserID
                equals employee.Id into returnedUsers

            from returnedUser in returnedUsers.DefaultIfEmpty()

            where rental.EndDate != null

            select new SmallRentalHistoryRow
            {
                SmallRentalID = rental.SmallRentalID,

                RentalNumber = rental.RentalNumber,

                EquipmentType = rental.EquipmentType,

                EquipmentModel = rental.EquipmentModel,

                SerialNumber = rental.SerialNumber,

                RentalCompany = rental.RentalCompany,

                RentalAgreementNumber = rental.RentalAgreementNumber,

                StartDate = rental.StartDate,

                EndDate = rental.EndDate!.Value,

                RentalRate = rental.RentalRate,

                RateType = rental.RateType,

                ReturnCondition = rental.ReturnCondition,

                ReturnNotes = rental.ReturnNotes,

                ReturnedByName =
                    returnedUser == null ? "Unknown User" : returnedUser.UserName ?? "Unknown User"
            };

        // SEARCH FILTER

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.ToUpperInvariant();

            query = query.Where(r =>

                r.RentalNumber.ToUpper().Contains(search)

                || r.EquipmentType.ToUpper().Contains(search)

                || (r.EquipmentModel ?? "").ToUpper().Contains(search)

                || (r.SerialNumber ?? "").ToUpper().Contains(search)

                || r.RentalCompany.ToUpper().Contains(search)

                || (r.RentalAgreementNumber ?? "").ToUpper().Contains(search)

                || (r.ReturnCondition ?? "").ToUpper().Contains(search)

                || r.ReturnedByName.ToUpper().Contains(search));
        }

        // RENTAL COMPANY FILTER

        if (!string.IsNullOrWhiteSpace( RentalCompanyFilter))
        {
            string company = RentalCompanyFilter.ToUpperInvariant();
            query = query.Where(r => r.RentalCompany.ToUpper() == company);
        }

        // RETURN CONDITION FILTER

        if (!string.IsNullOrWhiteSpace( ReturnConditionFilter))
        {
            string condition = ReturnConditionFilter.ToUpperInvariant();
            query = query.Where(r => (r.ReturnCondition ?? "").ToUpper() == condition);
        }

        // MOST RECENT RETURNS FIRST

        SmallRentalHistory = await query.OrderByDescending(r => r.EndDate).ThenByDescending(r => r.SmallRentalID).ToListAsync();
    }

    // DATE AND TIME FORMATTING

    public string FormatDateTime(DateTime? value)
    {
        if (!value.HasValue)
        {
            return "—";
        }

        DateTime utcTime = DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

        DateTime centralTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, CentralTimeZone);

        string timeZone = CentralTimeZone.IsDaylightSavingTime(centralTime) ? "CDT" : "CST";

        return centralTime.ToString("MM/dd/yyyy hh:mm:ss tt") + " " + timeZone;
    }

    // RENTAL DURATION FORMATTING

    public string FormatRentalDuration(DateTime startDate, DateTime endDate)
    {
        if (startDate == default || endDate < startDate)
        {
            return "Invalid Dates";
        }

        TimeSpan duration = endDate - startDate;

        return $"{duration.Days}d "
            + $"{duration.Hours}h "
            + $"{duration.Minutes}m "
            + $"{duration.Seconds}s";
    }

    // ENGINE HOURS FORMATTING

    public string FormatEngineHours(double? hours)
    {
        if (!hours.HasValue || !double.IsFinite(hours.Value) || hours.Value < 0)
        {
            return "—";
        }

        return hours.Value.ToString("N2");
    }

    // OPTIONAL TEXT NORMALIZATION
    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    // HEAVY RENTAL HISTORY ROW

    public class HeavyRentalHistoryRow
    {
        public int RentalEquipmentID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;}  = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string RentalCompany {get; set;} = string.Empty;
        public string? RentalAgreementNumber {get; set;}
        public DateTime StartDate {get; set;}
        public DateTime EndDate {get; set;}
        public double StartingEngineHours {get; set;}
        public double? ReturningEngineHours {get; set;}
        public decimal? RentalRate {get; set;}
        public string? RateType {get; set;}
        public string? ReturnCondition {get; set;}
        public string? ReturnNotes {get; set;}
        public string ReturnedByName {get; set;} = "Unknown User";
        public bool IsReturnedRental {get; set;}
        public string OwnershipType {get; set;} = string.Empty;

        // CALCULATE HISTORICAL RENTAL ENGINE HOURS

        public double? RentalHoursUsed
        {
            get
            {
                if (!ReturningEngineHours.HasValue

                    || !double.IsFinite(StartingEngineHours)

                    || !double.IsFinite(ReturningEngineHours.Value)

                    || StartingEngineHours < 0

                    || ReturningEngineHours.Value < StartingEngineHours)
                {
                    return null;
                }

                return ReturningEngineHours.Value - StartingEngineHours;
            }
        }

        // HISTORICAL DATA INTEGRITY

        public bool HasReturnStatusConflict => !IsReturnedRental || OwnershipType != "Rental";

        public bool HasInvalidEngineHours => !RentalHoursUsed.HasValue;
    }

    // SMALL RENTAL HISTORY ROW
    public class SmallRentalHistoryRow
    {
        public int SmallRentalID {get; set;}
        public string RentalNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string? EquipmentModel {get; set;}
        public string? SerialNumber {get; set;}
        public string RentalCompany {get; set;} = string.Empty;
        public string? RentalAgreementNumber {get; set;}
        public DateTime StartDate {get; set;}        
        public DateTime EndDate {get; set;}
        public decimal? RentalRate {get; set;}
        public string? RateType {get; set;}
        public string? ReturnCondition {get; set;}
        public string? ReturnNotes {get; set;}
        public string ReturnedByName {get; set;} = "Unknown User";
    }
}
