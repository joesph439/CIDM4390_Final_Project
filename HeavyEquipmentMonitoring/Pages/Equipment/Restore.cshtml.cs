using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;

namespace HeavyEquipmentMonitoring.Pages.Equipment;

public class RestoreModel : PageModel
{
    private readonly ApplicationDbContext _context;
    public RestoreModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public HeavyEquipmentMonitoring.Models.Equipment Equipment {get; set;} = new();

    // LOAD RESTORE PAGE

    public async Task<IActionResult> OnGetAsync(int id)
    {
        // RETRIEVE EQUIPMENT

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == id);

        // VALIDATE EQUIPMENT

        if (equipment == null || equipment.IsSold || !equipment.IsOutOfService)
        {
            return NotFound();
        }

        // CHECK FOR SAFETY HOLD

        bool hasSafetyHold = equipment.ArchiveReason == SafetyHoldService.SafetyArchiveReason || await SafetyHoldService.OpenSafetyAlerts(_context).AnyAsync(a => a.EquipmentID == id);

        if (hasSafetyHold)
        {
            return RedirectToPage("/Alerts/Index", new
            {
                StatusFilter = "Holds",
                SearchString = equipment.EquipmentNumber
            });
        }

        Equipment = equipment;

        return Page();
    }

    // RESTORE EQUIPMENT

    public async Task<IActionResult> OnPostAsync(int id)
    {
        // BEGIN DATABASE TRANSACTION

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // RETRIEVE EQUIPMENT

        var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == id);

        // VALIDATE EQUIPMENT

        if (equipment == null || equipment.IsSold || !equipment.IsOutOfService)
        {
            return NotFound();
        }

        // PREVENT BYPASSING SAFETY HOLDS

        bool hasSafetyHold = equipment.ArchiveReason == SafetyHoldService.SafetyArchiveReason || await SafetyHoldService.OpenSafetyAlerts(_context).AnyAsync(a => a.EquipmentID == id);

        if (hasSafetyHold)
        {
            return RedirectToPage("/Alerts/Index", new
            {
                StatusFilter = "Holds",
                SearchString = equipment.EquipmentNumber
            });
        }

        Equipment = equipment;

        // CHECK ACTIVE PROJECT ASSIGNMENTS

        bool isAssigned = await _context.ProjectEquipment.AnyAsync(pe => pe.EquipmentID == id && pe.RemovedDate == null);

        if (isAssigned)
        {
            ModelState.AddModelError(string.Empty, "Equipment cannot be restored with an active project assignment.");

            return Page();
        }

        // CHECK ACTIVE OPERATING SESSIONS

        bool hasActiveSession = await _context.EquipmentSession.AnyAsync(es => es.EquipmentID == id && es.EndTime == null);

        if (hasActiveSession)
        {
            ModelState.AddModelError(string.Empty, "Equipment cannot be restored with an active operating session.");

            return Page();
        }

        // RESTORE EQUIPMENT TO ACTIVE INVENTORY

        equipment.IsOutOfService = false;

        equipment.OutOfServiceDate = null;

        equipment.ArchiveReason = null;

        equipment.EngineStatus = "Off";

        // SAVE AND COMMIT

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return RedirectToPage("./Standby");
    }
}