namespace BrowserCentricAiAgent.Models;

/// <summary>
/// Configuration for Playwright browser instances.
/// </summary>
public class PlaywrightOptions
{
    public const string SectionName = "Playwright";

    /// <summary>
    /// Base path for storing browser profiles. Default: C:\AI_Agent_Profiles
    /// </summary>
    public string ProfileBasePath { get; set; } = @"C:\AI_Agent_Profiles";

    /// <summary>
    /// Run browser in headless mode. Default: false (visible browser for debugging)
    /// </summary>
    public bool Headless { get; set; } = false;

    /// <summary>
    /// Slow down operations by specified milliseconds. Default: 100
    /// </summary>
    public int SlowMo { get; set; } = 100;

    /// <summary>
    /// Browser timeout in milliseconds. Default: 60000
    /// </summary>
    public int Timeout { get; set; } = 60000;

    /// <summary>
    /// Get the profile directory for a specific platform and account.
    /// Pure path calculation - no side effects.
    /// </summary>
    public string GetProfileDirectory(string platform, string accountName)
    {
        return Path.Combine(ProfileBasePath, platform, accountName);
    }
}
