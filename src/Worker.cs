using BrowserCentricAiAgent.Managers;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent;

/// <summary>
/// Background service that manages the AI Agent lifecycle.
/// </summary>
public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly PlaywrightManager _playwrightManager;
    private readonly PlaywrightOptions _options;

    public Worker(
        ILogger<Worker> logger,
        PlaywrightManager playwrightManager,
        IOptions<PlaywrightOptions> options)
    {
        _logger = logger;
        _playwrightManager = playwrightManager;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Browser-Centric AI Agent started");

        try
        {
            // Step 1: Launch browser with persistent profile
            _logger.LogInformation("Initializing browser...");
            var context = await _playwrightManager.LaunchAsync("Facebook", "test_account");
            
            // Step 2: Navigate to a test page
            _logger.LogInformation("Navigating to example.com...");
            var page = await _playwrightManager.NavigateToAsync("https://example.com");
            
            var title = await page.TitleAsync();
            _logger.LogInformation("Page loaded: {Title}", title);
            _logger.LogInformation("Browser is running: {IsRunning}", _playwrightManager.IsRunning);

            // Keep service running
            _logger.LogInformation("AI Agent is running. Press Ctrl+C to stop.");
            
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(1000, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("AI Agent is stopping...");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in AI Agent");
        }
        finally
        {
            await _playwrightManager.CloseAsync();
            _logger.LogInformation("Browser-Centric AI Agent stopped");
        }
    }
}
