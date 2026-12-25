using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Rentals;

[Authorize]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly RentalStatusService _rentalStatusService;
    public IndexModel(ApplicationDbContext context, RentalStatusService rentalStatusService)
    {
        _context = context;
        _rentalStatusService = rentalStatusService;
    }

    public int TotalActiveRentals {get; set;}
    public int TotalHeavyRentals {get; set;}
    public int TotalSmallRentals {get; set;}
    public int TotalReturnedRentals {get; set;}
    public bool CanManageRentals {get; set;}

    // SEARCH AND FILTERS

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public int? ProjectFilter {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? CrewFilter {get; set;}
    public List<Project> Projects {get; set;} = new();

    // RENTAL TABLES

    public List<HeavyRentalRow> HeavyRentals {get; set;} = new();

    public List<SmallRentalRow> SmallRentals {get; set;} = new();

    public async Task OnGetAsync()
    {
        // ROLE PERMISSIONS

        CanManageRentals = User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff");

        // SUMMARY CARD COUNTS

        TotalHeavyRentals = await _context.RentalEquipment.CountAsync(r => r.EndDate == null);

        TotalSmallRentals = await _context.SmallRental.CountAsync(r => r.EndDate == null);

        TotalActiveRentals = TotalHeavyRentals + TotalSmallRentals;

        int returnedHeavy = await _context.RentalEquipment.CountAsync(r => r.EndDate != null);

        int returnedSmall = await _context.SmallRental.CountAsync(r => r.EndDate != null);

        TotalReturnedRentals = returnedHeavy + returnedSmall;

        // LOAD PROJECT FILTER OPTIONS

        Projects = await _context.Project.AsNoTracking().Where(p => p.ProjectStatus == "Active").OrderBy(p => p.ProjectName).ToListAsync();

        // LOAD ACTIVE RENTALS

        await LoadHeavyRentalsAsync();

        await LoadSmallRentalsAsync();
    }

    // HEAVY RENTAL RETRIEVAL

    private async Task LoadHeavyRentalsAsync()
    {
        var rentals = await (from rental in _context.RentalEquipment.AsNoTracking()

            join equipment in _context.Equipment.AsNoTracking()
                on rental.EquipmentID
                equals equipment.EquipmentID
            where rental.EndDate == null

            select new
            {
                Rental = rental,
                Equipment = equipment
            })
            .ToListAsync();

        var equipmentIDs = rentals.Select(r => r.Equipment.EquipmentID).Distinct().ToList();

        // RETRIEVE CURRENT PROJECT ASSIGNMENTS

        var assignments = await (
            from assignment in _context.ProjectEquipment.AsNoTracking()
            join project in _context.Project.AsNoTracking()
                on assignment.ProjectID
                equals project.ProjectID
            where assignment.RemovedDate == null && equipmentIDs.Contains(assignment.EquipmentID)

            select new
            {
                assignment.EquipmentID,
                assignment.ProjectID,
                project.ProjectName,
                assignment.CrewType,
                assignment.AssignedDate
            })
            .ToListAsync();

        var assignmentLookup = assignments.ToLookup(a => a.EquipmentID);

        foreach (var item in rentals)
        {
            var currentAssignments = assignmentLookup[item.Equipment.EquipmentID].ToList();

            bool hasAssignmentConflict = currentAssignments.Count > 1;

            var assignment = currentAssignments.Count == 1 ? currentAssignments[0]: null;

            HeavyRentals.Add(new HeavyRentalRow
            {
                RentalEquipmentID = item.Rental.RentalEquipmentID,

                EquipmentID = item.Equipment.EquipmentID,

                EquipmentNumber = item.Equipment.EquipmentNumber,

                EquipmentType = item.Equipment.EquipmentType,

                EquipmentModel = item.Equipment.EquipmentModel,

                RentalCompany = item.Rental.RentalCompany,

                RentalAgreementNumber = item.Rental.RentalAgreementNumber,

                ProjectID = assignment?.ProjectID,

                ProjectName = hasAssignmentConflict ? "Assignment Conflict" : assignment?.ProjectName ?? "Unassigned",

                CrewType = assignment?.CrewType ?? "—",

                HasAssignmentConflict = hasAssignmentConflict,

                StartDate = item.Rental.StartDate,

                EndDate = item.Rental.EndDate,

                RentalStatus = _rentalStatusService.GetRentalStatus(item.Rental.EndDate),

                EngineStatus = item.Equipment.EngineStatus,

                TotalEngineHours = item.Equipment.TotalEngineHours
            });
        }

        // SEARCH

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim();

            HeavyRentals = HeavyRentals
                .Where(r =>
                    Matches(r.EquipmentNumber, search) ||
                    Matches(r.EquipmentType, search) ||
                    Matches(r.EquipmentModel, search) ||
                    Matches(r.RentalCompany, search) ||
                    Matches(r.RentalAgreementNumber, search) ||
                    Matches(r.ProjectName, search))
                .ToList();
        }

        // PROJECT FILTER

        if (ProjectFilter.HasValue)
        {
            HeavyRentals = HeavyRentals.Where(r => !r.HasAssignmentConflict && (ProjectFilter.Value == 0 ? r.ProjectID == null : r.ProjectID == ProjectFilter.Value)).ToList();
        }

        // CREW FILTER

        if (!string.IsNullOrWhiteSpace(CrewFilter))
        {
            HeavyRentals = HeavyRentals.Where(r => string.Equals(r.CrewType, CrewFilter, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        HeavyRentals = HeavyRentals.OrderBy(r => r.EquipmentNumber).ToList();
    }

    // SMALL RENTAL RETRIEVAL

    private async Task LoadSmallRentalsAsync()
    {
        var rentals = await _context.SmallRental.AsNoTracking().Where(r => r.EndDate == null).ToListAsync();

        var rentalIDs = rentals.Select(r => r.SmallRentalID).ToList();

        // RETRIEVE CURRENT PROJECT ASSIGNMENTS

        var assignments = await (from assignment in _context.SmallRentalAssignment.AsNoTracking()

            join project in _context.Project.AsNoTracking()
                on assignment.ProjectID
                equals project.ProjectID
            where assignment.RemovedDate == null && rentalIDs.Contains(assignment.SmallRentalID)

            select new
            {
                assignment.SmallRentalID,
                assignment.ProjectID,
                project.ProjectName,
                assignment.CrewType,
                assignment.AssignedDate
            })
            .ToListAsync();

        var assignmentLookup = assignments.ToLookup(a => a.SmallRentalID);

        foreach (var rental in rentals)
        {
            var currentAssignments = assignmentLookup[rental.SmallRentalID].ToList();

            bool hasAssignmentConflict = currentAssignments.Count > 1;

            var assignment = currentAssignments.Count == 1 ? currentAssignments[0] : null;

            SmallRentals.Add(new SmallRentalRow
            {
                SmallRentalID = rental.SmallRentalID,

                RentalNumber = rental.RentalNumber,

                EquipmentType = rental.EquipmentType,

                EquipmentModel = rental.EquipmentModel,

                RentalCompany = rental.RentalCompany,

                RentalAgreementNumber = rental.RentalAgreementNumber,

                ProjectID = assignment?.ProjectID,

                ProjectName = hasAssignmentConflict ? "Assignment Conflict" : assignment?.ProjectName ?? "Unassigned",

                CrewType = assignment?.CrewType ?? "—",

                HasAssignmentConflict = hasAssignmentConflict,

                StartDate = rental.StartDate,

                EndDate = rental.EndDate,

                RentalStatus = _rentalStatusService.GetRentalStatus(rental.EndDate)
            });
        }

        // SEARCH

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            string search = SearchString.Trim();

            SmallRentals = SmallRentals
                .Where(r =>
                    Matches(r.RentalNumber, search) ||
                    Matches(r.EquipmentType, search) ||
                    Matches(r.EquipmentModel, search) ||
                    Matches(r.RentalCompany, search) ||
                    Matches(r.RentalAgreementNumber, search) ||
                    Matches(r.ProjectName, search))
                .ToList();
        }

        // PROJECT FILTER

        if (ProjectFilter.HasValue)
        {
            SmallRentals = SmallRentals.Where(r => !r.HasAssignmentConflict &&(ProjectFilter.Value == 0 ? r.ProjectID == null : r.ProjectID == ProjectFilter.Value)).ToList();
        }

        // CREW FILTER

        if (!string.IsNullOrWhiteSpace(CrewFilter))
        {
            SmallRentals = SmallRentals.Where(r => string.Equals(r.CrewType, CrewFilter, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        SmallRentals = SmallRentals.OrderBy(r => r.RentalNumber).ToList();
    }

    // SEARCH HELPER

    private static bool Matches(string? value, string search)
    {
        return value?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
    }

    // HEAVY RENTAL TABLE MODEL

    public class HeavyRentalRow
    {
        public int RentalEquipmentID {get; set;}
        public int EquipmentID {get; set;}
        public string EquipmentNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string EquipmentModel {get; set;} = string.Empty;
        public string RentalCompany {get; set;} = string.Empty;
        public string? RentalAgreementNumber {get; set;}
        public int? ProjectID {get; set;}
        public string ProjectName {get; set;} = string.Empty;
        public string CrewType {get; set;} = string.Empty;
        public bool HasAssignmentConflict {get; set;}
        public DateTime StartDate {get; set;}
        public DateTime? EndDate {get; set;}
        public string RentalStatus {get; set;} = string.Empty;
        public string EngineStatus {get; set;} = string.Empty;
        public double TotalEngineHours {get; set;}
    }

    // SMALL RENTAL TABLE MODEL

    public class SmallRentalRow
    {
        public int SmallRentalID {get; set;}
        public string RentalNumber {get; set;} = string.Empty;
        public string EquipmentType {get; set;} = string.Empty;
        public string? EquipmentModel {get; set;}
        public string RentalCompany {get; set;} = string.Empty;
        public string? RentalAgreementNumber {get; set;}
        public int? ProjectID {get; set;}
        public string ProjectName {get; set;} = string.Empty;
        public string CrewType {get; set;} = string.Empty;
        public bool HasAssignmentConflict {get; set;}
        public DateTime StartDate {get; set;}
        public DateTime? EndDate {get; set;}
        public string RentalStatus {get; set;} = string.Empty;
    }
}