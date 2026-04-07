using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BrowserCentricAiAgent.Notifiers;
using BrowserCentricAiAgent.Services;

namespace BrowserCentricAiAgent.Tests.EdgeCases;

/// <summary>
/// Edge case tests for TelegramNotifier.
/// Focus: actual behavior verification, not just "no crash".
/// Uses MockHttpHandler to intercept and verify HTTP calls.
/// </summary>
public class TelegramNotifierEdgeCaseTests
{
    private readonly TestLogger<TelegramNotifier> _logger;

    public TelegramNotifierEdgeCaseTests()
    {
        _logger = new TestLogger<TelegramNotifier>();
    }

    [Fact]
    public async Task SendMessage_WithEmptyBotToken_ShouldLogWarningAndNotSend()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler();
        var notifier = CreateNotifier(botToken: "", chatId: "12345", mockHttp);

        // Act
        await notifier.SendMessageAsync("Test message");

        Assert.Contains(_logger.Messages, m => m.Contains("[Warning]") && m.Contains("not configured"));
        Assert.Equal(0, mockHttp.RequestCount);
    }

    [Fact]
    public async Task SendMessage_WithEmptyChatId_ShouldLogWarningAndNotSend()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler();
        var notifier = CreateNotifier(botToken: "fake-token", chatId: "", mockHttp);

        // Act
        await notifier.SendMessageAsync("Test message");

        // Assert
        Assert.Contains(_logger.Messages, m => m.Contains("[Warning]") && m.Contains("not configured"));
        Assert.Equal(0, mockHttp.RequestCount);
    }

    [Fact]
    public async Task SendMessage_WithBothEmpty_ShouldNotSendHttpRequest()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler();
        var notifier = CreateNotifier(botToken: "", chatId: "", mockHttp);

        // Act
        await notifier.SendMessageAsync("Test");

        // Assert
        Assert.Equal(0, mockHttp.RequestCount);
    }

    [Fact]
    public async Task SendMessage_WithValidCredentials_ShouldSendHttpPost()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler(responseCode: System.Net.HttpStatusCode.OK);
        var notifier = CreateNotifier(botToken: "test-token", chatId: "12345", mockHttp);

        // Act
        await notifier.SendMessageAsync("Hello World");

        // Assert — HTTP POST was made
        Assert.Equal(1, mockHttp.RequestCount);
        Assert.Contains("/sendMessage", mockHttp.LastRequestUri?.ToString());
    }

    [Fact]
    public async Task SendMessage_WithInvalidToken_ShouldCatchAndLogError()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler(responseCode: System.Net.HttpStatusCode.Unauthorized);
        var notifier = CreateNotifier(botToken: "invalid-token", chatId: "12345", mockHttp);

        // Act — should not throw (error is logged internally)
        await notifier.SendMessageAsync("Test");

        // Assert — request was made but failed, error logged
        Assert.Equal(1, mockHttp.RequestCount);
        Assert.Contains(_logger.Messages, m => m.Contains("[Error]") && m.Contains("Failed to send"));
    }

    [Fact]
    public async Task SendMessage_WithVeryLongMessage_ShouldStillAttemptToSend()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler(responseCode: System.Net.HttpStatusCode.OK);
        var notifier = CreateNotifier(botToken: "fake", chatId: "fake", mockHttp);
        var longMessage = new string('A', 10000); // Exceeds Telegram 4096 limit

        // Act
        await notifier.SendMessageAsync(longMessage);

        // Assert — HTTP request was still made
        Assert.Equal(1, mockHttp.RequestCount);
    }

    [Fact]
    public async Task SendMessage_WithNullMessage_ShouldNotCrash()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler(responseCode: System.Net.HttpStatusCode.OK);
        var notifier = CreateNotifier(botToken: "fake", chatId: "fake", mockHttp);

        // Act & Assert — should not throw
        await notifier.SendMessageAsync(null!);
    }

    [Fact]
    public async Task SendTaskResult_WithDurationOfZero_ShouldFormatCorrectly()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler(responseCode: System.Net.HttpStatusCode.OK);
        var notifier = CreateNotifier(botToken: "fake", chatId: "fake", mockHttp);
        var result = new TaskResult(
            Success: true, TaskId: "1", TaskName: "Test",
            StepsExecuted: 0, Duration: TimeSpan.Zero, Message: "Done");

        // Act
        await notifier.SendTaskResultAsync(result);

        // Assert
        Assert.Equal(1, mockHttp.RequestCount);
    }

    [Fact]
    public async Task SendError_WithNullErrorMessage_ShouldNotCrash()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler(responseCode: System.Net.HttpStatusCode.OK);
        var notifier = CreateNotifier(botToken: "fake", chatId: "fake", mockHttp);

        // Act
        await notifier.SendErrorAsync("Task", null!);

        // Assert
        Assert.Equal(1, mockHttp.RequestCount);
    }

    [Fact]
    public async Task SendTaskResult_SuccessVsFailure_ShouldUseDifferentEmoji()
    {
        // Arrange
        var mockHttp = new MockHttpMessageHandler(responseCode: System.Net.HttpStatusCode.OK);
        var notifier = CreateNotifier(botToken: "fake", chatId: "fake", mockHttp);

        // Act — success
        await notifier.SendTaskResultAsync(new TaskResult(
            Success: true, TaskId: "1", TaskName: "Succeed",
            StepsExecuted: 1, Duration: TimeSpan.FromSeconds(5), Message: "OK"));

        // Act — failure
        await notifier.SendTaskResultAsync(new TaskResult(
            Success: false, TaskId: "2", TaskName: "Fail",
            StepsExecuted: 3, Duration: TimeSpan.FromSeconds(10), Message: "Error"));

        // Assert — 2 requests made, check ALL bodies for both statuses
        Assert.Equal(2, mockHttp.RequestCount);
        var allBodies = mockHttp.AllRequestBodies.Select(b => System.Net.WebUtility.UrlDecode(b)).ToList();
        Assert.Contains(allBodies, b => b.Contains("Thành công"));
        Assert.Contains(allBodies, b => b.Contains("Thất bại"));
    }

    private TelegramNotifier CreateNotifier(string botToken, string chatId, MockHttpMessageHandler mockHttp)
    {
        var options = new TelegramOptions { BotToken = botToken, ChatId = chatId };
        var factory = new MockHttpClientFactory(mockHttp);
        return new TelegramNotifier(Options.Create(options), _logger, factory);
    }
}

