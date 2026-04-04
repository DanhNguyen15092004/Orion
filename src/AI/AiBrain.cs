using Microsoft.Extensions.Logging;

namespace BrowserCentricAiAgent.AI;

/// <summary>
/// Represents an action command from AI Brain.
/// </summary>
public record ActionCommand(
    string Action,
    string? ElementId = null,
    string? Text = null,
    string? Url = null,
    string? Direction = null,
    string? Selector = null,
    int? TimeoutMs = null,
    string? Thought = null
);

/// <summary>
/// Result of AI Brain processing.
/// </summary>
public record AiBrainResult(
    string Status, // "continue" | "done" | "error"
    ActionCommand? Action = null,
    string? Reason = null,
    double Confidence = 0.0
);


public class AiBrain
{
    private readonly ILogger<AiBrain> _logger;
    // private readonly DashScopeClient _dashScopeClient; // TODO: Step 4

    public AiBrain(ILogger<AiBrain> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Run one iteration of the ReAct loop.
    /// Observe: Get AOM snapshot
    /// Think: Send to Qwen and get next action
    /// Act: Return action command for execution
    /// </summary>
    public async Task<AiBrainResult> ThinkAsync(
        string taskDescription,
        string aomJson,
        List<string> stepHistory,
        CancellationToken cancellationToken)
    {
        // TODO: Step 4 - Implement ReAct loop with Qwen DashScope API
        // 1. Build prompt: System Prompt + Task + AOM JSON + Step History
        // 2. Send to Qwen via DashScope API
        // 3. Parse structured JSON response
        // 4. Return action command or done status

        _logger.LogWarning("AiBrain.ThinkAsync not yet implemented - returning done");

        return new AiBrainResult(
            Status: "done",
            Reason: "AiBrain not implemented yet");
    }
}
