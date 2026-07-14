using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class ScenarioInformationCenterService
{
    public ScenarioInformationCenterSummary Analyze(string routePath)
    {
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            return ScenarioInformationCenterSummary.Empty;
        }

        var scenariosRoot = Path.Combine(routePath, "Scenarios");
        if (!Directory.Exists(scenariosRoot))
        {
            return new ScenarioInformationCenterSummary(false, routePath, 0, "No Scenarios folder found for the selected route.", Array.Empty<ScenarioInformationItem>());
        }

        var scenarios = new List<ScenarioInformationItem>();
        foreach (var scenarioPath in SafeDirectories(scenariosRoot))
        {
            scenarios.Add(ReadScenario(scenarioPath));
        }

        var summary = scenarios.Count == 0
            ? "Scenarios folder is present, but no scenario folders were detected."
            : $"{scenarios.Count:N0} scenario(s) detected and indexed for read-only information preview.";

        return new ScenarioInformationCenterSummary(true, routePath, scenarios.Count, summary, scenarios);
    }

    private static ScenarioInformationItem ReadScenario(string scenarioPath)
    {
        var guid = Path.GetFileName(scenarioPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var propertiesPath = FindScenarioProperties(scenarioPath);
        var name = guid;
        var type = GuessScenarioType(scenarioPath, propertiesPath);
        var author = "—";
        var description = "No scenario description found.";

        if (!string.IsNullOrWhiteSpace(propertiesPath) && File.Exists(propertiesPath))
        {
            try
            {
                var document = XDocument.Load(propertiesPath);
                name = TryReadXmlValue(document, "DisplayName", "Name", "Title", "English", "Russian", "German", "Spanish", "French", "Italian", "Other") ?? name;
                author = TryReadXmlValue(document, "Author", "Creator", "Developer", "Provider") ?? author;
                description = TryReadXmlValue(document, "Description", "Briefing", "Brief", "Desc") ?? description;
                type = TryReadXmlValue(document, "ScenarioType", "Type", "ScenarioClass") ?? type;
            }
            catch
            {
                // Scenario metadata must never block route selection.
            }
        }

        var modified = GetModifiedText(scenarioPath);
        var sizeText = FormatBytes(GetDirectorySizeSafe(scenarioPath));
        var thumbnail = FindScenarioThumbnail(scenarioPath);

        return new ScenarioInformationItem(
            name,
            guid,
            NormalizeScenarioType(type),
            author,
            scenarioPath,
            modified,
            sizeText,
            thumbnail,
            description);
    }

    private static string FindScenarioProperties(string scenarioPath)
    {
        var candidates = new[]
        {
            Path.Combine(scenarioPath, "ScenarioProperties.xml"),
            Path.Combine(scenarioPath, "ScenarioProperties.bin"),
            Path.Combine(scenarioPath, "Scenario.xml")
        };

        return candidates.FirstOrDefault(File.Exists) ?? string.Empty;
    }

    private static string GuessScenarioType(string scenarioPath, string propertiesPath)
    {
        var source = (scenarioPath + " " + propertiesPath).ToLowerInvariant();
        if (source.Contains("career")) return "Career";
        if (source.Contains("freeroam") || source.Contains("free roam")) return "Free Roam";
        if (source.Contains("quickdrive") || source.Contains("quick drive")) return "Quick Drive";
        if (source.Contains("standard")) return "Standard";
        return "Standard / Unknown";
    }

    private static string NormalizeScenarioType(string type)
    {
        if (string.IsNullOrWhiteSpace(type)) return "Standard / Unknown";
        var normalized = type.Trim();
        if (normalized.Contains("Career", StringComparison.OrdinalIgnoreCase)) return "Career";
        if (normalized.Contains("Free", StringComparison.OrdinalIgnoreCase)) return "Free Roam";
        if (normalized.Contains("Quick", StringComparison.OrdinalIgnoreCase)) return "Quick Drive";
        if (normalized.Contains("Standard", StringComparison.OrdinalIgnoreCase)) return "Standard";
        return normalized.Length > 80 ? normalized[..80] + "..." : normalized;
    }

    private static string? TryReadXmlValue(XDocument document, params string[] names)
    {
        foreach (var name in names)
        {
            var value = document.Descendants()
                .Where(e => e.Name.LocalName.Contains(name, StringComparison.OrdinalIgnoreCase))
                .Select(e => (e.Value ?? string.Empty).Trim())
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v) && v.Length < 1000);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Length > 260 ? value[..260] + "..." : value;
            }
        }

        return null;
    }

    private static IEnumerable<string> SafeDirectories(string path)
    {
        try
        {
            return Directory.EnumerateDirectories(path).ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static long GetDirectorySizeSafe(string path)
    {
        try
        {
            return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Take(5000)
                .Sum(file =>
                {
                    try { return new FileInfo(file).Length; }
                    catch { return 0L; }
                });
        }
        catch
        {
            return 0L;
        }
    }

    private static string GetModifiedText(string path)
    {
        try
        {
            return Directory.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm");
        }
        catch
        {
            return "—";
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "—";
        string[] units = { "B", "KB", "MB", "GB" };
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.##} {units[unit]}";
    }

    private static string FindScenarioThumbnail(string scenarioPath)
    {
        try
        {
            var preferred = new[] { "ScenarioImage.png", "ScenarioImage.jpg", "Thumbnail.png", "Thumbnail.jpg", "image.png", "image.jpg" };
            foreach (var name in preferred)
            {
                var direct = Path.Combine(scenarioPath, name);
                if (File.Exists(direct)) return direct;
            }

            return Directory.EnumerateFiles(scenarioPath, "*", SearchOption.AllDirectories)
                .Take(250)
                .FirstOrDefault(file => file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                                     || file.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                                     || file.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                                     || file.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}

public sealed record ScenarioInformationCenterSummary(
    bool IsValid,
    string RoutePath,
    int ScenarioCount,
    string Summary,
    IReadOnlyList<ScenarioInformationItem> Scenarios)
{
    public static ScenarioInformationCenterSummary Empty { get; } = new(false, string.Empty, 0, "Select a route to load scenario information.", Array.Empty<ScenarioInformationItem>());
}

public sealed record ScenarioInformationItem(
    string DisplayName,
    string Guid,
    string ScenarioType,
    string Author,
    string ScenarioPath,
    string ModifiedDate,
    string SizeText,
    string ThumbnailPath,
    string Description);
