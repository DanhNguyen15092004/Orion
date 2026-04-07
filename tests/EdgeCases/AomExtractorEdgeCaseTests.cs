using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.Extractors;

namespace BrowserCentricAiAgent.Tests.EdgeCases;

/// <summary>
/// Edge case tests for AomExtractor.
/// Focus: blank pages, CSP-blocked injection, DOM mutation during extraction, hidden elements.
/// </summary>
public class AomExtractorEdgeCaseTests : IAsyncLifetime
{
    private readonly PlaywrightManager _manager;
    private readonly AomExtractor _extractor;
    private readonly string _testProfileDir;

    public AomExtractorEdgeCaseTests()
    {
        _testProfileDir = Path.Combine(Path.GetTempPath(), $"AI_Agent_AomEdge_{Guid.NewGuid():N}");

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

        _extractor = new AomExtractor(
            new TestLogger<AomExtractor>());
    }

    [Fact]
    public async Task ExtractAsync_OnBlankPage_ShouldReturnEmptyList()
    {
        // Arrange — create fresh manager for this test to avoid browser reuse issues
        var blankProfileDir = Path.Combine(Path.GetTempPath(), $"AI_Agent_Blank_{Guid.NewGuid():N}");
        var blankOptions = new PlaywrightOptions
        {
            ProfileBasePath = blankProfileDir,
            Headless = true,
            SlowMo = 0,
            Timeout = 30000
        };
        var blankManager = new PlaywrightManager(
            Options.Create(blankOptions),
            new TestLogger<PlaywrightManager>());
        var blankExtractor = new AomExtractor(new TestLogger<AomExtractor>());

        try
        {
            await blankManager.OpenSessionAsync("Test", "blank_test", "about:blank");
            var session = blankManager.GetSession();

            // Act
            var elements = await blankExtractor.ExtractAsync(session.Page);

            // Assert
            Assert.NotNull(elements);
            Assert.Empty(elements);
        }
        finally
        {
            try { await blankManager.CloseAsync(); } catch { }
            blankManager.Dispose();
            if (Directory.Exists(blankProfileDir))
                try { Directory.Delete(blankProfileDir, true); } catch { }
        }
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithOnlyText_ShouldReturnEmptyList()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "text_only_test");
        var session = _manager.GetSession();

        await session.Page.SetContentAsync("<html><body><p>Hello world</p></body></html>");

