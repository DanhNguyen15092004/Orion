namespace BrowserCentricAiAgent.Models;

/// <summary>
/// Configuration for an agent task.
/// </summary>
public class TaskOptions
{
    public const string SectionName = "Tasks";

    /// <summary>
    /// List of tasks to execute.
    /// </summary>
    public List<TaskConfig> Tasks { get; set; } = new();
}

/// <summary>
/// Configuration for a single task.
/// </summary>
public class TaskConfig
{
    /// <summary>
    /// Unique task identifier.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Task display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Platform name (e.g., "Facebook", "Google", "X").
    /// </summary>
    public string Platform { get; set; } = string.Empty;

    /// <summary>
    /// Account identifier (matches profile directory name).
    /// </summary>
    public string AccountName { get; set; } = string.Empty;

    /// <summary>
    /// Task description/prompt for AI Brain.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Optional URL to navigate to at task start.
    /// </summary>
    public string? InitialUrl { get; set; }

    /// <summary>
    /// Maximum number of ReAct loop steps. Default: 20.
    /// </summary>
    public int MaxSteps { get; set; } = 20;
}
