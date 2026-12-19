using Library.Modules.Core.Circulation.Contracts;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Library.Web.BackgroundJobs;

public class PreOrderReminderWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PreOrderReminderWorker> _logger;

    public PreOrderReminderWorker(IServiceScopeFactory scopeFactory, ILogger<PreOrderReminderWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                var processed = await sender.Send(new ProcessPreOrderRemindersCommand(), stoppingToken);
                if (processed > 0)
                {
                    _logger.LogInformation("Pre-order reminder check processed {Count} items.", processed);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during pre-order reminder check.");
            }

            await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
        }
    }
}

