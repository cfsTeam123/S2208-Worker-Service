using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VerticalLiftWorker.Schedular;

public sealed class BackgorundProcess : BackgroundService
{
    private readonly ILogger<BackgorundProcess> _logger;
    private readonly TaskScheduler _taskScheduler;

    public BackgorundProcess(
        ILogger<BackgorundProcess> logger,
        TaskScheduler taskScheduler)
    {
        _logger = logger;
        _taskScheduler = taskScheduler;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation("Background process started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
               await _taskScheduler.ProcessTask();

                await Task.Delay(
                    TimeSpan.FromSeconds(1),
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "An error occurred in the background process.");

                await Task.Delay(
                    TimeSpan.FromSeconds(1),
                    stoppingToken);
            }
        }

        _logger.LogInformation("Background process stopped.");
    }
}