using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Services;

/// <summary>
/// Represents a task to be executed by the AI agent.
/// </summary>
public record AgentTask(
    string Id,
    string Name,
    string Platform,
    string AccountName,
    string Description,
    string? InitialUrl = null
);

/// <summary>
/// Result of task execution.
/// </summary>
public record TaskResult(
    bool Success,
    string TaskId,
    string TaskName,
    int StepsExecuted,
    TimeSpan Duration,
    string Message
);

/// <summary>
/// Orchestrates task execution using the AI Brain and browser automation.
/// Worker delegates to this executor, keeping Worker clean and simple.
/// </summary>
public class TaskExecutor
{
    private readonly ILogger<TaskExecutor> _logger;
    private readonly PlaywrightManager _playwrightManager;
    private readonly PlaywrightOptions _options;
    // private readonly AiBrain _aiBrain; // TODO: Step 4
    // private readonly TelegramNotifier _notifier; // TODO: Step 6

    public TaskExecutor(
        ILogger<TaskExecutor> logger,
        PlaywrightManager playwrightManager,
        IOptions<PlaywrightOptions> options)
    {
        _logger = logger;
        _playwrightManager = playwrightManager;
        _options = options.Value;
    }

    /// <summary>
    /// Execute a single task.
    /// </summary>
    public async Task<TaskResult> ExecuteAsync(AgentTask task, CancellationToken cancellationToken)
    {
        var startTime = DateTime.UtcNow;
        var stepsExecuted = 0;

        try
        {
            _logger.LogInformation("Starting task: {TaskName} on {Platform}/{Account}", 
                task.Name, task.Platform, task.AccountName);

            // Step 1: Launch browser with persistent profile
            var session = await _playwrightManager.LaunchAsync(
                task.Platform, 
                task.AccountName, 
                task.InitialUrl);

            _logger.LogInformation("Browser session started. Page URL: {Url}", session.Page.Url);

            // TODO: Step 4 - Integrate AiBrain ReAct loop
            // TODO: Step 6 - Send results via TelegramNotifier

            // Placeholder: simple navigation test
            stepsExecuted = 1;

            var duration = DateTime.UtcNow - startTime;
            var result = new TaskResult(
                Success: true,
                TaskId: task.Id,
                TaskName: task.Name,
                StepsExecuted: stepsExecuted,
                Duration: duration,
                Message: $"Task completed: {task.Name}");

            _logger.LogInformation("Task completed in {Duration}s with {Steps} steps", 
                duration.TotalSeconds, stepsExecuted);

            return result;
        }
        catch (BrowserSessionException ex)
        {
            var duration = DateTime.UtcNow - startTime;
            _logger.LogError(ex, "Browser session error in task {TaskName}", task.Name);
            
            return new TaskResult(
                Success: false,
                TaskId: task.Id,
                TaskName: task.Name,
                StepsExecuted: stepsExecuted,
                Duration: duration,
                Message: $"Failed at step {stepsExecuted}: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            var duration = DateTime.UtcNow - startTime;
            _logger.LogInformation("Task {TaskName} was canceled after {Steps} steps", task.Name, stepsExecuted);
            
            return new TaskResult(
                Success: false,
                TaskId: task.Id,
                TaskName: task.Name,
                StepsExecuted: stepsExecuted,
                Duration: DateTime.UtcNow - startTime,
                Message: "Task was canceled");
        }
        catch (Exception ex)
        {
            var duration = DateTime.UtcNow - startTime;
            _logger.LogError(ex, "Fatal error in task {TaskName}", task.Name);
            
            // TODO: Step 6 - Notify via TelegramNotifier
            return new TaskResult(
                Success: false,
                TaskId: task.Id,
                TaskName: task.Name,
                StepsExecuted: stepsExecuted,
                Duration: duration,
                Message: $"Fatal error: {ex.Message}");
        }
    }

    /// <summary>
    /// Run tasks continuously until cancellation.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("TaskExecutor started");

        // TODO: Load tasks from queue or configuration
        var testTask = new AgentTask(
            Id: "test-001",
            Name: "Test Navigation",
            Platform: "Facebook",
            AccountName: "test_account",
            Description: "Test browser launch and navigation",
            InitialUrl: "https://example.com"
        );

        var result = await ExecuteAsync(testTask, cancellationToken);

        if (!result.Success)
        {
            _logger.LogWarning("Task failed: {Message}", result.Message);
        }

        // Keep running until cancellation
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(1000, cancellationToken);
        }

        _logger.LogInformation("TaskExecutor stopped");
    }
}
