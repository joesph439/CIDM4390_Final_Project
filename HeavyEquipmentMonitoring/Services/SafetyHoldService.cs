using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Services;

public class SafetyHoldService
{
    private readonly ApplicationDbContext _context;
    private readonly SimulationClock _clock;
    public const string SafetyArchiveReason = "Safety hold: High/Critical alert";

    public SafetyHoldService(ApplicationDbContext context, SimulationClock clock)
    {
        _context = context;
        _clock = clock;
    }

    // IDENTIFY UNRESOLVED SAFETY ALERTS

    public static IQueryable<Alert> OpenSafetyAlerts(
        ApplicationDbContext context)
    {
        return context.Alert.Where(a => a.ResolvedAt == null &&(a.Severity == "High" || a.Severity == "Critical"));
    }

    // GENERATE SAFETY ALERTS FROM INSPECTIONS

    public async Task RecordInspectionAlertsAsync(Inspection inspection, Equipment equipment, IEnumerable<DailyInspection> checklist, DateTime now)
    {
        if (_context.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("Safety alerts require an active transaction.");
        }

        var defects = checklist.Where(d =>d.Status == "Attention" && (d.Severity == "High" || d.Severity == "Critical")).ToList();

        if (defects.Count == 0)
        {
            return;
        }

        // PREVENT DUPLICATE ALERTS

        var existingDailyIDs = await _context.Alert
            .Where(a => a.InspectionID == inspection.InspectionID && a.DailyID.HasValue)
            .Select(a => a.DailyID!.Value)
            .ToListAsync();

        var newDefects = defects.Where(d => !existingDailyIDs.Contains(d.DailyID)).ToList();

        if (newDefects.Count == 0)
        {
            return;
        }

        // SAVE EACH REPORTED DEFECT

        foreach (var defect in newDefects)
        {
            _context.Alert.Add(new Alert
            {
                EquipmentID = equipment.EquipmentID,

                InspectionID = inspection.InspectionID,

                DailyID = defect.DailyID,

                AlertCode = defect.Severity == "Critical" ? "INSP-CRITICAL" : "INSP-HIGH",

                Severity = defect.Severity,

                Message = $"{defect.CheckListItem}: {defect.Notes}",

                CreatedAt = inspection.CompletedAt ?? now
            });
        }

        // PRESERVE THE FAILED INSPECTION

        inspection.HasCriticalDefect = true;

        inspection.Status = "Failed";

        inspection.ReviewStatus = "Not Required";

        // ARCHIVE ACTIVE EQUIPMENT

        if (!equipment.IsSold && !equipment.IsReturnedRental && !equipment.IsOutOfService)
        {
            await PlaceOnSafetyHoldAsync(equipment, now);
        }
    }

    // PLACE EQUIPMENT ON SAFETY HOLD

    private async Task PlaceOnSafetyHoldAsync(Equipment equipment, DateTime now)
    {
        // STOP SIMULATED EQUIPMENT OPERATIONS

        equipment.EngineStatus = "Off";

        equipment.EngineStartedAt = null;

        if (!equipment.EngineStatusChangedAt.HasValue || equipment.EngineStatusChangedAt.Value <= now)
        {
            equipment.EngineStatusChangedAt = now;
        }

        if (!equipment.LastTelemetryAt.HasValue || equipment.LastTelemetryAt.Value <= now)
        {
            equipment.LastTelemetryAt = now;
        }

        equipment.IsManualOverride = false;

        equipment.ManualOverrideAt = null;

        equipment.NextEngineTransitionAt = null;

        // ARCHIVE EQUIPMENT

        equipment.IsOutOfService = true;

        equipment.OutOfServiceDate = now;

        equipment.ArchiveReason = SafetyArchiveReason;

        // CLOSE ACTIVE OPERATOR SESSIONS

        var sessions = await _context.EquipmentSession.Where(s => s.EquipmentID == equipment.EquipmentID && s.EndTime == null).ToListAsync();

        foreach (var session in sessions)
        {
            if (session.StartTime != default &&
                session.StartTime <= now &&
                session.StartEngineHour <= equipment.TotalEngineHours)
            {
                session.EndTime = now;

                session.EndEngineHour = equipment.TotalEngineHours;
            }
        }

        // REMOVE EQUIPMENT FROM ACTIVE PROJECT ASSIGNMENTS
        // KEEP ALL ASSIGNMENT HISTORY

        var assignments = await _context.ProjectEquipment
            .Where(a => a.EquipmentID == equipment.EquipmentID &&  a.RemovedDate == null)
            .ToListAsync();

        foreach (var assignment in assignments)
        {
            if (assignment.AssignedDate != default &&  assignment.AssignedDate <= now)
            {
                assignment.RemovedDate = now;
            }
        }
    }

    // MECHANIC SIGN-OFF RESULT

    public record ResolutionResult(bool Success, string Message);

    // RESOLVE SAFETY ALERT

