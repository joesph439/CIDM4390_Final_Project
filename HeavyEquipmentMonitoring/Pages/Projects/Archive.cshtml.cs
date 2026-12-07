using HeavyEquipmentMonitoring.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Projects;

[Authorize]
public class ArchiveModel : PageModel
{
    private readonly ApplicationDbContext _context;
    public ArchiveModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public int CompletedProjectsCount {get; private set;}

    public int HeavyRentalsUsedCount {get; private set;}

    public int SmallRentalsUsedCount {get; private set;}

    public int FilteredProjectCount => CompletedProjects.Count;

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}
    public List<ArchivedProjectRow> CompletedProjects {get; private set;} = new();
    public async Task OnGetAsync()
    {
        SearchString = string.IsNullOrWhiteSpace(SearchString) ? null : SearchString.Trim();

        await LoadSummaryCountsAsync();

        await LoadCompletedProjectsAsync();
    }

    // SUMMARY COUNTS

    private async Task LoadSummaryCountsAsync()
    {
        // TOTAL COMPLETED PROJECTS

        CompletedProjectsCount = await _context.Project.AsNoTracking().CountAsync(p =>  p.ProjectStatus == "Completed");

        HeavyRentalsUsedCount = await (

            from assignment in _context.ProjectEquipment.AsNoTracking()

            join project in _context.Project.AsNoTracking()

                on assignment.ProjectID
                equals project.ProjectID

            join rental in  _context.RentalEquipment.AsNoTracking()

                on assignment.EquipmentID
                equals rental.EquipmentID

            where project.ProjectStatus == "Completed"

                && (rental.EndDate == null || assignment.AssignedDate < rental.EndDate.Value)

                && (assignment.RemovedDate == null || assignment.RemovedDate.Value > rental.StartDate)

            select rental.RentalEquipmentID

        )

        .Distinct()

        .CountAsync();

        SmallRentalsUsedCount = await (

            from assignment in
                _context.SmallRentalAssignment.AsNoTracking()

            join project in
                _context.Project.AsNoTracking()

                on assignment.ProjectID
                equals project.ProjectID

            join rental in
                _context.SmallRental.AsNoTracking()

                on assignment.SmallRentalID
                equals rental.SmallRentalID

            where project.ProjectStatus == "Completed"

            select rental.SmallRentalID

        )

        .Distinct()

        .CountAsync();
    }

    // LOAD COMPLETED PROJECTS

    private async Task LoadCompletedProjectsAsync()
    {
        var query = _context.Project.AsNoTracking().Where(p => p.ProjectStatus == "Completed");

        // SEARCH BY PROJECT NAME

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.ToUpperInvariant();

            query = query.Where(p => p.ProjectName.ToUpper().Contains(search));
        }

        // LOAD ARCHIVED PROJECT RECORDS

        CompletedProjects = await query

            .OrderByDescending(p => p.EndDate)

            .ThenByDescending(p => p.ProjectID)

            .Select(p => new ArchivedProjectRow
            {
                ProjectID = p.ProjectID,

                ProjectName = p.ProjectName,

                ProjectStatus = p.ProjectStatus,

                StartDate = p.StartDate,

                EndDate = p.EndDate
            })

            .ToListAsync();
    }

    public string FormatProjectDate(DateTime? date)
    {
        if (!date.HasValue || date.Value == default)
        {
            return "—";
        }

        return date.Value.ToString("MM/dd/yyyy");
    }

    // FORMAT PROJECT DURATION

    public string FormatProjectDuration(DateTime startDate, DateTime? endDate)
    {
        if (startDate == default || !endDate.HasValue || endDate.Value == default || endDate.Value.Date < startDate.Date)
        {
            return "Invalid Dates";
        }

        int durationDays = (endDate.Value.Date - startDate.Date).Days;

        return durationDays == 1 ? "1 Day" : $"{durationDays:N0} Days";
    }

    // ARCHIVED PROJECT ROW

    public class ArchivedProjectRow
    {
        public int ProjectID {get; set;}
        public string ProjectName {get; set;} = string.Empty;
        public string ProjectStatus {get; set;} = string.Empty;
        public DateTime StartDate {get; set;}
        public DateTime? EndDate {get; set;}

        // HISTORICAL DATA VALIDATION

        public bool HasInvalidProjectDates =>  StartDate == default || !EndDate.HasValue || EndDate.Value == default || EndDate.Value.Date < StartDate.Date;
    }
}
