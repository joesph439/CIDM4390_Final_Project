using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Projects;

public class CompleteModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _simulationClock;
    public CompleteModel(ApplicationDbContext context, SimulationClock simulationClock)
    {
        _context = context;
        _simulationClock = simulationClock;
    }

    public Project Project {get; set;} = null!;
    public int AssignedEquipmentCount {get; set;}
    public bool CanComplete {get; set;}
    public string? CompletionError {get; set;}
    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadProjectAsync(id))
        {
            return NotFound();
        }

        return Page();
    }

    private async Task<bool> LoadProjectAsync(int id)
    {
        var project = await _context.Project.FirstOrDefaultAsync(p => p.ProjectID == id);

        if (project == null)
        {
            return false;
        }

        Project = project;

        AssignedEquipmentCount = await _context.ProjectEquipment.CountAsync(pe =>
                pe.ProjectID == id &&
                pe.RemovedDate == null);

        CanComplete = false;

        CompletionError = null;

        if (Project.ProjectStatus != "Active")
        {
            CompletionError = "Only active projects can be completed.";
        }
        else if (AssignedEquipmentCount > 0)
        {
            CompletionError = "All equipment must be removed from the project " + "before completing it.";
        }
        else if (Project.StartDate.Date > _simulationClock.LocalNow.Date)
        {
            CompletionError = "The completion date cannot precede the start date.";
        }
        else
        {
            CanComplete = true;
        }

        return true;
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        if (!await LoadProjectAsync(id))
        {
            return NotFound();
        }

        if (!CanComplete)
        {
            return Page();
        }

        // Mark the project as completed

        Project.ProjectStatus = "Completed";

        // Record the completion date

        Project.EndDate = _simulationClock.LocalNow.Date;

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return RedirectToPage("./Details", new { id = Project.ProjectID });
    }
}
