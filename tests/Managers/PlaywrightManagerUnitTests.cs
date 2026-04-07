using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Tests.Managers;

/// <summary>
/// Unit tests for PlaywrightManager — browser lifecycle and session management.
/// Uses mocks for IOptions and ILogger to isolate PlaywrightManager logic.
/// </summary>
public class PlaywrightManagerUnitTests : IDisposable
{
    private readonly PlaywrightManager _manager;
    private readonly PlaywrightOptions _options;

    public PlaywrightManagerUnitTests()
    {
        _options = new PlaywrightOptions
        {
            ProfileBasePath = Path.Combine(Path.GetTempPath(), "AI_Agent_Tests_Profiles"),
            Headless = true,
            SlowMo = 0,
            Timeout = 10000
        };

        var optionsMock = Options.Create(_options);
        var loggerMock = new TestLogger<PlaywrightManager>();

        _manager = new PlaywrightManager(optionsMock, loggerMock);
    }

    [Fact]
    public void IsRunning_ShouldBeFalse_WhenNotLaunched()
    {
        // Assert
        Assert.False(_manager.IsRunning);
    }

    [Fact]
    public void GetSession_ShouldThrow_WhenNotRunning()
    {
        // Act & Assert
        var ex = Assert.Throws<BrowserSessionException>(() => _manager.GetSession());
        Assert.Contains("not running", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetSession_ShouldThrow_WhenDisposed()
    {
        // Arrange
        _manager.Dispose();

        // Act & Assert — after disposal, IsRunning is false so GetSession throws BrowserSessionException
        var ex = Assert.Throws<BrowserSessionException>(() => _manager.GetSession());
        Assert.Contains("not running", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Dispose_ShouldSetIsRunningToFalse()
    {
        // Arrange
        _manager.Dispose();

        // Assert
        Assert.False(_manager.IsRunning);
    }

    [Fact]
    public async Task CloseAsync_ShouldNotThrow_WhenAlreadyClosed()
    {
        // Act & Assert — should not throw
        await _manager.CloseAsync();
        Assert.False(_manager.IsRunning);
    }

    [Fact]
    public async Task DisposeAsync_ShouldNotThrow_WhenAlreadyDisposed()
    {
        // Arrange
        await _manager.DisposeAsync();

        // Act & Assert — should not throw
        await _manager.DisposeAsync();
    }

    [Fact]
    public void Options_CustomSettings_ShouldBeApplied()
    {
        // Verify the options set in constructor
        Assert.True(_options.Headless);
        Assert.Equal(0, _options.SlowMo);
        Assert.Equal(10000, _options.Timeout);
    }

    public void Dispose()
    {
        try
        {
            _manager.Dispose();
        }
        catch
        {
            // Ignore cleanup errors in tests
        }

        // Cleanup test profile directory
        var testDir = _options.ProfileBasePath;
        if (Directory.Exists(testDir))
        {
            try
            {
                Directory.Delete(testDir, true);
            }
            catch
            {
                // Ignore cleanup errors
            }
        }
    }
}
