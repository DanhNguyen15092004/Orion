using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.AI;
using BrowserCentricAiAgent.Controllers;
using BrowserCentricAiAgent.Extractors;
using BrowserCentricAiAgent.Notifiers;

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
    string? InitialUrl = null,
    int MaxSteps = 20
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
    private readonly AiBrain _aiBrain;
    private readonly TelegramNotifier _notifier;
    private readonly TaskOptions _taskOptions;
    private readonly IServiceScopeFactory _scopeFactory;

    public TaskExecutor(
        ILogger<TaskExecutor> logger,
        PlaywrightManager playwrightManager,
        AiBrain aiBrain,
        TelegramNotifier notifier,
        IOptions<TaskOptions> taskOptions,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _playwrightManager = playwrightManager;
        _aiBrain = aiBrain;
        _notifier = notifier;
        _taskOptions = taskOptions.Value;
        _scopeFactory = scopeFactory;
    }

    /// <summary>
    /// Execute a single task using ReAct loop.
    /// </summary>
    public async Task<TaskResult> ExecuteAsync(AgentTask task, CancellationToken cancellationToken)
    {
        var startTime = DateTime.UtcNow;
        var stepsExecuted = 0;
        var stepHistory = new List<string>();
        AomExtractor? aomExtractor = null;

        try
        {
            _logger.LogInformation("[{Timestamp}] TASK_START | Platform: {Platform}, Account: {Account}, Task: {TaskName}",
                DateTime.UtcNow.ToString("O"), task.Platform, task.AccountName, task.Name);

            // Step 1: Open browser session with persistent profile
            var session = await _playwrightManager.OpenSessionAsync(
                task.Platform, 
                task.AccountName, 
                task.InitialUrl);

            _logger.LogDebug("Browser session started. Page URL: {Url}", session.Page.Url);

            // Create per-task instances via DI scope (IPage is stateful, passed per-call)
            using var scope = _scopeFactory.CreateScope();
            var perTaskActionController = scope.ServiceProvider.GetRequiredService<ActionController>();
            var perTaskAomExtractor = scope.ServiceProvider.GetRequiredService<AomExtractor>();
            aomExtractor = perTaskAomExtractor;

            // Step 2: Run ReAct loop — Observe → Think → Act → Verify
            for (int step = 0; step < task.MaxSteps; step++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                stepsExecuted = step + 1;

                // Observe: Extract AOM
                var aomElements = await perTaskAomExtractor.ExtractAsync(session.Page, cancellationToken);
                var aomJson = System.Text.Json.JsonSerializer.Serialize(aomElements);

                _logger.LogInformation("[{Timestamp}] AOM_EXTRACT | Elements found: {Count}",
                    DateTime.UtcNow.ToString("O"), aomElements.Count);

                // Think: Get next action from AI Brain
                var result = await _aiBrain.ThinkAsync(
                    task.Description,
                    aomJson,
                    stepHistory,
                    cancellationToken);

                _logger.LogInformation("[{Timestamp}] AI_DECISION | Status: {Status}, Action: {Action}, Confidence: {Confidence}",
                    DateTime.UtcNow.ToString("O"), result.Status, result.Action?.Action ?? "none", result.Confidence);

                // Exit on done or error
                if (result.Status is "done" or "error")
                {
                    var duration = DateTime.UtcNow - startTime;
                    bool success = result.Status == "done";

                    _logger.LogInformation("[{Timestamp}] TASK_DONE | Success: {Success}, Steps: {Steps}, Elapsed: {Duration}s",
                        DateTime.UtcNow.ToString("O"), success, stepsExecuted, duration.TotalSeconds);

                    if (success)
                    {
                        await _notifier.SendTaskResultAsync(new TaskResult(
                            Success: true, TaskId: task.Id, TaskName: task.Name,
                            StepsExecuted: stepsExecuted, Duration: duration,
                            Message: $"Task completed: {task.Name}. Reason: {result.Reason}"),
                            cancellationToken);
                    }
                    else
                    {
                        var aomDumpPath = perTaskAomExtractor != null
                            ? await DumpAomOnErrorAsync(perTaskAomExtractor, task.Id, stepsExecuted)
                            : null;
                        await SafeNotifyErrorAsync(task.Name, $"AI returned error: {result.Reason}", aomDumpPath, cancellationToken);
                    }

                    return new TaskResult(
                        Success: success,
                        TaskId: task.Id,
                        TaskName: task.Name,
                        StepsExecuted: stepsExecuted,
                        Duration: duration,
                        Message: success
                            ? $"Task completed: {task.Name}. Reason: {result.Reason}"
                            : $"AI reported error: {result.Reason}");
                }

                // Handle null action — break loop to avoid infinite no-op
                if (result.Action == null)
                {
                    _logger.LogWarning("[{Timestamp}] AI_DECISION | Null action at step {Step}, breaking loop",
                        DateTime.UtcNow.ToString("O"), stepsExecuted);
                    break;
                }

                // Act: Execute action
                await perTaskActionController.ExecuteAsync(result.Action, session.Page, cancellationToken);
                stepHistory.Add($"Step {stepsExecuted}: {result.Action.Action} on {result.Action.ElementId ?? result.Action.Url ?? "N/A"}");

                // Verify: extract fresh AOM to confirm action succeeded
                var verifyAom = await perTaskAomExtractor.ExtractAsync(session.Page, cancellationToken);
                stepHistory.Add($"Step {stepsExecuted} verified: {verifyAom.Count} elements after action");

                _logger.LogInformation("[{Timestamp}] ACTION_DONE | Step: {Step}, Action: {Action}, VerifiedElements: {Count}",
                    DateTime.UtcNow.ToString("O"), stepsExecuted, result.Action.Action, verifyAom.Count);
            }

            // Max steps reached without completion
            var maxDuration = DateTime.UtcNow - startTime;
            _logger.LogWarning("[{Timestamp}] TASK_DONE | Success: false, Steps: {Steps}, Elapsed: {Duration}s",
                DateTime.UtcNow.ToString("O"), stepsExecuted, maxDuration.TotalSeconds);

            return new TaskResult(
                Success: false,
                TaskId: task.Id,
                TaskName: task.Name,
                StepsExecuted: stepsExecuted,
                Duration: maxDuration,
                Message: $"Max steps ({task.MaxSteps}) reached without completion");
        }
        catch (BrowserSessionException ex)
        {
            var duration = DateTime.UtcNow - startTime;
            _logger.LogError(ex, "[{Timestamp}] TASK_FAIL | Browser session error in task {TaskName}",
                DateTime.UtcNow.ToString("O"), task.Name);

            var aomDumpPath = aomExtractor != null
                ? await DumpAomOnErrorAsync(aomExtractor, task.Id, stepsExecuted)
                : null;
            await SafeNotifyErrorAsync(task.Name, $"Browser error: {ex.Message}", aomDumpPath, cancellationToken);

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
            _logger.LogInformation("[{Timestamp}] TASK_CANCEL | Task {TaskName} canceled after {Steps} steps",
                DateTime.UtcNow.ToString("O"), task.Name, stepsExecuted);

            return new TaskResult(
                Success: false,
                TaskId: task.Id,
                TaskName: task.Name,
                StepsExecuted: stepsExecuted,
                Duration: duration,
                Message: "Task was canceled");
        }
        catch (Exception ex)
        {
            var duration = DateTime.UtcNow - startTime;
            _logger.LogError(ex, "[{Timestamp}] TASK_FAIL | Fatal error in task {TaskName}",
                DateTime.UtcNow.ToString("O"), task.Name);

            var aomDumpPath = aomExtractor != null
                ? await DumpAomOnErrorAsync(aomExtractor, task.Id, stepsExecuted)
                : null;
            await SafeNotifyErrorAsync(task.Name, ex.Message, aomDumpPath, cancellationToken);

            return new TaskResult(
                Success: false,
                TaskId: task.Id,
                TaskName: task.Name,
                StepsExecuted: stepsExecuted,
                Duration: duration,
                Message: $"Fatal error: {ex.Message}");
        }
        finally
        {
            // Close browser session
            await _playwrightManager.CloseAsync();
        }
    }

    /// <summary>
    /// Dump AOM snapshot to file on error for debugging.
    /// </summary>
    private async Task<string?> DumpAomOnErrorAsync(AomExtractor aomExtractor, string taskId, int stepsExecuted)
    {
        try
        {
            // Try to get current session for dump
            var session = _playwrightManager.GetSession();
            var aomElements = await aomExtractor.ExtractAsync(session.Page);
            return await aomExtractor.DumpAomToFileAsync(aomElements, taskId, $"step-{stepsExecuted}");
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Send error notification with protection — never swallow original exception.
    /// </summary>
    private async Task SafeNotifyErrorAsync(string taskName, string message, string? aomDumpPath, CancellationToken ct)
    {
        try
        {
            await _notifier.SendErrorAsync(taskName, message, aomDumpPath, ct);
        }
        catch (Exception notifyEx)
        {
            _logger.LogWarning(notifyEx, "Failed to send Telegram notification for task: {TaskName}", taskName);
        }
    }

    /// <summary>
    /// Run tasks from configuration continuously until cancellation.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("[{Timestamp}] EXECUTOR_START", DateTime.UtcNow.ToString("O"));

        var tasks = _taskOptions.Tasks;
        if (tasks.Count == 0)
        {
            _logger.LogWarning("No tasks configured in appsettings.json. Add tasks to the 'Tasks' section.");
            return;
        }

        foreach (var taskConfig in tasks)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var agentTask = new AgentTask(
                Id: taskConfig.Id,
                Name: taskConfig.Name,
                Platform: taskConfig.Platform,
                AccountName: taskConfig.AccountName,
                Description: taskConfig.Description,
                InitialUrl: taskConfig.InitialUrl,
                MaxSteps: taskConfig.MaxSteps
            );

            var result = await ExecuteAsync(agentTask, cancellationToken);

            // Send Telegram notification for each task (protected)
            try
            {
                await _notifier.SendTaskResultAsync(result, cancellationToken);
            }
            catch (Exception notifyEx)
            {
                _logger.LogWarning(notifyEx, "Failed to send task result notification for: {TaskName}", agentTask.Name);
            }

            if (!result.Success)
            {
                _logger.LogWarning("Task failed: {Message}. Continuing to next task.", result.Message);
            }
        }

        // Keep running until cancellation
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(1000, cancellationToken);
        }

        _logger.LogInformation("[{Timestamp}] EXECUTOR_STOP", DateTime.UtcNow.ToString("O"));
    }
}
