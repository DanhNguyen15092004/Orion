using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Managers;

/// <summary>
/// Manages Playwright browser instances with persistent profiles.
/// Each account gets its own browser profile directory to maintain separate sessions.
/// </summary>
public class PlaywrightManager : IDisposable, IAsyncDisposable
{
    private readonly PlaywrightOptions _options;
    private readonly ILogger<PlaywrightManager> _logger;
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private bool _disposed;

    public PlaywrightManager(IOptions<PlaywrightOptions> options, ILogger<PlaywrightManager> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Check if browser is currently running.
    /// </summary>
    public bool IsRunning => _context != null && _browser?.IsConnected == true;

    /// <summary>
    /// Get the current browser context (for use by other modules).
    /// </summary>
    public IBrowserContext? Context => _context;

    /// <summary>
    /// Launch a browser with persistent profile for the specified platform and account.
    /// Anti-bot detection flags are applied automatically.
    /// </summary>
    /// <param name="platform">Platform name (e.g., "Facebook", "Google", "X")</param>
    /// <param name="accountName">Account identifier</param>
    /// <returns>The launched browser context</returns>
    public async Task<IBrowserContext> LaunchAsync(string platform, string accountName)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(PlaywrightManager));

        // If already running, return existing context
        if (IsRunning)
        {
            _logger.LogInformation("Browser already running for {Platform}/{Account}", platform, accountName);
            return _context!;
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
            _context = await _playwright.Chromium.LaunchPersistentContextAsync(profileDir, launchOptions);
            _browser = _context.Browser;

            _logger.LogInformation("Browser launched successfully for {Platform}/{Account}", platform, accountName);
            return _context;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to launch browser for {Platform}/{Account}", platform, accountName);
            await CleanupAsync();
            throw;
        }
    }

    /// <summary>
    /// Get or create a new page in the current context.
    /// </summary>
    public async Task<IPage> GetOrCreatePageAsync()
    {
        if (!IsRunning || _context == null)
            throw new InvalidOperationException("Browser is not running. Call LaunchAsync first.");

        // Use existing page or create new one
        var page = _context.Pages.FirstOrDefault() ?? await _context.NewPageAsync();
        return page;
    }

    /// <summary>
    /// Navigate to a URL.
    /// </summary>
    public async Task<IPage> NavigateToAsync(string url)
    {
        var page = await GetOrCreatePageAsync();
        await page.GotoAsync(url);
        return page;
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
                await _context!.CloseAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error while closing browser");
            }
            _context = null;
            _browser = null;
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
    /// Internal cleanup method.
    /// </summary>
    private async Task CleanupAsync()
    {
        try
        {
            if (_context != null)
            {
                await _context.CloseAsync();
                _context = null;
            }

            if (_browser != null)
            {
                _browser = null;
            }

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
