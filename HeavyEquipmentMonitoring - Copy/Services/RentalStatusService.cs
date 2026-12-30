using System;

namespace HeavyEquipmentMonitoring.Services
{
    public class RentalStatusService
    {
        private readonly SimulationClock _clock;
        public RentalStatusService(SimulationClock clock)
        {
            _clock = clock;
        }
        public string GetRentalStatus(DateTime? endDate)
        {
            return endDate.HasValue ? "Returned": "Active";
        }
        public bool IsActive(DateTime? endDate)
        {
            return !endDate.HasValue;
        }
        public bool IsReturned(DateTime? endDate)
        {
            return endDate.HasValue;
        }

        // RENTAL DURATION

        public TimeSpan GetRentalDuration(DateTime startDate, DateTime? endDate)
        {
            DateTime effectiveEndDate = endDate ?? _clock.UtcNow;

            if (effectiveEndDate < startDate)
            {
                throw new ArgumentException("End date cannot be earlier than start date.");
            }

            return effectiveEndDate - startDate;
        }

        public double GetDaysRented(DateTime startDate, DateTime? endDate)
        {
            return GetRentalDuration(startDate, endDate).TotalDays;
        }

        public string GetFormattedDuration(DateTime startDate, DateTime? endDate)
        {
            TimeSpan duration = GetRentalDuration(startDate, endDate);

            return $"{duration.Days}d " +
                   $"{duration.Hours}h " +
                   $"{duration.Minutes}m " +
                   $"{duration.Seconds}s";
        }

        // RENTAL DATE VALIDATION

        public bool AreRentalDatesValid( DateTime startDate, DateTime? endDate)
        {
            DateTime now = _clock.UtcNow;

            if (startDate == default || startDate > now)
            {
                return false;
            }

            if (endDate.HasValue)
            {
                if (endDate.Value < startDate ||
                    endDate.Value > now)
                {
                    return false;
                }
            }

            return true;
        }
    }
}