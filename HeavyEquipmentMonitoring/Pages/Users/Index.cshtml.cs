using HeavyEquipmentMonitoring.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Users;

[Authorize(Roles = "Admin,Office Staff,Supervisor")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _context;
    public IndexModel(ApplicationDbContext context)
    {
        _context = context;
    }

    // USER MANAGEMENT PERMISSIONS

    public bool CanManageUsers => User.IsInRole("Admin");

    // SUMMARY CARDS

    public int TotalUsers {get; private set;}
    public int TotalAdmins {get; private set;}
    public int TotalOfficeStaff {get; private set;}
    public int TotalSupervisors {get; private set;}
    public int TotalMechanics {get; private set;}
    public int TotalOperators {get; private set;}
    public int MatchingUsers => UserList.Count;

    // SEARCH AND FILTER

    [BindProperty(SupportsGet = true)]
    public string? SearchString {get; set;}

    [BindProperty(SupportsGet = true)]
    public string? RoleFilter {get; set;}
    public List<string> AvailableRoles {get;} = new()
    {
        "Admin",
        "Office Staff",
        "Supervisor",
        "Mechanic",
        "Operator"
    };

    // USER DIRECTORY

    public List<UserDirectoryRow> UserList { get; private set; } = new();
    public async Task OnGetAsync()
    {
        SearchString = SearchString?.Trim();

        RoleFilter = RoleFilter?.Trim();

        if (!AvailableRoles.Contains(RoleFilter ?? ""))
        {
            RoleFilter = "All";
        }

        // Retrieve users that have not been removed

        var users = await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDeleted)
            .Select(u => new UserDirectoryRow
            {
                UserID = u.Id,
                FirstName = u.FirstName,
                LastName = u.LastName,
                Email = u.Email ?? string.Empty
            })
            .ToListAsync();

        // Retrieve assigned user roles

        var userRoles = await (
            from userRole in _context.UserRoles.AsNoTracking()

            join role in _context.Roles.AsNoTracking()
                on userRole.RoleId equals role.Id

            join user in _context.Users.AsNoTracking()
                on userRole.UserId equals user.Id

            where !user.IsDeleted

            select new
            {
                userRole.UserId,
                RoleName = role.Name
            }
        ).ToListAsync();

        // Group roles by user

        var roleLookup = userRoles
            .Where(r => !string.IsNullOrWhiteSpace(r.RoleName))
            .GroupBy(r => r.UserId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(r => r.RoleName!)
                    .Distinct()
                    .OrderBy(r => r)
                    .ToList()
            );

        // Attach roles to user records

        foreach (var user in users)
        {
            if (roleLookup.TryGetValue(
                user.UserID,
                out var roles))
            {
                user.Roles = roles;
            }
        }

        // SUMMARY COUNTS

        TotalUsers = users.Count;

        TotalAdmins = users.Count(u => u.Roles.Contains("Admin"));

        TotalOfficeStaff = users.Count(u => u.Roles.Contains("Office Staff"));

        TotalSupervisors = users.Count(u => u.Roles.Contains("Supervisor"));

        TotalMechanics = users.Count(u => u.Roles.Contains("Mechanic"));

        TotalOperators = users.Count(u => u.Roles.Contains("Operator"));

        // APPLY SEARCH FILTER

        IEnumerable<UserDirectoryRow> filteredUsers = users;

        if (!string.IsNullOrWhiteSpace(SearchString))
        {
            filteredUsers = filteredUsers.Where(u => u.FirstName.Contains(SearchString, StringComparison.OrdinalIgnoreCase)

                || u.LastName.Contains(SearchString, StringComparison.OrdinalIgnoreCase)

                || u.FullName.Contains(SearchString, StringComparison.OrdinalIgnoreCase)

                || u.Email.Contains(SearchString, StringComparison.OrdinalIgnoreCase)
            );
        }

        // APPLY ROLE FILTER

        if (RoleFilter != "All")
        {
            filteredUsers = filteredUsers.Where(u => u.Roles.Contains(RoleFilter!));
        }

        // FINAL USER DIRECTORY

        UserList = filteredUsers
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ThenBy(u => u.Email)
            .ToList();
    }

    // USER DIRECTORY ROW

    public class UserDirectoryRow
    {
        public string UserID { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
        public string FullName => $"{FirstName} {LastName}".Trim();
        public string DisplayName =>  string.IsNullOrWhiteSpace(FullName) ? Email : FullName;
        public string DisplayRoles => Roles.Count == 0 ? "No Role Assigned" : string.Join(", ", Roles);
    }
}