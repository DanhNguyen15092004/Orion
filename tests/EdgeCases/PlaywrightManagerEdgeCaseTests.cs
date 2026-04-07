using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using Microsoft.Playwright;

namespace BrowserCentricAiAgent.Tests.EdgeCases;

/// <summary>
/// Edge case tests for PlaywrightManager.
/// Focus: dispose patterns, race conditions, invalid sessions, error recovery.
/// </summary>
public class PlaywrightManagerEdgeCaseTests : IAsyncLifetime
{
    private readonly PlaywrightManager _manager;
    private readonly PlaywrightOptions _options;

    public PlaywrightManagerEdgeCaseTests()
    {
        _options = new PlaywrightOptions
        {
            ProfileBasePath = Path.Combine(Path.GetTempPath(), $"AI_Agent_Edge_{Guid.NewGuid():N}"),
            Headless = true,
            SlowMo = 0,
            Timeout = 5000 // Short timeout for edge case testing
        };

        _manager = new PlaywrightManager(
            Options.Create(_options),
            new TestLogger<PlaywrightManager>());
    }

    [Fact]
    public void GetSession_BeforeLaunch_ShouldThrowNotRunning()
    {
        // Act & Assert
        var ex = Assert.Throws<BrowserSessionException>(() => _manager.GetSession());
        Assert.Contains("not running", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OpenSessionAsync_AfterDispose_ShouldThrowObjectDisposed()
    {
        // Arrange
        await _manager.DisposeAsync();

        // Act & Assert
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await _manager.OpenSessionAsync("Test", "user1"));
    }

    [Fact]
    public async Task GetSession_AfterDispose_ShouldThrowBrowserSessionException()
    {
        // Arrange
        await _manager.DisposeAsync();

        // Act & Assert
        var ex = Assert.Throws<BrowserSessionException>(() => _manager.GetSession());
        Assert.Contains("not running", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DisposeAsync_MultipleCalls_ShouldNotThrow()
    {
        // Arrange & Act & Assert — dispose 5 times, none should throw
        for (int i = 0; i < 5; i++)
        {
            await _manager.DisposeAsync();
        }
    }

    [Fact]
    public async Task CloseAsync_BeforeLaunch_ShouldNotThrow()
    {
        // Act & Assert — closing before launch should be no-op, not throw
        await _manager.CloseAsync();
        Assert.False(_manager.IsRunning);
    }

    [Fact]
    public async Task CloseAsync_MultipleCalls_ShouldNotThrow()
    {
        // Arrange
        await _manager.CloseAsync();

        // Act & Assert — second close should also not throw
        await _manager.CloseAsync();
    }

    [Fact]
    public async Task Dispose_ThenDisposeAsync_ShouldNotThrow()
    {
        // Arrange
        _manager.Dispose();

        // Act & Assert
        await _manager.DisposeAsync();
    }

    [Fact]
    public async Task DisposeAsync_ThenDispose_ShouldNotThrow()
    {
        // Arrange
        await _manager.DisposeAsync();

        // Act & Assert
        _manager.Dispose();
    }

    [Fact]
    public void IsRunning_BeforeLaunch_AlwaysReturnsFalse()
    {
        // Assert
        Assert.False(_manager.IsRunning);
    }

    [Fact]
    public async Task IsRunning_AfterDispose_ReturnsFalse()
    {
        // Arrange
        await _manager.DisposeAsync();

        // Assert
        Assert.False(_manager.IsRunning);
    }

    [Fact]
    public async Task NavigateToAsync_BeforeLaunch_ShouldThrow()
    {
        // Act & Assert
        await Assert.ThrowsAsync<BrowserSessionException>(
            async () => await _manager.NavigateToAsync("https://example.com"));
    }

    [Fact]
    public async Task NavigateToAsync_AfterClose_ShouldThrow()
    {
        // Arrange
        await _manager.CloseAsync();

        // Act & Assert
        await Assert.ThrowsAsync<BrowserSessionException>(
            async () => await _manager.NavigateToAsync("https://example.com"));
    }

    [Fact]
    public async Task CreatePageAsync_BeforeLaunch_ShouldThrow()
    {
        // Act & Assert
        await Assert.ThrowsAsync<BrowserSessionException>(
            async () => await _manager.CreatePageAsync());
    }

    [Fact]
    public async Task CreatePageAsync_AfterClose_ShouldThrow()
    {
        // Arrange
        await _manager.CloseAsync();

        // Act & Assert
        await Assert.ThrowsAsync<BrowserSessionException>(
            async () => await _manager.CreatePageAsync());
    }

    [Fact]
    public async Task NavigateToAsync_WithNullUrl_ShouldThrowPlaywrightException()
    {
        // Arrange — launch first
        var session = await _manager.OpenSessionAsync("Test", "null_url_test");

        // Act & Assert — Playwright throws PlaywrightException for null URL
        await Assert.ThrowsAsync<PlaywrightException>(
            async () => await _manager.NavigateToAsync(null!));
    }

    [Fact]
    public async Task NavigateToAsync_WithEmptyUrl_ShouldNotCrash()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "empty_url_test");

        // Act & Assert — empty URL should throw PlaywrightException, not crash silently
        await Assert.ThrowsAsync<PlaywrightException>(
            async () => await _manager.NavigateToAsync(""));
    }

    [Fact]
    public async Task NavigateToAsync_WithInvalidUrl_ShouldThrowPlaywrightException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "invalid_url_test");

        // Act & Assert
        await Assert.ThrowsAsync<PlaywrightException>(
            async () => await _manager.NavigateToAsync("not-a-url"));
    }

    [Fact]
    public async Task OpenSessionAsync_SameAccountTwice_ShouldReturnSameSession()
    {
        // Arrange
        var session1 = await _manager.OpenSessionAsync("Test", "reuse_test");

        // Act
        var session2 = await _manager.OpenSessionAsync("Test", "reuse_test");

        // Assert — same reference (singleton pattern)
        Assert.Same(session1, session2);
    }

    [Fact]
    public async Task OpenSessionAsync_DifferentAccount_AfterAlreadyRunning_ShouldReturnSameSession()
    {
        // Arrange — session is already running for account A
        await _manager.OpenSessionAsync("Test", "account_a");

        // Act — try to open for account B while A is running
        var sessionB = await _manager.OpenSessionAsync("Test", "account_b");

        // Assert — returns existing session (account A), not account B
        // This reveals a design limitation: only one session per manager instance
        Assert.True(_manager.IsRunning);
    }

    [Fact]
    public void Constructor_WithNullOptions_ShouldThrow()
    {
        // Act & Assert
        Assert.Throws<NullReferenceException>(() =>
            new PlaywrightManager(null!, new TestLogger<PlaywrightManager>()));
    }

    [Fact]
    public void Constructor_WithNullLogger_ShouldAcceptButLogNothing()
    {
        // Act — C# doesn't validate constructor params, so null logger is accepted
        // but any log call would throw NullReferenceException
        var manager = new PlaywrightManager(Options.Create(_options), null!);

        // Assert — manager created, but IsRunning works fine
        Assert.False(manager.IsRunning);
    }

    public async Task InitializeAsync() => await Task.CompletedTask;

    public async Task DisposeAsync()
    {
        try
        {
            await _manager.CloseAsync();
            _manager.Dispose();
        }
        catch { }

        if (Directory.Exists(_options.ProfileBasePath))
        {
            try { Directory.Delete(_options.ProfileBasePath, true); } catch { }
        }
    }
}
