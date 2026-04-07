using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.AI;
using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Tests.EdgeCases;

internal sealed class FakeDashScopeHandler : HttpMessageHandler
{
    private readonly string _responseContent;
    private readonly HttpStatusCode _statusCode;

    public FakeDashScopeHandler(string aiJson, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        _statusCode = statusCode;
        // Wrap in a DashScope-compatible response envelope
        var envelope = new
        {
            choices = new[]
            {
                new { message = new { role = "assistant", content = aiJson } }
            }
        };
        _responseContent = JsonSerializer.Serialize(envelope);
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_responseContent, Encoding.UTF8, "application/json")
        };
        return Task.FromResult(response);
    }
}

/// <summary>
/// Minimal IHttpClientFactory backed by a single handler.
/// </summary>
internal sealed class FakeHttpClientFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;
    public FakeHttpClientFactory(HttpMessageHandler handler) => _handler = handler;
    public HttpClient CreateClient(string name) => new(_handler);
}

// --------------- Helpers ---------------

internal static class AiBrainFactory
{
    public static AiBrain Create(string aiJsonResponse, HttpStatusCode status = HttpStatusCode.OK)
    {
        var logger = new TestLogger<AiBrain>();
        var handler = new FakeDashScopeHandler(aiJsonResponse, status);
        var factory = new FakeHttpClientFactory(handler);
        var options = Options.Create(new DashScopeOptions
        {
            ApiKey = "test-key",
            Model = "qwen-max",
            MaxTokens = 100,
            Temperature = 0.1
        });
        return new AiBrain(logger, factory, options);
    }

    private static string DoneJson(string reason = "Task completed") =>
        JsonSerializer.Serialize(new { status = "done", thought = "Done.", reason, confidence = 0.99 });

    public static AiBrain CreateStubDone() => Create(DoneJson());
}

// --------------- Tests ---------------

/// <summary>
/// Edge case tests for AiBrain with real DashScope integration (using fake HTTP).
/// </summary>
public class AiBrainEdgeCaseTests
{
    [Fact]
    public async Task ThinkAsync_WhenApiReturnsDone_ShouldReturnDoneStatus()
    {
        var brain = AiBrainFactory.CreateStubDone();

        var result = await brain.ThinkAsync("Login to Facebook", "[]", new List<string>(), CancellationToken.None);

        Assert.Equal("done", result.Status);
    }

    [Fact]
    public async Task ThinkAsync_WhenApiReturnsContinueWithClickAction_ShouldReturnActionCommand()
    {
        var aiJson = JsonSerializer.Serialize(new
        {
            status = "continue",
            thought = "Need to click login button",
            action = new { action = "click", elementId = "btn-login" },
            confidence = 0.95
        });

        var brain = AiBrainFactory.Create(aiJson);
        var result = await brain.ThinkAsync("Login", "[]", new List<string>(), CancellationToken.None);

        Assert.Equal("continue", result.Status);
        Assert.NotNull(result.Action);
        Assert.Equal("click", result.Action.Action);
        Assert.Equal("btn-login", result.Action.ElementId);
        Assert.InRange(result.Confidence, 0.0, 1.0);
    }

    [Fact]
    public async Task ThinkAsync_WhenApiReturnsTypeAction_ShouldReturnTextInCommand()
    {
        var aiJson = JsonSerializer.Serialize(new
        {
            status = "continue",
            thought = "Typing credentials",
            action = new { action = "type", elementId = "input-email", text = "user@example.com" },
            confidence = 0.9
        });

        var brain = AiBrainFactory.Create(aiJson);
        var result = await brain.ThinkAsync("Login", "[]", new List<string>(), CancellationToken.None);

        Assert.Equal("continue", result.Status);
        Assert.Equal("type", result.Action?.Action);
        Assert.Equal("user@example.com", result.Action?.Text);
    }

    [Fact]
    public async Task ThinkAsync_WhenApiReturnsNavigateAction_ShouldReturnUrl()
    {
        var aiJson = JsonSerializer.Serialize(new
        {
            status = "continue",
            thought = "Need to go to login page",
            action = new { action = "navigate", url = "https://example.com/login" },
            confidence = 0.85
        });

        var brain = AiBrainFactory.Create(aiJson);
        var result = await brain.ThinkAsync("Login", "[]", new List<string>(), CancellationToken.None);

        Assert.Equal("continue", result.Status);
        Assert.Equal("navigate", result.Action?.Action);
        Assert.Equal("https://example.com/login", result.Action?.Url);
    }

    [Fact]
    public async Task ThinkAsync_WhenApiReturnsError_ShouldReturnErrorStatus()
    {
        var aiJson = JsonSerializer.Serialize(new
        {
            status = "error",
            thought = "Cannot find login button",
            reason = "Login form not found on page",
            confidence = 0.3
        });

        var brain = AiBrainFactory.Create(aiJson);
        var result = await brain.ThinkAsync("Login", "[]", new List<string>(), CancellationToken.None);

        Assert.Equal("error", result.Status);
        Assert.NotNull(result.Reason);
    }

