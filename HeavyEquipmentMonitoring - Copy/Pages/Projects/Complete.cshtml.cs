using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Projects;

[Authorize]
public class CompleteModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;

    public CompleteModel(ApplicationDbContext context, SimulationClock simulationClock)
    {
        _context = context;
        _simulationClock = simulationClock;
    }

    // PROJECT INFORMATION

    public Project Project {get; set;} = null!;

    // ASSIGNMENT COUNTS

    public int AssignedEquipmentCount {get; set;}
    public int AssignedSmallRentalCount {get; set;}
    public int TotalAssignedEquipmentCount => AssignedEquipmentCount + AssignedSmallRentalCount;

    // COMPLETION PERMISSIONS

    public bool CanManageProject {get; private set;}
    public bool CanComplete {get; set;}
    public string? CompletionError {get; set;}

    // LOAD COMPLETION PAGE

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadProjectAsync(id))
        {
            return NotFound();
        }

        if (Project.ProjectStatus == "Completed")
        {
            return RedirectToPage( "./ArchiveDetails", new { id = Project.ProjectID });
        }

    return Page();
    }

    // CHECK EMPLOYEE PERMISSIONS

    private bool HasCompletionPermission()
    {
        return User.IsInRole("Admin") || User.IsInRole("Supervisor") || User.IsInRole("Office Staff");
    }

    // LOAD PROJECT AND VALIDATE REQUIREMENTS

    private async Task<bool> LoadProjectAsync(int id)
    {
        var project = await _context.Project.FirstOrDefaultAsync(p => p.ProjectID == id);

        if (project == null)
        {
            return false;
        }

        Project = project;

        // COUNT ACTIVE HEAVY EQUIPMENT ASSIGNMENTS

        AssignedEquipmentCount = await _context.ProjectEquipment.CountAsync(pe => pe.ProjectID == id && pe.RemovedDate == null);

        // COUNT ACTIVE SMALL RENTAL ASSIGNMENTS

        AssignedSmallRentalCount = await _context.SmallRentalAssignment.CountAsync(a => a.ProjectID == id && a.RemovedDate == null);

        // CHECK EMPLOYEE PERMISSIONS

        CanManageProject = HasCompletionPermission();

        // RESET COMPLETION VALIDATION

        CanComplete = false;

        CompletionError = null;

        // VERIFY PROJECT STATUS

        if (Project.ProjectStatus != "Active")
        {
            CompletionError = "Only active projects can be completed.";
        }

        // VERIFY BOTH ASSIGNMENT TYPES

        else if (AssignedEquipmentCount > 0 && AssignedSmallRentalCount > 0)
        {
            CompletionError = "All heavy equipment and small rentals " + "must be removed or transferred before " + "completing this project.";
        }

        // VERIFY HEAVY EQUIPMENT

        else if (AssignedEquipmentCount > 0)
        {
            CompletionError = "All heavy equipment must be removed " + "or transferred before completing this project.";
        }

        // VERIFY SMALL RENTALS

        else if (AssignedSmallRentalCount > 0)
        {
            CompletionError = "All small rental equipment must be removed " + "or transferred before completing this project.";
        }

        // VERIFY COMPLETION DATE

        else if (Project.StartDate.Date > _simulationClock.LocalNow.Date)
        {
            CompletionError = "The completion date cannot precede " + "the start date.";
        }

        // ALL OPERATIONAL REQUIREMENTS SATISFIED

        else
        {
            CanComplete = true;
        }

        return true;
    }

    // COMPLETE PROJECT

    public async Task<IActionResult> OnPostAsync(int id)
    {
        // RESTRICT DATABASE-CHANGING ACTION

        if (!HasCompletionPermission())
        {
            return Forbid();
        }

        try
        {
            // BEGIN DATABASE TRANSACTION

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // REVALIDATE ALL COMPLETION REQUIREMENTS

            if (!await LoadProjectAsync(id))
            {
                return NotFound();
            }

            if (!CanComplete)
            {
                return Page();
            }

            // CAPTURE COMPLETION DATE

            DateTime completionDate = _simulationClock.LocalNow.Date;

            if (completionDate < Project.StartDate.Date)
            {
                CanComplete = false;

                CompletionError = "The completion date cannot precede " + "the start date.";

                return Page();
            }

            // MARK PROJECT AS COMPLETED

            Project.ProjectStatus = "Completed";

            // RECORD COMPLETION DATE

            Project.EndDate = completionDate;

            // SAVE PROJECT CHANGES

            await _context.SaveChangesAsync();

            // COMMIT TRANSACTION

            await transaction.CommitAsync();

            // SUCCESS NOTIFICATION

            TempData["SuccessMessage"] = $"Project {Project.ProjectName} " + "was successfully completed.";

            return RedirectToPage("./ArchiveDetails", new { id = Project.ProjectID });
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is System.Data.Common.DbException)
            {
            _context.ChangeTracker.Clear();

            if (!await LoadProjectAsync(id))
            {
                return NotFound();
            }

            ModelState.AddModelError(string.Empty, "The project could not be completed. " + "Please refresh the page and try again.");

            return Page();
        }
    }
}
