using HeavyEquipmentMonitoring.Models;

namespace HeavyEquipmentMonitoring.Services;

public class MaintenanceStatusService
{
    public const double UpcomingThresholdHours = 50;
    public double? GetRemainingHours(Maintenance maintenance, double currentEngineHours)
    {
        if (!maintenance.DueEngineHours.HasValue)
        {
            return null;
        }

        return maintenance.DueEngineHours.Value - currentEngineHours;
    }
    public string GetDisplayStatus(Maintenance maintenance, double currentEngineHours)
    {
        // Preserve workflow statuses

        if (maintenance.Status != "Scheduled")
        {
            return maintenance.Status;
        }

        // Calculate remaining engine hours

        double? remainingHours = GetRemainingHours(maintenance, currentEngineHours);

        if (!remainingHours.HasValue)
        {
            return "Scheduled";
        }

        // Maintenance deadline reached

        if (remainingHours.Value <= 0)
        {
            return "Overdue";
        }

        // Maintenance deadline approaching

        if (remainingHours.Value <= UpcomingThresholdHours)
        {
            return "Upcoming";
        }

        return "Scheduled";
    }
}