/// <summary>
/// Mock HTTP message handler that tracks ALL requests and returns configurable responses.
/// </summary>
internal class MockHttpMessageHandler : System.Net.Http.HttpMessageHandler
{
    private readonly System.Net.HttpStatusCode _responseCode;

    public int RequestCount { get; private set; }
    public System.Uri? LastRequestUri { get; private set; }
    public string? LastRequestBody { get; private set; }
    public List<string> AllRequestBodies { get; } = new();

    public MockHttpMessageHandler(System.Net.HttpStatusCode responseCode = System.Net.HttpStatusCode.OK)
    {
        _responseCode = responseCode;
    }

    protected override async System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(
        System.Net.Http.HttpRequestMessage request,
        System.Threading.CancellationToken cancellationToken)
    {
        RequestCount++;
        LastRequestUri = request.RequestUri;
        if (request.Content != null)
        {
            LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            AllRequestBodies.Add(LastRequestBody);
        }

        return new System.Net.Http.HttpResponseMessage(_responseCode);
    }
}

/// <summary>
/// IHttpClientFactory that returns a configured HttpClient with mock handler.
/// </summary>
internal class MockHttpClientFactory : IHttpClientFactory
{
    private readonly MockHttpMessageHandler _handler;

    public MockHttpClientFactory(MockHttpMessageHandler handler)
    {
        _handler = handler;
    }

    public System.Net.Http.HttpClient CreateClient(string name)
    {
        return new System.Net.Http.HttpClient(_handler)
        {
            BaseAddress = new System.Uri("https://api.telegram.org")
        };
    }
}
