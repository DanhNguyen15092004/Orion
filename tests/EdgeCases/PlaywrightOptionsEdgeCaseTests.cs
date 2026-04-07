using BrowserCentricAiAgent.Models;

namespace BrowserCentricAiAgent.Tests.EdgeCases;

/// <summary>
/// Edge case tests for PlaywrightOptions.
/// Focus: null/empty inputs, special characters, path limits, invalid config.
/// </summary>
public class PlaywrightOptionsEdgeCaseTests
{
    [Fact]
    public void GetProfileDirectory_WithNullPlatform_ShouldThrowArgumentNullException()
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act & Assert — Path.Combine throws ArgumentNullException for null args
        Assert.Throws<ArgumentNullException>(() => options.GetProfileDirectory(null!, "account1"));
    }

    [Fact]
    public void GetProfileDirectory_WithNullAccount_ShouldReturnNullOrEmptyPath()
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => options.GetProfileDirectory("Facebook", null!));
    }

    [Fact]
    public void GetProfileDirectory_WithEmptyPlatform_ShouldReturnPartialPath()
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act
        var result = options.GetProfileDirectory("", "account1");

        // Assert — should produce an invalid-looking path, not crash
        Assert.Contains("account1", result);
    }

    [Fact]
    public void GetProfileDirectory_WithEmptyAccount_ShouldReturnPartialPath()
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act
        var result = options.GetProfileDirectory("Facebook", "");

        // Assert
        Assert.Contains("Facebook", result);
    }

    [Theory]
    [InlineData("Face<book>", "acc\"ount")]
    [InlineData("Face|book", "acc|ount")]
    [InlineData("Face?book", "acc?ount")]
    [InlineData("Face*book", "acc*ount")]
    [InlineData("Face:book", "acc:ount")]
    [InlineData("Face\\book", "acc\\ount")]
    [InlineData("Face/book", "acc/ount")]
    public void GetProfileDirectory_WithInvalidPathCharacters_ShouldProduceInvalidPath(string platform, string account)
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act
        var result = options.GetProfileDirectory(platform, account);

        // Assert — path is produced but may contain invalid chars
        // These paths will fail if Directory.CreateDirectory is called
        Assert.Contains(platform, result);
        Assert.Contains(account, result);
    }

    [Fact]
    public void GetProfileDirectory_WithVeryLongNames_ShouldExceedMaxPath()
    {
        // Arrange
        var options = new PlaywrightOptions();
        var longName = new string('A', 200);

        // Act
        var result = options.GetProfileDirectory(longName, longName);

        // Assert — path exceeds Windows MAX_PATH (260)
        Assert.True(result.Length > 260);
    }

    [Fact]
    public void GetProfileDirectory_WithUnicodeCharacters_ShouldPreserveUnicode()
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act
        var result = options.GetProfileDirectory("Facebook_测试", "日本語アカウント");

        // Assert
        Assert.Contains("测试", result);
        Assert.Contains("日本語", result);
    }

    [Fact]
    public void GetProfileDirectory_WithWhitespaceOnly_ShouldProducePathWithSpaces()
    {
        // Arrange
        var options = new PlaywrightOptions();

        // Act
        var result = options.GetProfileDirectory("   ", "   ");

        // Assert
        Assert.Contains("   ", result);
    }

    [Fact]
    public void PlaywrightOptions_WithNegativeSlowMo_ShouldStillAccept()
    {
        // Arrange & Act
        var options = new PlaywrightOptions { SlowMo = -100 };

        // Assert — no validation, negative value accepted
        Assert.Equal(-100, options.SlowMo);
    }

    [Fact]
    public void PlaywrightOptions_WithZeroTimeout_ShouldAccept()
    {
        // Arrange & Act
        var options = new PlaywrightOptions { Timeout = 0 };

        // Assert — no validation, zero timeout accepted (will cause instant timeout)
        Assert.Equal(0, options.Timeout);
    }

    [Fact]
    public void PlaywrightOptions_WithEmptyProfileBasePath_ShouldProduceRelativePath()
    {
        // Arrange
        var options = new PlaywrightOptions { ProfileBasePath = "" };

        // Act
        var result = options.GetProfileDirectory("Facebook", "user1");

        // Assert — relative path, not absolute
        Assert.Equal(Path.Combine("", "Facebook", "user1"), result);
    }
}
