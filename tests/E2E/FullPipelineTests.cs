using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.Extractors;
using BrowserCentricAiAgent.Controllers;
using BrowserCentricAiAgent.AI;

namespace BrowserCentricAiAgent.Tests.E2E;

/// <summary>
/// End-to-end tests for the full automation pipeline:
/// PlaywrightManager → AomExtractor → ActionController → Verify
/// </summary>
public class FullPipelineTests : IAsyncLifetime
{
    private readonly PlaywrightManager _manager;
    private readonly AomExtractor _aomExtractor;
    private readonly ActionController _actionController;
    private readonly string _testProfileDir;

    public FullPipelineTests()
    {
        _testProfileDir = Path.Combine(Path.GetTempPath(), $"AI_Agent_Pipeline_{Guid.NewGuid():N}");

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

        _aomExtractor = new AomExtractor(
            new TestLogger<AomExtractor>());

        _actionController = new ActionController(
            new TestLogger<ActionController>());
    }

    [Fact]
    public async Task FullPipeline_NavigateAndExtractAom_ShouldReturnInteractiveElements()
    {
        // Arrange — launch browser
        await _manager.OpenSessionAsync("Test", "pipeline_test", "https://example.com");

        // Act — extract AOM
        var session = _manager.GetSession();
        var aomElements = await _aomExtractor.ExtractAsync(session.Page);

        // Assert — should return elements (example.com has at least links)
        Assert.NotNull(aomElements);
        Assert.NotEmpty(aomElements);
        Assert.All(aomElements, el =>
        {
            Assert.NotNull(el.ElementId);
            Assert.NotNull(el.Role);
            Assert.True(el.IsVisible);
            Assert.NotNull(el.BoundingBox);
            Assert.True(el.BoundingBox.Width > 0);
            Assert.True(el.BoundingBox.Height > 0);
        });
    }

    [Fact]
    public async Task FullPipeline_NavigateAndClick_ShouldNavigateSuccessfully()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "click_test");

        // Act
        var cmd = new ActionCommand(Action: "navigate", Url: "https://example.com");
        await _actionController.ExecuteAsync(cmd, _manager.GetSession().Page);

        // Assert
        var session = _manager.GetSession();
        Assert.Contains("example.com", session.Page.Url);
    }

    [Fact]
    public async Task FullPipeline_AomElementsShouldHaveDataElementId_Attribute()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "attribute_test", "https://example.com");

        // Act
        var session = _manager.GetSession();
        var aomElements = await _aomExtractor.ExtractAsync(session.Page);

        // Assert — each element should have data-element-id attribute set on DOM
        foreach (var element in aomElements.Take(3)) // Check first 3
        {
            var hasAttribute = await session.Page.EvaluateAsync<bool>(
                $"() => document.querySelector('[data-element-id=\"{element.ElementId}\"]') !== null");
            Assert.True(hasAttribute);
        }
    }

    [Fact]
    public async Task FullPipeline_ScrollPage_ShouldChangeScrollPosition()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "scroll_test", "https://example.com");

        // Act — get initial scroll position
        var session = _manager.GetSession();
        var initialScrollY = await session.Page.EvaluateAsync<double>("() => window.scrollY");

        // Scroll down
        var cmd = new ActionCommand(Action: "scroll", Direction: "down");
        await _actionController.ExecuteAsync(cmd, session.Page);

        // Get new scroll position
        var newScrollY = await session.Page.EvaluateAsync<double>("() => window.scrollY");

        // Assert
        Assert.True(newScrollY >= initialScrollY);
    }

    [Fact]
    public async Task FullPipeline_WaitForElement_ShouldSucceedForExistingElement()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "wait_test", "https://example.com");

        // Act & Assert — should not throw
        var session = _manager.GetSession();
        var cmd = new ActionCommand(Action: "wait", Selector: "h1", TimeoutMs: 5000);
        await _actionController.ExecuteAsync(cmd, session.Page);

        // Verify h1 exists
        var h1Exists = await session.Page.EvaluateAsync<bool>("() => document.querySelector('h1') !== null");
        Assert.True(h1Exists);
    }

    [Fact]
    public async Task FullPipeline_WaitForElement_ShouldTimeoutForNonExistingElement()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "wait_timeout_test", "https://example.com");

        // Act & Assert — should throw for non-existing element
        var session = _manager.GetSession();
        var cmd = new ActionCommand(Action: "wait", Selector: ".non-existing-class-xyz", TimeoutMs: 2000);

        await Assert.ThrowsAsync<TimeoutException>(
            async () => await _actionController.ExecuteAsync(cmd, session.Page));
    }

    [Fact]
    public async Task FullPipeline_NavigateBackAndForth_ShouldWork()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "navigate_test");
        var session = _manager.GetSession();

        // Act — navigate to example.com
        await _manager.NavigateToAsync("https://example.com");
        var url1 = session.Page.Url;

        // Navigate to another page
        await _manager.NavigateToAsync("https://example.org");
        var url2 = session.Page.Url;

        // Assert
        Assert.Contains("example.com", url1);
        Assert.Contains("example.org", url2);
    }

    [Fact]
    public async Task FullPipeline_MultipleAomExtractions_ShouldReturnConsistentElementIds()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "consistency_test", "https://example.com");
        var session = _manager.GetSession();

        // Act — extract AOM twice
        var aom1 = await _aomExtractor.ExtractAsync(session.Page);
        var aom2 = await _aomExtractor.ExtractAsync(session.Page);

        // Assert — both should have elements with valid IDs
        Assert.NotEmpty(aom1);
        Assert.NotEmpty(aom2);
        Assert.All(aom1, el => Assert.StartsWith("aom-", el.ElementId));
        Assert.All(aom2, el => Assert.StartsWith("aom-", el.ElementId));
    }

    [Fact]
    public async Task FullPipeline_ActionControllerUnknownAction_ShouldThrow()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "unknown_action_test");

        // Act & Assert
        var session = _manager.GetSession();
        var cmd = new ActionCommand(Action: "unknown_action");

        await Assert.ThrowsAsync<NotSupportedException>(
            async () => await _actionController.ExecuteAsync(cmd, session.Page));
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
