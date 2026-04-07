using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Tests.Managers;

/// <summary>
/// Unit tests for PlaywrightOptions model.
/// Tests profile directory path calculation and configuration defaults.
/// </summary>
public class PlaywrightOptionsTests
{
    [Fact]
    public void GetProfileDirectory_ShouldReturnCorrectPath_ForGivenPlatformAndAccount()
    {
        // Arrange
        var options = new PlaywrightOptions
        {
            ProfileBasePath = @"C:\AI_Agent_Profiles"
        };

        // Act
        var result = options.GetProfileDirectory("Facebook", "test_account");

        // Assert
        Assert.Equal(@"C:\AI_Agent_Profiles\Facebook\test_account", result);
    }

    [Theory]
    [InlineData("Google", "account1", @"C:\AI_Agent_Profiles\Google\account1")]
    [InlineData("X", "twitter_user", @"C:\AI_Agent_Profiles\X\twitter_user")]
    [InlineData("Facebook", "fb_test_123", @"C:\AI_Agent_Profiles\Facebook\fb_test_123")]
    public void GetProfileDirectory_ShouldHandleMultiplePlatforms(string platform, string account, string expected)
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act
        var result = options.GetProfileDirectory(platform, account);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void DefaultProfileBasePath_ShouldBeCaiAgentProfiles()
    {
        // Arrange & Act
        var options = new PlaywrightOptions();

        // Assert
        Assert.Equal(@"C:\AI_Agent_Profiles", options.ProfileBasePath);
    }

    [Fact]
    public void DefaultHeadless_ShouldBeFalse()
    {
        // Arrange & Act
        var options = new PlaywrightOptions();

        // Assert
        Assert.False(options.Headless);
    }

    [Fact]
    public void DefaultSlowMo_ShouldBe100ms()
    {
        // Arrange & Act
        var options = new PlaywrightOptions();

        // Assert
        Assert.Equal(100, options.SlowMo);
    }

    [Fact]
    public void DefaultTimeout_ShouldBe60Seconds()
    {
        // Arrange & Act
        var options = new PlaywrightOptions();

        // Assert
        Assert.Equal(60000, options.Timeout);
    }

    [Fact]
    public void GetProfileDirectory_WithCustomBasePath_ShouldUseCustomPath()
    {
        // Arrange
        var options = new PlaywrightOptions
        {
            ProfileBasePath = @"D:\Custom\Profiles"
        };

        // Act
        var result = options.GetProfileDirectory("Facebook", "user1");

        // Assert
        Assert.Equal(@"D:\Custom\Profiles\Facebook\user1", result);
    }
}