    [Fact]
    public async Task ThinkAsync_WhenApiReturnsHttpError_ShouldReturnErrorResult()
    {
        var brain = AiBrainFactory.Create("{}", HttpStatusCode.Unauthorized);

        var result = await brain.ThinkAsync("task", "[]", new List<string>(), CancellationToken.None);

        Assert.Equal("error", result.Status);
        Assert.NotNull(result.Reason);
    }

    [Fact]
    public async Task ThinkAsync_WhenApiReturnsMalformedJson_ShouldReturnError()
    {
        // The envelope is valid but content is not valid AiJsonResponse JSON
        var brain = AiBrainFactory.Create("not-json-at-all");

        var result = await brain.ThinkAsync("task", "[]", new List<string>(), CancellationToken.None);

        Assert.Equal("error", result.Status);
    }

    [Fact]
    public async Task ThinkAsync_WhenCancelled_ShouldThrowOperationCanceled()
    {
        var brain = AiBrainFactory.CreateStubDone();
        var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => brain.ThinkAsync("task", "[]", new List<string>(), cts.Token));
    }

    [Fact]
    public async Task ThinkAsync_WithEmptyTask_ShouldNotCrash()
    {
        var brain = AiBrainFactory.CreateStubDone();
        var result = await brain.ThinkAsync("", "[]", new List<string>(), CancellationToken.None);
        Assert.NotNull(result);
    }

    [Fact]
    public async Task ThinkAsync_WithNullHistory_ShouldNotCrash()
    {
        var brain = AiBrainFactory.CreateStubDone();
        // null! is passed — should not crash
        var result = await brain.ThinkAsync("task", "[]", null!, CancellationToken.None);
        Assert.NotNull(result);
    }

    [Fact]
    public async Task ThinkAsync_WithVeryLongAomJson_ShouldNotCrash()
    {
        var brain = AiBrainFactory.CreateStubDone();
        var hugeAom = new string('A', 100_000);
        var result = await brain.ThinkAsync("task", hugeAom, new List<string>(), CancellationToken.None);
        Assert.NotNull(result);
    }

    [Fact]
    public async Task ThinkAsync_WithLongHistory_ShouldNotCrash()
    {
        var brain = AiBrainFactory.CreateStubDone();
        var longHistory = Enumerable.Range(0, 100).Select(i => $"Step {i}: clicked btn-{i}").ToList();
        var result = await brain.ThinkAsync("task", "[]", longHistory, CancellationToken.None);
        Assert.NotNull(result);
    }

    [Fact]
    public async Task ThinkAsync_MultipleCalls_ShouldWork()
    {
        var brain = AiBrainFactory.CreateStubDone();
        for (int i = 0; i < 5; i++)
        {
            var result = await brain.ThinkAsync($"task-{i}", "[]", new List<string>(), CancellationToken.None);
            Assert.Equal("done", result.Status);
        }
    }

    // Record immutability / equality tests — unchanged

    [Fact]
    public void AiBrainResult_WithNegativeConfidence_ShouldAccept()
    {
        var result = new AiBrainResult(Status: "done", Confidence: -1.0);
        Assert.Equal(-1.0, result.Confidence);
    }

    [Fact]
    public void AiBrainResult_WithConfidenceGreaterThanOne_ShouldAccept()
    {
        var result = new AiBrainResult(Status: "done", Confidence: 999.0);
        Assert.Equal(999.0, result.Confidence);
    }

    [Fact]
    public void AiBrainResult_WithDoneStatusButAlsoHasAction_ShouldAccept()
    {
        var result = new AiBrainResult(
            Status: "done",
            Action: new ActionCommand(Action: "click", ElementId: "btn-1"),
            Reason: "Task done but here's one more");

        Assert.Equal("done", result.Status);
        Assert.NotNull(result.Action);
        Assert.NotNull(result.Reason);
    }

    [Fact]
    public void ActionCommand_WithAllNulls_ShouldAccept()
    {
        var cmd = new ActionCommand(Action: null!);
        Assert.Null(cmd.Action);
    }

    [Fact]
    public void ActionCommand_WithNegativeTimeout_ShouldAccept()
    {
        var cmd = new ActionCommand(Action: "wait", TimeoutMs: -5000);
        Assert.Equal(-5000, cmd.TimeoutMs);
    }

    [Fact]
    public void ActionCommand_WithExtremelyLongThought_ShouldAccept()
    {
        var longThought = new string('T', 10000);
        var cmd = new ActionCommand(Action: "click", Thought: longThought);
        Assert.Equal(10000, cmd.Thought!.Length);
    }

    [Fact]
    public void AiBrainResult_RecordEquality_ShouldCompareAllFields()
    {
        var r1 = new AiBrainResult(Status: "done", Confidence: 0.95, Reason: "OK");
        var r2 = new AiBrainResult(Status: "done", Confidence: 0.95, Reason: "OK");
        var r3 = new AiBrainResult(Status: "done", Confidence: 0.50, Reason: "OK");

        Assert.Equal(r1, r2);
        Assert.NotEqual(r1, r3);
    }
}
