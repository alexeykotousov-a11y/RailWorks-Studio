using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class ScenarioHealthSummaryService
{
    public ScenarioHealthSummary Analyze(string scenarioPath, ScenarioStructureSummary? structure = null)
    {
        if (string.IsNullOrWhiteSpace(scenarioPath) || !Directory.Exists(scenarioPath))
        {
            return ScenarioHealthSummary.Empty;
        }

        structure ??= new ScenarioStructureAnalyzerService().Analyze(scenarioPath);

        var files = SafeFiles(scenarioPath).ToArray();
        var directoryCount = SafeDirectories(scenarioPath).Count();
        var hasProperties = HasScenarioProperties(scenarioPath);
        var hasScenarioData = files.Any(IsScenarioDataFile);
        var hasThumbnail = files.Any(IsImageFile);
        var emptyFolder = files.Length == 0 && directoryCount == 0;
        var largeFileCount = files.Count(IsLargeFile);
        var suspiciousFileCount = files.Count(IsSuspiciousFile);

        var issues = new List<string>();
        var warnings = new List<string>();
        var passed = new List<string>();

        if (emptyFolder)
        {
            issues.Add("Scenario folder is empty or cannot be indexed.");
        }
        else
        {
            passed.Add("Scenario folder is readable.");
        }

        if (!hasProperties)
        {
            warnings.Add("ScenarioProperties file was not detected by the fast health check.");
        }
        else
        {
            passed.Add("Scenario metadata file is present.");
        }

        if (!hasScenarioData)
        {
            issues.Add("No XML/BIN scenario data files were detected.");
        }
        else
        {
            passed.Add("Scenario data files are present.");
        }

        if (structure.ConsistCount == 0)
        {
            warnings.Add("No consist signals were detected in readable scenario data.");
        }

        if (structure.ServiceCount == 0)
        {
            warnings.Add("No service signals were detected in readable scenario data.");
        }

        if (structure.PlayerTrainCount == 0)
        {
            warnings.Add("Player train signal was not detected with the fast analyzer.");
        }
        else
        {
            passed.Add("Player train signal was detected.");
        }

        if (largeFileCount > 0)
        {
            warnings.Add($"{largeFileCount:N0} large file(s) may slow deeper analysis.");
        }

        if (suspiciousFileCount > 0)
        {
            warnings.Add($"{suspiciousFileCount:N0} temporary or backup file(s) were found in the scenario folder.");
        }

        if (hasThumbnail)
        {
            passed.Add("Scenario preview image is available.");
        }

        var readinessScore = CalculateReadinessScore(hasProperties, hasScenarioData, structure, emptyFolder, largeFileCount, suspiciousFileCount);
        var severity = issues.Count > 0
            ? "Blocked"
            : warnings.Count >= 3
                ? "Review"
                : warnings.Count > 0
                    ? "Warning"
                    : "Healthy";

        var launchReadiness = readinessScore switch
        {
            >= 85 => "Ready for launch check",
            >= 65 => "Likely launchable",
            >= 40 => "Needs review",
            _ => "Not ready"
        };

        var summary = $"Scenario health check completed: {passed.Count:N0} passed, {warnings.Count:N0} warning(s), {issues.Count:N0} issue(s).";
        var recommendations = BuildRecommendations(severity, hasProperties, hasScenarioData, structure, largeFileCount, suspiciousFileCount).ToArray();

        return new ScenarioHealthSummary(
            true,
            severity,
            launchReadiness,
            readinessScore,
            issues.Count,
            warnings.Count,
            passed.Count,
            hasProperties,
            hasScenarioData,
            hasThumbnail,
            largeFileCount,
            suspiciousFileCount,
            summary,
            issues,
            warnings,
            passed,
            recommendations);
    }

    private static IEnumerable<string> SafeFiles(string path)
    {
        try { return FileSystemSafety.EnumerateFiles(path, limit: 5000); }
        catch { return Array.Empty<string>(); }
    }

    private static IEnumerable<string> SafeDirectories(string path)
    {
        try { return FileSystemSafety.EnumerateDirectories(path, limit: 1000); }
        catch { return Array.Empty<string>(); }
    }

    private static bool HasScenarioProperties(string scenarioPath)
    {
        var candidates = new[]
        {
            Path.Combine(scenarioPath, "ScenarioProperties.xml"),
            Path.Combine(scenarioPath, "ScenarioProperties.bin"),
            Path.Combine(scenarioPath, "Scenario.xml")
        };

        return candidates.Any(File.Exists);
    }

    private static bool IsScenarioDataFile(string file)
    {
        var name = Path.GetFileName(file) ?? string.Empty;
        return name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Scenario", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Consist", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Service", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsImageFile(string file)
    {
        return file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLargeFile(string file)
    {
        try { return new FileInfo(file).Length > 8 * 1024 * 1024; }
        catch { return false; }
    }

    private static bool IsSuspiciousFile(string file)
    {
        var name = Path.GetFileName(file) ?? string.Empty;
        return name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".old", StringComparison.OrdinalIgnoreCase)
            || name.Contains("backup", StringComparison.OrdinalIgnoreCase);
    }

    private static int CalculateReadinessScore(bool hasProperties, bool hasScenarioData, ScenarioStructureSummary structure, bool emptyFolder, int largeFileCount, int suspiciousFileCount)
    {
        var score = 0;
        if (!emptyFolder) score += 15;
        if (hasProperties) score += 20;
        if (hasScenarioData) score += 20;
        if (structure.ConsistCount > 0) score += 15;
        if (structure.ServiceCount > 0) score += 15;
        if (structure.DriverInstructionCount > 0) score += 5;
        if (structure.PlayerTrainCount > 0) score += 10;

        score -= Math.Min(10, largeFileCount * 2);
        score -= Math.Min(10, suspiciousFileCount * 3);
        return Math.Clamp(score, 0, 100);
    }

    private static IEnumerable<string> BuildRecommendations(string severity, bool hasProperties, bool hasScenarioData, ScenarioStructureSummary structure, int largeFileCount, int suspiciousFileCount)
    {
        if (!hasProperties)
        {
            yield return "Check whether scenario metadata exists or is packed in a non-readable format.";
        }

        if (!hasScenarioData)
        {
            yield return "Run a deeper scenario scan before making conclusions about this scenario.";
        }

        if (structure.PlayerTrainCount == 0)
        {
            yield return "Review player service detection during the next deep scenario analysis stage.";
        }

        if (largeFileCount > 0)
        {
            yield return "Use background analysis for this scenario to avoid blocking the UI.";
        }

        if (suspiciousFileCount > 0)
        {
            yield return "Review temporary/backup files before commercial release packaging.";
        }

        if (severity == "Healthy")
        {
            yield return "Scenario is ready for the next analysis stage.";
        }
    }
}

public sealed record ScenarioHealthSummary(
    bool IsValid,
    string Severity,
    string LaunchReadiness,
    int ReadinessScore,
    int IssueCount,
    int WarningCount,
    int PassedCount,
    bool HasProperties,
    bool HasScenarioData,
    bool HasThumbnail,
    int LargeFileCount,
    int SuspiciousFileCount,
    string Summary,
    IReadOnlyList<string> Issues,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> PassedChecks,
    IReadOnlyList<string> Recommendations)
{
    public static ScenarioHealthSummary Empty { get; } = new(
        false,
        "Waiting for scenario",
        "—",
        0,
        0,
        0,
        0,
        false,
        false,
        false,
        0,
        0,
        "Select a scenario to calculate its health summary.",
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>());
}
