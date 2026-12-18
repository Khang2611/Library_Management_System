using Library.Modules.Core.Policy.Contracts;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Library.Web.BackgroundJobs;

public class PolicyActivationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PolicyActivationWorker> _logger;

    public PolicyActivationWorker(IServiceScopeFactory scopeFactory, ILogger<PolicyActivationWorker> logger)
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
                var appliedCount = await sender.Send(new ApplyDuePolicyVersionsCommand(), stoppingToken);

                if (appliedCount > 0)
                {
                    _logger.LogInformation("Policy activation: {Count} policy version(s) applied and notified.", appliedCount);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during policy activation check.");
            }

            await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
        }
    }
}

