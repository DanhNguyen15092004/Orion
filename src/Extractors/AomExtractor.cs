using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace BrowserCentricAiAgent.Extractors;

/// <summary>
/// Represents an interactive element extracted from the Accessibility Object Model.
/// </summary>
public record AomElement(
    string ElementId,
    string Role,
    string Name,
    string Placeholder,
    BoundingBox? BoundingBox,
    bool IsVisible
);

/// <summary>
/// 2D bounding box for element positioning.
/// </summary>
public record BoundingBox(double X, double Y, double Width, double Height);

/// <summary>
/// Extracts Accessibility Object Model (AOM) data from web pages.
/// Injects JavaScript to get structured data of interactive elements only.
/// Returns JSON - no raw HTML.
/// IPage is passed per-call — no constructor injection for stateful objects.
/// </summary>
public class AomExtractor
{
    private readonly ILogger<AomExtractor> _logger;

    public AomExtractor(ILogger<AomExtractor> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Extract AOM data from the given page.
    /// Only returns interactive elements.
    /// </summary>
    public async Task<List<AomElement>> ExtractAsync(IPage page, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("[{Timestamp}] AOM_EXTRACT | Start", DateTime.UtcNow.ToString("O"));

        // JavaScript to extract AOM data
        const string extractScript = @"
            () => {
                const interactiveTags = new Set([
                    'button', 'input', 'textarea', 'select', 'a'
                ]);

                const interactiveRoles = new Set([
                    'button', 'link', 'textbox', 'checkbox', 'radio',
                    'combobox', 'listbox', 'menuitem', 'menuitemcheckbox',
                    'menuitemradio', 'option', 'slider', 'spinbutton',
                    'switch', 'tab', 'treeitem'
                ]);

                const elements = [];
                const allElements = document.querySelectorAll('*');
                let idCounter = 0;

                for (const el of allElements) {
                    const tag = el.tagName.toLowerCase();
                    const role = el.getAttribute('role') || '';
                    const isInteractive =
                        interactiveTags.has(tag) ||
                        interactiveRoles.has(role.toLowerCase()) ||
                        el.onclick !== null ||
                        el.getAttribute('tabindex') !== null ||
                        el.getAttribute('aria-label') !== null;

                    if (!isInteractive) continue;

                    const rect = el.getBoundingClientRect();
                    const style = window.getComputedStyle(el);
                    const isVisible = rect.width > 0 && rect.height > 0 &&
                                      style.visibility !== 'hidden' &&
                                      style.display !== 'none' &&
                                      style.opacity !== '0';

                    if (!isVisible) continue;

                    // Tag the element so ActionController can locate it later
                    const elementId = `aom-${idCounter++}`;
                    el.setAttribute('data-element-id', elementId);

                    elements.push({
                        elementId: elementId,
                        role: role || tag,
                        name: el.getAttribute('aria-label') ||
                              el.getAttribute('alt') ||
                              el.getAttribute('title') ||
                              el.innerText?.substring(0, 100) || '',
                        placeholder: el.getAttribute('placeholder') || '',
                        boundingBox: {
                            x: Math.round(rect.x),
                            y: Math.round(rect.y),
                            width: Math.round(rect.width),
                            height: Math.round(rect.height)
                        },
                        isVisible: isVisible
                    });
                }

                return elements;
            }
        ";

        try
        {
            var result = await page.EvaluateAsync<List<AomElementDto>>(extractScript);

            var elements = result?.Select(dto => new AomElement(
                ElementId: dto.ElementId,
                Role: dto.Role,
                Name: dto.Name,
                Placeholder: dto.Placeholder,
                BoundingBox: dto.BoundingBox != null
                    ? new BoundingBox(dto.BoundingBox.X, dto.BoundingBox.Y, dto.BoundingBox.Width, dto.BoundingBox.Height)
                    : null,
                IsVisible: dto.IsVisible
            )).ToList() ?? new List<AomElement>();

            _logger.LogDebug("[{Timestamp}] AOM_EXTRACT | Found {Count} interactive elements",
                DateTime.UtcNow.ToString("O"), elements.Count);

            return elements;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{Timestamp}] AOM_EXTRACT | Failed to extract AOM",
                DateTime.UtcNow.ToString("O"));
            throw;
        }
    }

    /// <summary>
    /// Export AOM data to JSON file for debugging.
    /// Called on errors for diagnostic purposes.
    /// </summary>
    public async Task<string> DumpAomToFileAsync(List<AomElement> elements, string taskId, string stepName)
    {
        var dumpDir = Path.Combine("logs", "aom-dumps");
        Directory.CreateDirectory(dumpDir);

        var fileName = $"aom-{taskId}-{stepName}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json";
        var filePath = Path.Combine(dumpDir, fileName);

        var json = System.Text.Json.JsonSerializer.Serialize(elements, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });

        await File.WriteAllTextAsync(filePath, json);
        _logger.LogWarning("AOM dumped to: {FilePath}", filePath);

        return filePath;
    }

    // Internal DTO for deserialization from JS
    private record AomElementDto(
        string ElementId,
        string Role,
        string Name,
        string Placeholder,
        BoundingBoxDto? BoundingBox,
        bool IsVisible
    );

    private record BoundingBoxDto(double X, double Y, double Width, double Height);
}
