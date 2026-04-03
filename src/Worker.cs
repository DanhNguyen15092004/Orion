using BrowserCentricAiAgent.Services;

namespace BrowserCentricAiAgent;

/// <summary>
/// Background service that manages the AI Agent lifecycle.
/// Worker delegates to TaskExecutor to keep responsibilities minimal.
/// </summary>
public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly TaskExecutor _taskExecutor;

    public Worker(
        ILogger<Worker> logger,
        TaskExecutor taskExecutor)
    {
        _logger = logger;
        _taskExecutor = taskExecutor;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Browser-Centric AI Agent started");

        try
        {
            await _taskExecutor.RunAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("AI Agent is stopping...");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fatal error in AI Agent");
        }
        finally
        {
            _logger.LogInformation("Browser-Centric AI Agent stopped");
        }
    }
}
