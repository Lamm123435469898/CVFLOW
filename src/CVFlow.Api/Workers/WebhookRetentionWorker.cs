using CVFlow.Infrastructure.Automation;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CVFlow.Api.Workers;

public class WebhookRetentionWorker : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly N8nOptions _options;
    private readonly ILogger<WebhookRetentionWorker> _logger;

    public WebhookRetentionWorker(IServiceProvider services, IOptions<N8nOptions> options, ILogger<WebhookRetentionWorker> logger)
    {
        _services = services;
        _options = options.Value;
        _logger = logger;
        if (_options.CleanupInterval <= TimeSpan.Zero) throw new InvalidOperationException("CleanupInterval must be positive.");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_options.CleanupInterval, stoppingToken);
                using var scope = _services.CreateScope();
                await DeleteExpiredAsync(scope.ServiceProvider.GetRequiredService<CVFlowDbContext>(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Webhook retention cleanup failed.");
                try { await Task.Delay(_options.CleanupInterval, stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            }
        }
    }

    public static Task<int> DeleteExpiredAsync(CVFlowDbContext context, CancellationToken token) =>
        context.Database.ExecuteSqlRawAsync("DELETE FROM processed_webhook_events WHERE processed_at < NOW() - INTERVAL '24 hours'", token);
}

