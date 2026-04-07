using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.Controllers;
using BrowserCentricAiAgent.AI;
using Microsoft.Playwright;

namespace BrowserCentricAiAgent.Tests.EdgeCases;

public class ActionControllerEdgeCaseTests : IAsyncLifetime
{
    private readonly PlaywrightManager _manager;
    private readonly ActionController _controller;
    private readonly string _testProfileDir;

    public ActionControllerEdgeCaseTests()
    {
        _testProfileDir = Path.Combine(Path.GetTempPath(), $"AI_Agent_ActionEdge_{Guid.NewGuid():N}");

        var options = new PlaywrightOptions
        {
            ProfileBasePath = _testProfileDir,
            Headless = true,
            SlowMo = 0,
            Timeout = 10000
        };

        _manager = new PlaywrightManager(
            Options.Create(options),
            new TestLogger<PlaywrightManager>());

        _controller = new ActionController(
            new TestLogger<ActionController>());
    }

    [Fact]
    public async Task ClickElement_WithNonExistentElementId_ShouldThrowTimeoutException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "click_missing", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert — Playwright's Locator.BoundingBoxAsync waits for element via WithElementAsync
        // and throws TimeoutException when not found (30s default timeout)
        await Assert.ThrowsAsync<TimeoutException>(
            async () => await _controller.ClickElementAsync(session.Page, "non-existent-id"));
    }

    [Fact]
    public async Task ClickElement_WithElementIdRemovedFromDom_ShouldThrow()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "click_detached", "https://example.com");
        var session = _manager.GetSession();

        // Create then remove element
        await session.Page.EvaluateAsync(@"() => {
            const btn = document.createElement('button');
            btn.setAttribute('data-element-id', 'btn-detach');
            btn.textContent = 'Click me';
            document.body.appendChild(btn);
        }");

        // Verify element exists
        var existsBefore = await session.Page.EvaluateAsync<bool>(
            "() => document.querySelector('[data-element-id=btn-detach]') !== null");
        Assert.True(existsBefore);

        // Remove element from DOM
        await session.Page.EvaluateAsync(@"() => {
            const btn = document.querySelector('[data-element-id=btn-detach]');
            if (btn) btn.remove();
        }");

        // Act & Assert — detached element: Playwright waits and throws TimeoutException
        await Assert.ThrowsAsync<TimeoutException>(
            async () => await _controller.ClickElementAsync(session.Page, "btn-detach"));
    }

    [Fact]
    public async Task TypeText_IntoNonExistentElement_ShouldThrowTimeoutException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "type_missing", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert — Playwright waits and times out (TimeoutException)
        await Assert.ThrowsAsync<TimeoutException>(
            async () => await _controller.TypeTextAsync(session.Page, "missing-input", "hello"));
    }

    [Fact]
    public async Task TypeText_WithEmoji_ShouldNotCrash()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "type_emoji", "https://example.com");
        var session = _manager.GetSession();

        // Create input field
        await session.Page.EvaluateAsync(@"() => {
            const input = document.createElement('input');
            input.setAttribute('data-element-id', 'emoji-input');
            input.type = 'text';
            document.body.appendChild(input);
        }");

        // Act — type emoji text
        await _controller.TypeTextAsync(session.Page, "emoji-input", "Hello 👋😂🎉🚀");

        // Assert
        var value = await session.Page.EvaluateAsync<string>("() => document.querySelector('[data-element-id=\"emoji-input\"]').value");
        Assert.Contains("👋", value);
    }

    [Fact]
    public async Task TypeText_WithSpecialCharacters_ShouldNotCrash()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "type_special", "https://example.com");
        var session = _manager.GetSession();

        await session.Page.EvaluateAsync(@"() => {
            const input = document.createElement('input');
            input.setAttribute('data-element-id', 'special-input');
            input.type = 'text';
            document.body.appendChild(input);
        }");

        // Act — type special chars
        var specialText = "<script>alert('xss')</script>\"'&;";
        await _controller.TypeTextAsync(session.Page, "special-input", specialText);

        // Assert
        var value = await session.Page.EvaluateAsync<string>("() => document.querySelector('[data-element-id=\"special-input\"]').value");
        Assert.Equal(specialText, value);
    }

    [Fact]
    public async Task TypeText_WithVeryLongText_ShouldNotCrash()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "type_long", "https://example.com");
        var session = _manager.GetSession();

        await session.Page.EvaluateAsync(@"() => {
            const input = document.createElement('input');
            input.setAttribute('data-element-id', 'long-input');
            input.type = 'text';
            document.body.appendChild(input);
        }");

        // Act — type 10,000 characters
        var longText = new string('A', 10000);
        await _controller.TypeTextAsync(session.Page, "long-input", longText);

        // Assert
        var value = await session.Page.EvaluateAsync<string>("() => document.querySelector('[data-element-id=\"long-input\"]').value");
        Assert.Equal(10000, value.Length);
    }

    [Fact]
    public async Task TypeText_WithEmptyString_ShouldNotCrash()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "type_empty", "https://example.com");
        var session = _manager.GetSession();

        await session.Page.EvaluateAsync(@"() => {
            const input = document.createElement('input');
            input.setAttribute('data-element-id', 'empty-input');
            input.type = 'text';
            document.body.appendChild(input);
        }");

        // Act — type empty string
        await _controller.TypeTextAsync(session.Page, "empty-input", "");

        // Assert — input value should be empty
        var value = await session.Page.EvaluateAsync<string>("() => document.querySelector('[data-element-id=\"empty-input\"]').value");
        Assert.Empty(value);
    }

    [Fact]
    public async Task TypeText_WithNull_ShouldUseFillAsyncWithEmptyString()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "type_null", "https://example.com");
        var session = _manager.GetSession();

        await session.Page.EvaluateAsync(@"() => {
            const input = document.createElement('input');
            input.setAttribute('data-element-id', 'null-input');
            input.type = 'text';
            document.body.appendChild(input);
        }");

        // Act — FillAsync handles null gracefully by using empty string
        await _controller.TypeTextAsync(session.Page, "null-input", null!);

        // Assert — input value should be empty
        var value = await session.Page.EvaluateAsync<string>("() => document.querySelector('[data-element-id=\"null-input\"]').value");
        Assert.Empty(value);
    }

    [Fact]
    public async Task ExecuteAsync_WithNullCommand_ShouldThrow()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "null_cmd", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert
        await Assert.ThrowsAsync<NullReferenceException>(
            async () => await _controller.ExecuteAsync(null!, session.Page));
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyAction_ShouldThrowNotSupportedException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "empty_action", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert
        await Assert.ThrowsAsync<NotSupportedException>(
            async () => await _controller.ExecuteAsync(new ActionCommand(Action: ""), session.Page));
    }

    [Fact]
    public async Task ExecuteAsync_WithUnknownAction_ShouldThrowNotSupportedException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "unknown_action", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert
        await Assert.ThrowsAsync<NotSupportedException>(
            async () => await _controller.ExecuteAsync(new ActionCommand(Action: "drag_and_drop"), session.Page));
    }

    [Fact]
    public async Task ExecuteAsync_WithCaseInsensitiveAction_ShouldSucceed()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "case_action", "https://example.com");
        var session = _manager.GetSession();

        // Act — use uppercase "CLICK"
        await session.Page.EvaluateAsync(@"() => {
            const link = document.querySelector('a');
            if (link) link.setAttribute('data-element-id', 'case-link');
        }");

        var cmd = new ActionCommand(Action: "CLICK", ElementId: "case-link");

        // Assert — should not throw
        await _controller.ExecuteAsync(cmd, session.Page);
    }

    [Fact]
    public async Task WaitForElement_WithNonExistingSelector_ShouldThrowTimeoutException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "wait_missing", "https://example.com");
        var session = _manager.GetSession();

        // Act & Assert
        await Assert.ThrowsAsync<TimeoutException>(
            async () => await _controller.WaitForElementAsync(session.Page, ".nonexistent-class-xyz", 2000));
    }

    [Fact]
    public async Task WaitForElement_WithZeroTimeout_ShouldNotThrow()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "wait_zero", "https://example.com");
        var session = _manager.GetSession();

        // Act — zero timeout — Playwright treats it as no wait (element already visible)
        // Playwright uses default timeout when 0 is passed
        await _controller.WaitForElementAsync(session.Page, "h1", 0);

        // Assert — no crash, h1 exists on example.com
        var h1Exists = await session.Page.EvaluateAsync<bool>("() => document.querySelector('h1') !== null");
        Assert.True(h1Exists);
    }

    [Fact]
    public async Task ScrollPage_WithNullDirection_ShouldHandleGracefully()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "scroll_null", "https://example.com");
        var session = _manager.GetSession();

        // Act — null direction — should use default
        await _controller.ScrollPageAsync(session.Page, null!, 500);

        // Assert — no crash
        var scrollY = await session.Page.EvaluateAsync<double>("() => window.scrollY");
        Assert.True(scrollY >= 0);
    }

    [Fact]
    public async Task NavigateToAsync_AfterPageClosed_ShouldThrowTargetClosedException()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "nav_closed", "https://example.com");
        var session = _manager.GetSession();

        // Close the page
        await session.Page.CloseAsync();

        // Act & Assert — TargetClosedException (subclass)
        var ex = await Assert.ThrowsAnyAsync<Exception>(
            async () => await _manager.NavigateToAsync("https://example.org"));
        Assert.Contains("closed", ex.Message, StringComparison.OrdinalIgnoreCase);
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
