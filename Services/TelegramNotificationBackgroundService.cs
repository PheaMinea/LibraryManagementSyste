using Microsoft.Extensions.DependencyInjection;

namespace LibraryManagementSystem.Services;

public sealed class TelegramNotificationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TelegramNotificationBackgroundService> _logger;

    public TelegramNotificationBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<TelegramNotificationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var notifications = scope.ServiceProvider.GetRequiredService<ITelegramNotificationService>();
                await notifications.QueueOverdueNotificationsAsync(stoppingToken);
                await notifications.ProcessPendingNotificationsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                _logger.LogWarning("Telegram notification processing failed; it will be retried.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}