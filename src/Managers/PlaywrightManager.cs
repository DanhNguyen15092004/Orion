using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Managers;

/// <summary>
/// Represents a browser session with its context and main page.
/// </summary>
public record BrowserSession(IBrowserContext Context, IPage Page);

/// <summary>
/// Manages Playwright browser instances with persistent profiles.
/// Each account gets its own browser profile directory to maintain separate sessions.
/// </summary>
public class PlaywrightManager : IDisposable, IAsyncDisposable
{
    private readonly PlaywrightOptions _options;
    private readonly ILogger<PlaywrightManager> _logger;
    private IPlaywright? _playwright;
    private BrowserSession? _session;
    private bool _disposed;

    public PlaywrightManager(IOptions<PlaywrightOptions> options, ILogger<PlaywrightManager> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Check if browser is currently running.
    /// </summary>
    public bool IsRunning => _session?.Context != null && _session.Page != null;

    /// <summary>
    /// Open a browser session with persistent profile for the specified platform and account.
    /// Returns a session containing both context and page.
    /// Anti-bot detection flags are applied automatically.
    /// </summary>
    /// <param name="platform">Platform name (e.g., "Facebook", "Google", "X")</param>
    /// <param name="accountName">Account identifier</param>
    /// <param name="initialUrl">Optional URL to navigate to after launch</param>
    /// <returns>BrowserSession containing context and page</returns>
    public async Task<BrowserSession> OpenSessionAsync(string platform, string accountName, string? initialUrl = null)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(PlaywrightManager));

        // If already running, return existing session
        if (IsRunning)
        {
            _logger.LogInformation("Browser already running for {Platform}/{Account}", platform, accountName);
            return _session!;
        }

        try
        {
            _logger.LogInformation("Launching browser for {Platform}/{Account}...", platform, accountName);

            // Initialize Playwright
            _playwright = await Microsoft.Playwright.Playwright.CreateAsync();

            // Ensure profile directory exists
            var profileDir = await EnsureProfileDirectoryAsync(platform, accountName);
            _logger.LogDebug("Using profile directory: {ProfileDir}", profileDir);

            // Configure launch options with anti-bot detection flags
            var launchOptions = new BrowserTypeLaunchPersistentContextOptions
            {
                Headless = _options.Headless,
                SlowMo = _options.SlowMo,
                Timeout = _options.Timeout,
                
                // Anti-bot detection flags
                Args = new[]
                {
                    "--disable-blink-features=AutomationControlled",
                    "--no-sandbox",
                    "--disable-infobars",
                    "--disable-features=site-per-process",
                    "--disable-web-security",
                    "--disable-features=IsolateOrigins",
                    "--disable-site-isolation-trials"
                },

                // Standard browser settings to appear more human-like
                Locale = "en-US",
                TimezoneId = TimeZoneInfo.Local.Id,
                ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
            };

            // Launch persistent context with profile
            var context = await _playwright.Chromium.LaunchPersistentContextAsync(profileDir, launchOptions);
            
            // Use existing default page or create one if none exists
            var page = context.Pages.Count > 0 ? context.Pages[0] : await context.NewPageAsync();

            // Navigate to initial URL if provided
            if (!string.IsNullOrEmpty(initialUrl))
            {
                _logger.LogInformation("[{Timestamp}] NAVIGATE | URL: {Url}", DateTime.UtcNow.ToString("O"), initialUrl);
                await page.GotoAsync(initialUrl);
            }

            _session = new BrowserSession(context, page);

            _logger.LogInformation("Browser launched successfully for {Platform}/{Account}", platform, accountName);
            return _session;
        }
        catch (PlaywrightException ex) when (IsNetworkError(ex))
        {
            _logger.LogWarning(ex, "Network error during launch for {Platform}/{Account}", platform, accountName);
            await CleanupAsync();
            throw new BrowserSessionException("Network error during launch", ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to launch browser for {Platform}/{Account}", platform, accountName);
            await CleanupAsync();
            throw;
        }
    }

    /// <summary>
    /// Get the current session or throw if not running.
    /// </summary>
    public BrowserSession GetSession()
    {
        if (_session == null || !IsRunning)
            throw new BrowserSessionException("Browser is not running. Call OpenSessionAsync first.");
        
        return _session;
    }

    /// <summary>
    /// Create a new page in the current context.
    /// </summary>
    public async Task<IPage> CreatePageAsync()
    {
        var session = GetSession();
        return await session.Context.NewPageAsync();
    }

    /// <summary>
    /// Navigate to a URL in the current session's page.
    /// </summary>
    public async Task NavigateToAsync(string url)
    {
        _logger.LogInformation("[{Timestamp}] NAVIGATE | URL: {Url}", DateTime.UtcNow.ToString("O"), url);
        
        var session = GetSession();
        await session.Page.GotoAsync(url);
    }

    /// <summary>
    /// Close the browser and cleanup resources.
    /// </summary>
    public async Task CloseAsync()
    {
        if (IsRunning)
        {
            _logger.LogInformation("Closing browser...");
            try
            {
                await _session!.Context.CloseAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error while closing browser");
            }
            _session = null;
        }
    }

    /// <summary>
    /// Ensure the profile directory exists.
    /// </summary>
    private async Task<string> EnsureProfileDirectoryAsync(string platform, string accountName)
    {
        var profileDir = _options.GetProfileDirectory(platform, accountName);

        if (!Directory.Exists(profileDir))
        {
            _logger.LogInformation("Creating profile directory: {ProfileDir}", profileDir);
            Directory.CreateDirectory(profileDir);
        }

        return profileDir;
    }

    /// <summary>
    /// Check if exception is a recoverable network error.
    /// </summary>
    private static bool IsNetworkError(PlaywrightException ex)
    {
        return ex.Message.Contains("net::ERR", StringComparison.OrdinalIgnoreCase) ||
               ex.Message.Contains("ERR_NAME_NOT_RESOLVED", StringComparison.OrdinalIgnoreCase) ||
               ex.Message.Contains("ERR_CONNECTION", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Internal cleanup method.
    /// </summary>
    private async Task CleanupAsync()
    {
        try
        {
            if (_session?.Context != null)
            {
                await _session.Context.CloseAsync();
            }

            _session = null;
            _playwright?.Dispose();
            _playwright = null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error during cleanup");
        }
    }

    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            await CleanupAsync();
            _disposed = true;
        }
    }
}

/// <summary>
/// Exception thrown when browser session operations fail.
/// </summary>
public class BrowserSessionException : Exception
{
    public BrowserSessionException(string message) : base(message) { }
    public BrowserSessionException(string message, Exception innerException) : base(message, innerException) { }
}
