using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace BrowserCentricAiAgent.Controllers;

/// <summary>
/// Executes browser actions on UI elements.
/// Receives commands from AI Brain and performs them via Playwright.
/// IPage is passed per-call — no constructor injection for stateful objects.
/// Implements human-like delays and random offsets (anti-detection).
/// </summary>
public class ActionController
{
    private readonly ILogger<ActionController> _logger;
    private readonly Random _random = new();

    public ActionController(ILogger<ActionController> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Click an interactive element by ID with ±3px random offset (R20).
    /// </summary>
    public async Task ClickElementAsync(IPage page, string elementId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[{Timestamp}] ACTION | ClickElement | ElementId: {ElementId}",
            DateTime.UtcNow.ToString("O"), elementId);

        var locator = page.Locator($"[data-element-id='{elementId}']");
        var box = await locator.BoundingBoxAsync();

        if (box == null)
            throw new InvalidOperationException($"Element '{elementId}' not found or not visible");

        // ±3px random offset (R20)
        var offsetX = _random.Next(-3, 4);
        var offsetY = _random.Next(-3, 4);

        await page.Mouse.ClickAsync(
            box.X + box.Width / 2 + offsetX,
            box.Y + box.Height / 2 + offsetY);
    }

    /// <summary>
    /// Type text into an input field by ID with human-like delay (R18: 30-120ms per char).
    /// </summary>
    public async Task TypeTextAsync(IPage page, string elementId, string text, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[{Timestamp}] ACTION | TypeText | ElementId: {ElementId}, TextLength: {Length}",
            DateTime.UtcNow.ToString("O"), elementId, text.Length);

        var locator = page.Locator($"[data-element-id='{elementId}']");

        // Click to focus first
        await locator.ClickAsync();
        await HumanDelayAsync(300, 800);

        // Type with per-character delay
        foreach (var c in text)
        {
            await locator.PressAsync(c.ToString());
            await HumanDelayAsync(30, 120); // R18
        }
    }

    /// <summary>
    /// Navigate to a URL.
    /// </summary>
    public async Task NavigateToAsync(IPage page, string url, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[{Timestamp}] ACTION | NavigateTo | URL: {Url}",
            DateTime.UtcNow.ToString("O"), url);

        await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
    }

    /// <summary>
    /// Scroll the page in specified direction.
    /// </summary>
    public async Task ScrollPageAsync(IPage page, string direction, int amount, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[{Timestamp}] ACTION | ScrollPage | Direction: {Direction}, Amount: {Amount}",
            DateTime.UtcNow.ToString("O"), direction, amount);

        var scrollAmount = direction.ToLowerInvariant() == "up" ? -amount : amount;
        await page.EvaluateAsync($"window.scrollBy(0, {scrollAmount})");
        await HumanDelayAsync(200, 500);
    }

    /// <summary>
    /// Wait for an element to appear on the page.
    /// </summary>
    public async Task WaitForElementAsync(IPage page, string selector, int timeoutMs, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[{Timestamp}] ACTION | WaitForElement | Selector: {Selector}, Timeout: {TimeoutMs}",
            DateTime.UtcNow.ToString("O"), selector, timeoutMs);

        await page.WaitForSelectorAsync(selector, new() { Timeout = timeoutMs, State = WaitForSelectorState.Visible });
    }

    /// <summary>
    /// Execute an action command from AI Brain.
    /// Adds random delay between actions (R19: 1500-4000ms).
    /// </summary>
    public async Task ExecuteAsync(AI.ActionCommand command, IPage page, CancellationToken cancellationToken = default)
    {
        switch (command.Action.ToLowerInvariant())
        {
            case "click":
                if (string.IsNullOrEmpty(command.ElementId))
                    throw new ArgumentException("ElementId required for click action");
                await ClickElementAsync(page, command.ElementId, cancellationToken);
                break;

            case "type":
                if (string.IsNullOrEmpty(command.ElementId) || string.IsNullOrEmpty(command.Text))
                    throw new ArgumentException("ElementId and Text required for type action");
                await TypeTextAsync(page, command.ElementId, command.Text, cancellationToken);
                break;

            case "navigate":
                if (string.IsNullOrEmpty(command.Url))
                    throw new ArgumentException("Url required for navigate action");
                await NavigateToAsync(page, command.Url, cancellationToken);
                break;

            case "scroll":
                await ScrollPageAsync(page, command.Direction ?? "down", 500, cancellationToken);
                break;

            case "wait":
                await WaitForElementAsync(page, command.Selector ?? "", command.TimeoutMs ?? 5000, cancellationToken);
                break;

            default:
                throw new NotSupportedException($"Unknown action: {command.Action}");
        }

        // R19: Random delay between actions (1500-4000ms)
        await HumanDelayAsync(1500, 4000);
    }

    /// <summary>
    /// Human-like random delay between min and max milliseconds.
    /// </summary>
    private async Task HumanDelayAsync(int minMs, int maxMs)
    {
        var delay = _random.Next(minMs, maxMs);
        await Task.Delay(delay);
    }
}
