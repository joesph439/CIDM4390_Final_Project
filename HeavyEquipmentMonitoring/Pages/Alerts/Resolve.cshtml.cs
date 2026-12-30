using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Pages.Alerts;

[Authorize]
public class ResolveModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly SafetyHoldService _safetyHoldService;
    public ResolveModel(ApplicationDbContext context, SafetyHoldService safetyHoldService)
    {
        _context = context;
        _safetyHoldService = safetyHoldService;
    }

    public Alert AlertRecord {get; set;} = new();
    public HeavyEquipmentMonitoring.Models.Equipment EquipmentRecord {get; set;} = new();
    public string ResolvedByName {get; set;} = "—";
    public bool CanResolve => User.IsInRole("Mechanic") && !AlertRecord.ResolvedAt.HasValue;

    [BindProperty]
    public ResolutionInput Input {get; set;} = new();

    public class ResolutionInput
    {
        [Required(ErrorMessage = "Enter corrective action notes.")]
        [StringLength(2000)]
        public string ResolutionNotes {get; set;} = string.Empty;
        public bool Confirmed {get; set;}
    }

    // LOAD ALERT INFORMATION

    private async Task<bool> LoadAlertAsync(int id)
    {
        var alert = await _context.Alert.AsNoTracking().FirstOrDefaultAsync(a => a.AlertID == id && (a.Severity == "High" || a.Severity == "Critical"));

        if (alert == null)
        {
            return false;
        }

        var equipment = await _context.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.EquipmentID == alert.EquipmentID);

        if (equipment == null)
        {
            return false;
        }

        AlertRecord = alert;

        EquipmentRecord = equipment;

        if (!string.IsNullOrWhiteSpace(alert.ResolvedByUserID))
        {
            var mechanic = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == alert.ResolvedByUserID);

            if (mechanic != null)
            {
                ResolvedByName = $"{mechanic.FirstName} {mechanic.LastName}".Trim();

                if (string.IsNullOrWhiteSpace(ResolvedByName))
                {
                    ResolvedByName = mechanic.UserName ?? "Unknown";
                }
            }
        }

        return true;
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAlertAsync(id))
        {
            return NotFound();
        }

        return Page();
    }

    // SIGN OFF ALERT

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (!User.IsInRole("Mechanic"))
        {
            return Forbid();
        }

        if (!await LoadAlertAsync(id))
        {
            return NotFound();
        }

        string? mechanicUserID = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(mechanicUserID))
        {
            return Challenge();
        }

        if (!Input.Confirmed)
        {
            ModelState.AddModelError("Input.Confirmed", "Confirm the corrective action before signing off.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await _safetyHoldService.ResolveAsync(id, mechanicUserID, Input.ResolutionNotes, Input.Confirmed);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);

            await LoadAlertAsync(id);

            return Page();
        }

        TempData["SuccessMessage"] = result.Message;

        return RedirectToPage("./Index");
    }

    public string FormatDateTime(DateTime? timestamp)
    {
        if (!timestamp.HasValue)
        {
            return "—";
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        DateTime utc = DateTime.SpecifyKind(timestamp.Value, DateTimeKind.Utc);

        DateTime central = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);

        string abbreviation = zone.IsDaylightSavingTime(new DateTimeOffset(utc)) ? "CDT" : "CST";

        return $"{central:MM/dd/yyyy hh:mm:ss tt} {abbreviation}";
    }
}