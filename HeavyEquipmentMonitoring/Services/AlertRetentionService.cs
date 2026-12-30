using HeavyEquipmentMonitoring.Data;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Services;

public class AlertRetentionService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SimulationClock _clock;
    private readonly ILogger<AlertRetentionService> _logger;
    private const int RetentionDays = 60;
    public AlertRetentionService(IServiceScopeFactory scopeFactory, SimulationClock clock, ILogger<AlertRetentionService> logger)
    {
        _scopeFactory = scopeFactory;
        _clock = clock;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        try
        {
            do
            {
                if (!_clock.IsInitialized)
                {
                    continue;
                }

                try
                {
                    await DeleteExpiredAlertsAsync(stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Monitor alert cleanup failed.");
                }

            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal application shutdown
        }
    }

    // DELETE EXPIRED MONITOR ALERTS

    private async Task DeleteExpiredAlertsAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        DateTime cutoff = _clock.UtcNowSeconds.AddDays(-RetentionDays);

        int deletedAlerts = await context.Alert.Where(a => a.Severity == "Monitor" &&  a.CreatedAt <= cutoff).ExecuteDeleteAsync(cancellationToken);

        if (deletedAlerts > 0)
        {
            _logger.LogInformation("Deleted {Count} expired monitor alerts.", deletedAlerts);
        }
    }
}