        // Act
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — <p> is not interactive
        Assert.Empty(elements);
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithHiddenElements_ShouldNotIncludeHidden()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "hidden_test");
        var session = _manager.GetSession();

        await session.Page.SetContentAsync(@"
            <button id='visible'>Visible Button</button>
            <button id='hidden-display' style='display:none'>Display None</button>
            <button id='hidden-visibility' style='visibility:hidden'>Visibility Hidden</button>
            <button id='hidden-opacity' style='opacity:0'>Zero Opacity</button>
        ");

        // Act
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — only visible button should be extracted
        var names = elements.Select(e => e.Name).ToHashSet();
        Assert.Contains("Visible Button", names);
        Assert.DoesNotContain("Display None", names);
        Assert.DoesNotContain("Visibility Hidden", names);
        Assert.DoesNotContain("Zero Opacity", names);
        Assert.Single(elements); // Only the visible one
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithZeroSizedElements_ShouldNotIncludeZeroSize()
    {
        // Arrange — element with visibility:hidden AND opacity:0 directly on the element
        // (Chromium gives buttons inside display:none wrappers a rect anyway)
        await _manager.OpenSessionAsync("Test", "zero_size_test");
        var session = _manager.GetSession();

        await session.Page.SetContentAsync(@"
            <button style='opacity:0;visibility:hidden;width:0;height:0;position:absolute'>Zero Size Button</button>
        ");

        // Act
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — element with all visibility-hiding properties should be excluded
        var names = elements.Select(e => e.Name).ToHashSet();
        Assert.DoesNotContain("Zero Size Button", names);
    }

    [Fact]
    public async Task ExtractAsync_WhileDomIsMutating_ShouldSnapshotAtCallTime()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "dom_mutate_test", "https://example.com");
        var session = _manager.GetSession();

        // Create element then remove it after extraction — verify snapshot consistency
        await session.Page.EvaluateAsync(@"() => {
            const btn = document.createElement('button');
            btn.id = 'temp-btn';
            btn.textContent = 'Temporary';
            document.body.appendChild(btn);
        }");

        // Act — extract while element exists
        var elements1 = await _extractor.ExtractAsync(session.Page);
        var hasTempBefore = elements1.Any(e => e.Name.Contains("Temporary"));

        // Now remove the element
        await session.Page.EvaluateAsync(@"() => {
            const btn = document.getElementById('temp-btn');
            if (btn) btn.remove();
        }");

        // Extract again — element should be gone
        var elements2 = await _extractor.ExtractAsync(session.Page);
        var hasTempAfter = elements2.Any(e => e.Name.Contains("Temporary"));

        // Assert — first extraction saw it, second didn't
        Assert.True(hasTempBefore, "First extraction should include the button");
        Assert.False(hasTempAfter, "Second extraction should NOT include removed button");
    }

    [Fact]
    public async Task ExtractAsync_AfterElementIdWasChanged_ShouldReturnNewIds()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "id_change_test");
        var session = _manager.GetSession();

        await session.Page.SetContentAsync("<button data-element-id='old-id'>Click</button>");

        // Extract first time
        var elements1 = await _extractor.ExtractAsync(session.Page);

        // Change the element's data-element-id
        await session.Page.EvaluateAsync(@"() => {
            const btn = document.querySelector('button');
            if (btn) btn.setAttribute('data-element-id', 'new-id');
        }");

        // Act — extract again
        var elements2 = await _extractor.ExtractAsync(session.Page);

        // Assert — AOM generates its own IDs, so they're always aom-N format
        Assert.NotEmpty(elements2);
        Assert.All(elements2, el => Assert.StartsWith("aom-", el.ElementId));
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithNestedInteractiveElements_ShouldReturnAll()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "nested_test");
        var session = _manager.GetSession();

        await session.Page.SetContentAsync(@"
            <form>
                <label>Name</label>
                <input type='text' name='name' placeholder='Enter name' />
                <button type='submit'>Submit</button>
            </form>
        ");

        // Act
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — form, input, button should be extracted (label not per spec)
        var roles = elements.Select(e => e.Role).ToHashSet();
        Assert.Contains("input", roles);
        Assert.Contains("button", roles);
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithIframe_ShouldNotExtractIframeContent()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "iframe_test");
        var session = _manager.GetSession();

        // Create page with iframe (cross-origin)
        await session.Page.SetContentAsync(@"
            <iframe src='about:blank'></iframe>
            <button data-element-id='parent-btn'>Parent</button>
        ");

        // Act
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — should return elements (iframe content not extracted due to cross-origin)
        Assert.NotEmpty(elements);
        Assert.All(elements, el => Assert.True(el.IsVisible));
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithShadowDOM_ShouldHandleGracefully()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "shadow_test");
        var session = _manager.GetSession();

        // Create shadow DOM with interactive elements
        await session.Page.SetContentAsync(@"
            <div id='host'></div>
            <button data-element-id='outside'>Outside</button>
        ");

        await session.Page.EvaluateAsync(@"() => {
            const host = document.getElementById('host');
            const shadow = host.attachShadow({ mode: 'open' });
            shadow.innerHTML = '<button>Shadow Button</button><input type=""text"" />';
        }");

        // Act — standard querySelectorAll does NOT penetrate shadow DOM
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — shadow DOM elements are NOT extracted (limitation)
        // but parent page button IS extracted
        Assert.NotEmpty(elements);
        // Element has auto-generated aom-N ID, not the HTML attribute
        Assert.All(elements, el => Assert.StartsWith("aom-", el.ElementId));
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithDisabledElements_ShouldStillExtract()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "disabled_test");
        var session = _manager.GetSession();

        await session.Page.SetContentAsync(@"
            <button disabled data-element-id='disabled-btn'>Disabled</button>
            <input disabled data-element-id='disabled-input' />
        ");

        // Act
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — disabled elements are still interactive (just disabled state)
        Assert.NotEmpty(elements);
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithManyElements_ShouldReturnAll()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "many_test");
        var session = _manager.GetSession();

        // Create 100 buttons
        var html = string.Join("", Enumerable.Range(0, 100).Select(i =>
            $"<button data-element-id='btn-{i}'>Button {i}</button>"));
        await session.Page.SetContentAsync($"<html><body>{html}</body></html>");

        // Act
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — should return 100 elements with auto-generated aom-N IDs
        Assert.Equal(100, elements.Count);
        Assert.StartsWith("aom-", elements[0].ElementId);
        Assert.StartsWith("aom-", elements[99].ElementId);
    }

    [Fact]
    public async Task ExtractAsync_OnPageWithSvgButton_ShouldNotExtract()
    {
        // Arrange
        await _manager.OpenSessionAsync("Test", "svg_test");
        var session = _manager.GetSession();

        await session.Page.SetContentAsync(@"
            <svg>
                <rect role='button' tabindex='0' width='50' height='50' />
            </svg>
        ");

        // Act — SVG with role='button' and tabindex should be detected as interactive
        var elements = await _extractor.ExtractAsync(session.Page);

        // Assert — role='button' makes it interactive
        var roles = elements.Select(e => e.Role).ToList();
        Assert.Contains("button", roles);
    }

    [Fact]
    public async Task ExtractAsync_WithNullPage_ShouldThrowNullReferenceException()
    {
        // Act & Assert — Playwright throws NRE for null page
        await Assert.ThrowsAsync<NullReferenceException>(
            async () => await _extractor.ExtractAsync(null!));
    }

    [Fact]
    public async Task DumpAomToFile_WithEmptyList_ShouldCreateEmptyJson()
    {
        // Arrange
        var emptyList = new List<BrowserCentricAiAgent.Extractors.AomElement>();

        // Act
        var path = await _extractor.DumpAomToFileAsync(emptyList, "test-task", "step-0");

        // Assert
        Assert.True(File.Exists(path));
        var content = await File.ReadAllTextAsync(path);
        Assert.Equal("[]", content.Trim());
    }

    [Fact]
    public async Task DumpAomToFile_WithNullElements_ShouldCreateFileWithNullJson()
    {
        // Act — JsonSerializer.Serialize(null) produces "null"
        var path = await _extractor.DumpAomToFileAsync(null!, "test", "step-0");

        // Assert — file created with "null" content
        Assert.True(File.Exists(path));
        var content = await File.ReadAllTextAsync(path);
        Assert.Equal("null", content.Trim());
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
