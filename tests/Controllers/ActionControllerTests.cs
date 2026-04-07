using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.Controllers;
using BrowserCentricAiAgent.AI;

namespace BrowserCentricAiAgent.Tests.Controllers;

/// <summary>
/// Unit and integration tests for ActionController.
/// Tests each action method with real browser interactions.
/// </summary>
public class ActionControllerTests : IAsyncLifetime
{
    private readonly PlaywrightManager _manager;
    private readonly ActionController _controller;
    private readonly string _testProfileDir;

    public ActionControllerTests()
    {
        _testProfileDir = Path.Combine(Path.GetTempPath(), $"AI_Agent_Controller_{Guid.NewGuid():N}");

        var options = new PlaywrightOptions
        {
            ProfileBasePath = _testProfileDir,
            Headless = true,
            SlowMo = 0,
            Timeout = 30000
        };

        _manager = new PlaywrightManager(
            Options.Create(options),
            new TestLogger<PlaywrightManager>());

        _controller = new ActionController(
            new TestLogger<ActionController>());
    }

    [Fact]
    public async Task ExecuteAsync_ClickAction_ShouldNotThrow()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "click_test", "https://example.com");

        // Ensure we have an interactive element with data-element-id
        var session = _manager.GetSession();
        await session.Page.EvaluateAsync(@"() => {
            const link = document.querySelector('a');
            if (link) link.setAttribute('data-element-id', 'test-link-1');
        }");

        // Act & Assert — should not throw
        var cmd = new ActionCommand(Action: "click", ElementId: "test-link-1");
        await _controller.ExecuteAsync(cmd, session.Page);
    }

    [Fact]
    public async Task ExecuteAsync_ClickActionWithMissingElementId_ShouldThrow()
    {
        // Arrange
        var cmd = new ActionCommand(Action: "click");

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await _controller.ExecuteAsync(cmd, null!));
    }

    [Fact]
    public async Task ExecuteAsync_NavigateAction_ShouldChangeUrl()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "nav_test");
        var session = _manager.GetSession();

        // Act
        var cmd = new ActionCommand(Action: "navigate", Url: "https://example.com");
        await _controller.ExecuteAsync(cmd, session.Page);

        // Assert
        Assert.Contains("example.com", session.Page.Url);
    }

    [Fact]
    public async Task ExecuteAsync_NavigateActionWithMissingUrl_ShouldThrow()
    {
        // Arrange
        var cmd = new ActionCommand(Action: "navigate");

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await _controller.ExecuteAsync(cmd, null!));
    }

    [Fact]
    public async Task ExecuteAsync_TypeActionWithMissingElementId_ShouldThrow()
    {
        // Arrange
        var cmd = new ActionCommand(Action: "type", Text: "hello");

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await _controller.ExecuteAsync(cmd, null!));
    }

    [Fact]
    public async Task ExecuteAsync_TypeActionWithMissingText_ShouldThrow()
    {
        // Arrange
        var cmd = new ActionCommand(Action: "type", ElementId: "input-1");

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await _controller.ExecuteAsync(cmd, null!));
    }

    [Fact]
    public async Task ExecuteAsync_ScrollAction_ShouldNotThrow()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "scroll_test", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert — should not throw
        var cmd = new ActionCommand(Action: "scroll", Direction: "down");
        await _controller.ExecuteAsync(cmd, session.Page);
    }

    [Fact]
    public async Task ExecuteAsync_WaitAction_ShouldSucceedForExistingSelector()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "wait_test", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert — should not throw
        var cmd = new ActionCommand(Action: "wait", Selector: "h1", TimeoutMs: 5000);
        await _controller.ExecuteAsync(cmd, session.Page);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownAction_ShouldThrowNotSupportedException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "unknown_test");
        var session = _manager.GetSession();

        // Act & Assert
        var cmd = new ActionCommand(Action: "drag_and_drop");
        await Assert.ThrowsAsync<NotSupportedException>(
            async () => await _controller.ExecuteAsync(cmd, session.Page));
    }

    [Fact]
    public async Task ClickElement_WithRandomOffset_ShouldClickNearCenter()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "offset_test", "https://example.com");
        var session = _manager.GetSession();

        // Create a test button with known position
        await session.Page.EvaluateAsync(@"() => {
            const btn = document.createElement('button');
            btn.id = 'test-btn';
            btn.style.width = '100px';
            btn.style.height = '50px';
            btn.style.position = 'absolute';
            btn.style.left = '200px';
            btn.style.top = '300px';
            btn.setAttribute('data-element-id', 'btn-1');
            document.body.appendChild(btn);
        }");

        // Track click position
        await session.Page.EvaluateAsync(@"() => {
            window.lastClickX = 0;
            window.lastClickY = 0;
            document.addEventListener('click', (e) => {
                window.lastClickX = e.clientX;
                window.lastClickY = e.clientY;
            });
        }");

        // Act
        await _controller.ClickElementAsync(session.Page, "btn-1");

        // Assert — click should be near center (250, 325) ± 3px offset
        var clickX = await session.Page.EvaluateAsync<double>("() => window.lastClickX");
        var clickY = await session.Page.EvaluateAsync<double>("() => window.lastClickY");

        // Center is at 200 + 50 = 250, 300 + 25 = 325, offset ±3px
        Assert.InRange(clickX, 247, 253);
        Assert.InRange(clickY, 322, 328);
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

        if (Directory.Exists(_testProfileDir))
        {
            try { Directory.Delete(_testProfileDir, true); } catch { }
        }
    }
}