    public async Task<ResolutionResult> ResolveAsync( int alertID, string mechanicUserID, string? resolutionNotes, bool confirmed)
    {
        resolutionNotes = resolutionNotes?.Trim();

        if (!confirmed || string.IsNullOrWhiteSpace(resolutionNotes) || resolutionNotes.Length > 2000)
        {
            return new ResolutionResult(false, "Corrective action notes and confirmation are required.");
        }

        _context.ChangeTracker.Clear();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // VERIFY MECHANIC AUTHORIZATION

        bool isMechanic = await
        (
            from user in _context.Users.AsNoTracking()

            join membership in _context.UserRoles.AsNoTracking()
                on user.Id equals membership.UserId

            join role in _context.Roles.AsNoTracking()
                on membership.RoleId equals role.Id

            where user.Id == mechanicUserID
                && !user.IsDeleted
                && user.EmailConfirmed
                && user.PasswordHash != null
                && user.PasswordHash != ""
                && role.NormalizedName == "MECHANIC"

            select user.Id

        ).AnyAsync();

        if (!isMechanic)
        {
            return new ResolutionResult(false, "Only an authorized mechanic can sign off.");
        }

        // LOAD UNRESOLVED SAFETY ALERT

        var alert = await OpenSafetyAlerts(_context).FirstOrDefaultAsync(a => a.AlertID == alertID);

        if (alert == null)
        {
            return new ResolutionResult(false, "This alert is unavailable or already resolved.");
        }

        var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == alert.EquipmentID);

        if (equipment == null)
        {
            return new ResolutionResult(false, "Equipment could not be found.");
        }

        DateTime now = _clock.UtcNowSeconds;

        if (now < alert.CreatedAt)
        {
            return new ResolutionResult(false, "The resolution timestamp cannot precede the alert.");
        }

        // CHECK OTHER UNRESOLVED SAFETY ALERTS

        bool hasOtherSafetyAlerts = await OpenSafetyAlerts(_context).AnyAsync(a => a.EquipmentID == equipment.EquipmentID && a.AlertID != alert.AlertID);

        bool canRestore =
            !hasOtherSafetyAlerts &&
            equipment.IsOutOfService &&
            equipment.ArchiveReason == SafetyArchiveReason &&
            !equipment.IsSold &&
            !equipment.IsReturnedRental;

        // VERIFY RESTORATION REQUIREMENTS

        if (canRestore)
        {
            bool activeAssignments = await _context.ProjectEquipment.AnyAsync(a => a.EquipmentID == equipment.EquipmentID &&  a.RemovedDate == null);

            bool activeSessions = await _context.EquipmentSession.AnyAsync(s => s.EquipmentID == equipment.EquipmentID && s.EndTime == null);

            if (activeAssignments ||
                activeSessions ||
                equipment.EngineStatus != "Off" ||
                equipment.EngineStartedAt.HasValue ||
                (equipment.LastTelemetryAt.HasValue && equipment.LastTelemetryAt.Value > now) ||
                (equipment.EngineStatusChangedAt.HasValue && equipment.EngineStatusChangedAt.Value > now))
            {
                return new ResolutionResult(false, "Equipment has conflicting operational records. " + "Correct those records before restoration.");
            }

            if (equipment.OwnershipType == "Rental")
            {
                int activeRentals = await _context.RentalEquipment.CountAsync(r => r.EquipmentID == equipment.EquipmentID && r.EndDate == null);

                if (activeRentals != 1)
                {
                    return new ResolutionResult(false, "The equipment does not have a valid active rental agreement.");
                }
            }
        }

        // RECORD PERMANENT MECHANIC SIGN-OFF

        alert.ResolvedAt = now;

        alert.ResolvedByUserID = mechanicUserID;

        alert.ResolutionNotes = resolutionNotes;

        // RESTORE AFTER ALL SAFETY ALERTS ARE RESOLVED

        if (canRestore)
        {
            equipment.IsOutOfService = false;

            equipment.OutOfServiceDate = null;

            equipment.ArchiveReason = null;

            equipment.EngineStatus = "Off";

            equipment.EngineStartedAt = null;

            equipment.EngineStatusChangedAt = now;

            equipment.LastTelemetryAt = now;
        }

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        if (canRestore)
        {
            return new ResolutionResult(true, "All safety alerts have been resolved. " + "Equipment restored to standby.");
        }

        return new ResolutionResult(true, hasOtherSafetyAlerts ? "Alert resolved. Other safety alerts remain open." : "Alert resolved. Existing equipment archive status retained.");
    }

    // IMPORT PREVIOUSLY SUBMITTED PENDING SAFETY INSPECTIONS

    public async Task ImportLegacySafetyAlertsAsync()
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var inspections = await _context.Inspection
            .Where(i =>
                i.Status == "Pending Review" &&
                i.CompletedAt != null &&
                i.SignatureConfirmed &&
                _context.DailyInspection.Any(d =>
                    d.InspectionID == i.InspectionID &&
                    d.Status == "Attention" &&
                    (d.Severity == "High" || d.Severity == "Critical")))
            .ToListAsync();

        DateTime now = _clock.UtcNowSeconds;

        foreach (var inspection in inspections)
        {
            var equipment = await _context.Equipment.FirstOrDefaultAsync(e => e.EquipmentID == inspection.EquipmentID);

            if (equipment == null || equipment.IsSold || equipment.IsReturnedRental)
            {
                continue;
            }

            var checklist = await _context.DailyInspection.Where(d => d.InspectionID == inspection.InspectionID).ToListAsync();

            await RecordInspectionAlertsAsync(inspection, equipment, checklist, now);
        }

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();
    }
}