using HeavyEquipmentMonitoring.Models;

namespace HeavyEquipmentMonitoring.Services;

public class MaintenanceStatusService
{
    public const double UpcomingThresholdHours = 50;

    // Calculate Remaining Engine Hours

    public double? GetRemainingHours(Maintenance maintenance, double currentEngineHours)
    {
        if (!maintenance.DueEngineHours.HasValue)
        {
            return null;
        }
        return maintenance.DueEngineHours.Value - currentEngineHours;
    }

    // Determine Whether Maintenance Is Open
    public bool IsOpen(Maintenance maintenance)
    {
        return maintenance.Status == "Scheduled" || maintenance.Status == "In Progress";
    }

    // Determine Maintenance Deadline Status
    public string GetDeadlineStatus(Maintenance maintenance, double currentEngineHours)
    {
        if (!IsOpen(maintenance))
        {
            return "Not Applicable";
        }

        double? remainingHours = GetRemainingHours(maintenance, currentEngineHours);

        if (!remainingHours.HasValue)
        {
            return "No Deadline";
        }

        if (remainingHours.Value <= 0)
        {
            return "Overdue";
        }

        if (remainingHours.Value <= UpcomingThresholdHours)
        {
            return "Upcoming";
        }

        return "Scheduled";
    }

    // Determine Upcoming Maintenance

    public bool IsUpcoming(Maintenance maintenance, double currentEngineHours)
    {
        return GetDeadlineStatus(maintenance, currentEngineHours) == "Upcoming";
    }

    // Determine Overdue Maintenance

    public bool IsOverdue(Maintenance maintenance, double currentEngineHours)
    {
        return GetDeadlineStatus(maintenance, currentEngineHours) == "Overdue";
    }

    // Calculate Overdue Engine Hours

    public double GetOverdueHours(Maintenance maintenance, double currentEngineHours)
    {
        if (!IsOverdue(maintenance, currentEngineHours))
        {
            return 0;
        }

        return Math.Max(0, currentEngineHours - maintenance.DueEngineHours!.Value);
    }

    // Determine Dashboard Display Status

    public string GetDisplayStatus(Maintenance maintenance, double currentEngineHours)
    {
        if (maintenance.Status != "Scheduled")
        {
            return maintenance.Status;
        }

        string deadlineStatus = GetDeadlineStatus(maintenance, currentEngineHours);

        if (deadlineStatus == "Upcoming" || deadlineStatus == "Overdue")
        {
            return deadlineStatus;
        }

        return "Scheduled";
    }
}
