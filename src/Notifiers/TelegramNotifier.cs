using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.Services;

namespace BrowserCentricAiAgent.Notifiers;

/// <summary>
/// Configuration for Telegram notifications.
/// </summary>
public class TelegramOptions
{
    public const string SectionName = "Telegram";

    /// <summary>
    /// Telegram Bot Token.
    /// </summary>
    public string BotToken { get; set; } = string.Empty;

    /// <summary>
    /// Target Chat ID for notifications.
    /// </summary>
    public string ChatId { get; set; } = string.Empty;
}

/// <summary>
/// Sends notifications to Telegram chat.
/// Reports task completion, failures, and agent status.
/// </summary>
public class TelegramNotifier
{
    private readonly TelegramOptions _options;
    private readonly ILogger<TelegramNotifier> _logger;
    private readonly IHttpClientFactory _httpClientFactory;

    public TelegramNotifier(IOptions<TelegramOptions> options, ILogger<TelegramNotifier> logger, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    /// <summary>
    /// Send task result notification.
    /// Format: tên task + kết quả + số bước đã thực hiện + thời gian
    /// </summary>
    public async Task SendTaskResultAsync(TaskResult result, CancellationToken cancellationToken = default)
    {
        var statusEmoji = result.Success ? "✅" : "❌";
        var statusText = result.Success ? "Thành công" : "Thất bại";

        var message = $@"{statusEmoji} *AI Agent - Task Report*

📋 *Task:* {result.TaskName}
🎯 *Result:* {statusText}
📊 *Steps executed:* {result.StepsExecuted}
⏱ *Duration:* {result.Duration.TotalSeconds:F1}s

💬 *Details:*
{result.Message}";

        await SendMessageAsync(message, cancellationToken);
    }

    /// <summary>
    /// Send error notification with AOM dump info.
    /// </summary>
    public async Task SendErrorAsync(string taskName, string errorMessage, string? aomDumpPath = null, CancellationToken cancellationToken = default)
    {
        var aomInfo = string.IsNullOrEmpty(aomDumpPath) 
            ? "" 
            : $"\n📎 *AOM Dump:* `{aomDumpPath}`";

        var message = $@"❌ *AI Agent - Error*

📋 *Task:* {taskName}
💥 *Error:* {errorMessage}{aomInfo}

⚠️ Agent stopped. Check logs for details.";

        await SendMessageAsync(message, cancellationToken);
    }

    /// <summary>
    /// Send raw message to Telegram.
    /// </summary>
    public async Task SendMessageAsync(string message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(_options.BotToken) || string.IsNullOrEmpty(_options.ChatId))
        {
            _logger.LogWarning("Telegram credentials not configured. Skipping notification.");
            return;
        }

        try
        {
            var url = $"https://api.telegram.org/bot{_options.BotToken}/sendMessage";
            var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("chat_id", _options.ChatId),
                new KeyValuePair<string, string>("text", message),
                new KeyValuePair<string, string>("parse_mode", "Markdown")
            });

            var httpClient = _httpClientFactory.CreateClient();
            var response = await httpClient.PostAsync(url, content, cancellationToken);
            response.EnsureSuccessStatusCode();

            _logger.LogDebug("Telegram notification sent successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Telegram notification");
        }
    }
}
