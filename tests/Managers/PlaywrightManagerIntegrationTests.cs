using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Tests.Managers;

/// <summary>
/// Integration tests for PlaywrightManager with real browser.
/// Requires Playwright browsers installed.
/// Run: pwsh bin/Debug/net10.0/playwright.ps1 install chromium
/// </summary>
public class PlaywrightManagerIntegrationTests : IAsyncLifetime
{
    private readonly PlaywrightManager _manager;
    private readonly PlaywrightOptions _options;
    private readonly string _testProfileDir;

    public PlaywrightManagerIntegrationTests()
    {
        _testProfileDir = Path.Combine(Path.GetTempPath(), $"AI_Agent_IT_{Guid.NewGuid():N}");

        _options = new PlaywrightOptions
        {
            ProfileBasePath = _testProfileDir,
            Headless = true,
            SlowMo = 0,
            Timeout = 30000
        };

        var optionsMock = Options.Create(_options);
        var loggerMock = new TestLogger<PlaywrightManager>();

        _manager = new PlaywrightManager(optionsMock, loggerMock);
    }

    [Fact]
    public async Task OpenSessionAsync_ShouldReturnValidSession()
    {
        // Act
        var session = await _manager.OpenSessionAsync("Test", "user1");

        // Assert
        Assert.NotNull(session);
        Assert.NotNull(session.Context);
        Assert.NotNull(session.Page);
        Assert.True(_manager.IsRunning);
    }

    [Fact]
    public async Task OpenSessionAsync_ShouldReuseExistingSession_WhenAlreadyRunning()
    {
        // Arrange
        var session1 = await _manager.OpenSessionAsync("Test", "user1");

        // Act
        var session2 = await _manager.OpenSessionAsync("Test", "user1");

        // Assert — same session object returned
        Assert.Same(session1, session2);
    }

    [Fact]
    public async Task OpenSessionAsync_ShouldNavigateToInitialUrl_WhenProvided()
    {
        // Act
        var session = await _manager.OpenSessionAsync("Test", "user1", "https://example.com");

        // Assert
        Assert.Contains("example.com", session.Page.Url);
    }

    [Fact]
    public async Task NavigateToAsync_ShouldChangePageUrl()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "user1");

        // Act
        await _manager.NavigateToAsync("https://example.com");
        var session = _manager.GetSession();

        // Assert
        Assert.Contains("example.com", session.Page.Url);
    }

    [Fact]
    public async Task CreatePageAsync_ShouldReturnNewPage()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "user1");

        // Act
        var newPage = await _manager.CreatePageAsync();

        // Assert
        Assert.NotNull(newPage);
        Assert.NotEqual(_manager.GetSession().Page, newPage);
    }

    [Fact]
    public async Task CloseAsync_ShouldSetIsRunningToFalse()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "user1");
        Assert.True(_manager.IsRunning);

        // Act
        await _manager.CloseAsync();

        // Assert
        Assert.False(_manager.IsRunning);
    }

    [Fact]
    public async Task OpenSessionAsync_ShouldCreateProfileDirectory()
    {
        // Act
        await _manager.OpenSessionAsync("Test", "profile_test");

        // Assert
        var expectedDir = Path.Combine(_testProfileDir, "Test", "profile_test");
        Assert.True(Directory.Exists(expectedDir));
    }

    [Fact]
    public async Task SessionPage_ShouldHaveCorrectViewportSize()
    {
        // Act
        var session = await _manager.OpenSessionAsync("Test", "viewport_test");

        // Assert
        var viewport = session.Page.ViewportSize;
        Assert.Equal(1920, viewport!.Width);
        Assert.Equal(1080, viewport.Height);
    }

    [Fact]
    public async Task SessionPage_ShouldHaveCorrectUserAgent()
    {
        // Act
        var session = await _manager.OpenSessionAsync("Test", "ua_test");

        // Assert
        var userAgent = await session.Page.EvaluateAsync<string>("() => navigator.userAgent");
        Assert.Contains("Windows NT 10.0", userAgent);
        Assert.DoesNotContain("HeadlessChrome", userAgent);
    }

    [Fact]
    public async Task OpenSessionAsync_ShouldThrow_WhenDisposed()
    {
        // Arrange
        await _manager.DisposeAsync();

        // Act & Assert
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => _manager.OpenSessionAsync("Test", "user1"));
    }

    [Fact]
    public async Task MultipleAccounts_ShouldHaveSeparateProfiles()
    {
        // Arrange — open session for account 1
        var session1 = await _manager.OpenSessionAsync("Test", "account_a");
        await _manager.CloseAsync();

        // Act — open session for account 2
        var session2 = await _manager.OpenSessionAsync("Test", "account_b");

        // Assert — different profile directories
        var profileDirA = _options.GetProfileDirectory("Test", "account_a");
        var profileDirB = _options.GetProfileDirectory("Test", "account_b");
        Assert.NotEqual(profileDirA, profileDirB);
        Assert.True(Directory.Exists(profileDirA));
        Assert.True(Directory.Exists(profileDirB));
    }

    public async Task InitializeAsync()
    {
        // Nothing to initialize
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        try
        {
            await _manager.CloseAsync();
            _manager.Dispose();
        }
        catch
        {
            // Ignore cleanup errors
        }

        // Cleanup test profile directory
        if (Directory.Exists(_testProfileDir))
        {
            try
            {
                Directory.Delete(_testProfileDir, true);
            }
            catch
            {
                // Ignore cleanup errors
            }
        }
    }
}
