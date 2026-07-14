using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC30.4 Release Readiness Dashboard.
/// Aggregates all RC30 audit passes into one commercial readiness snapshot.
/// The service is intentionally read-only: it does not mutate UI state, command state,
/// workspace state, scan state or cached analysis data.
/// </summary>
public sealed class ReleaseReadinessDashboardService
{
    public ReleaseReadinessDashboardSnapshot BuildSnapshot(
        CommercialReleaseReadinessSnapshot releaseReadiness,
        ArchitectureCodeAuditSnapshot architecture,
        RibbonUiAuditSnapshot ribbon,
        NavigationWorkspaceAuditSnapshot navigation,
        PerformanceMemoryAuditSnapshot performance,
        ReleaseReadinessDashboardContext context)
    {
        var modules = new List<ReleaseReadinessDashboardModule>
        {
            BuildModule("Build Health", "Runtime shell", CalculateReleaseScore(releaseReadiness), releaseReadiness.WarningChecks, releaseReadiness.BlockingChecks, releaseReadiness.Summary),
            BuildModule("Architecture", "RC30.0", architecture.ReadinessScore, architecture.WarningChecks, architecture.BlockingChecks, architecture.Summary),
            BuildModule("UI / Ribbon", "RC30.1", ribbon.ReadinessScore, ribbon.WarningChecks, ribbon.BlockingChecks, ribbon.Summary),
            BuildModule("Navigation", "RC30.2", navigation.ReadinessScore, navigation.WarningChecks, navigation.BlockingChecks, navigation.Summary),
            BuildModule("Performance", "RC30.3", performance.ReadinessScore, performance.WarningChecks, performance.BlockingChecks, performance.Summary),
            BuildModule("Memory", "RC30.3", CalculateMemoryScore(performance), CalculateMemoryWarnings(performance), performance.BlockingChecks, BuildMemorySummary(performance)),
            BuildModule("Localization", "RC27.x", context.LocalizationScore, context.LocalizationWarnings, 0, context.LocalizationSummary),
            BuildModule("AI Center", "RC29.x", context.AiCenterScore, context.AiCenterWarnings, 0, context.AiCenterSummary),
            BuildModule("Database", "RC29.x", context.DatabaseScore, context.DatabaseWarnings, 0, context.DatabaseSummary)
        };

        var blocking = modules.Sum(x => x.BlockingChecks);
        var warnings = modules.Sum(x => x.WarningChecks);
        var ready = modules.Count(x => x.Status == ReleaseReadinessDashboardStatus.Ready);
        var review = modules.Count(x => x.Status == ReleaseReadinessDashboardStatus.Review);
        var blocked = modules.Count(x => x.Status == ReleaseReadinessDashboardStatus.Blocked);
        var score = CalculateOverallScore(modules);

        var summary = blocked > 0
            ? $"RC30.4 Release Readiness Dashboard: {blocked} подсистем требуют исправления, общий индекс {score}%."
            : review > 0
                ? $"RC30.4 Release Readiness Dashboard: релизный контур собран, {review} подсистем требуют проверки, общий индекс {score}%."
                : $"RC30.4 Release Readiness Dashboard: все ключевые подсистемы готовы, общий индекс {score}%.";

        var primaryAction = blocked > 0
            ? "Сначала устранить блокирующие проблемы в подсистемах со статусом Blocked."
            : review > 0
                ? "Проверить предупреждения перед финальной интеграцией RC30.5."
                : "Можно переходить к RC30.5 — Final Release Readiness Integration.";

        return new ReleaseReadinessDashboardSnapshot(
            DateTime.UtcNow,
            score,
            ready,
            review,
            blocked,
            warnings,
            blocking,
            summary,
            primaryAction,
            modules.ToArray());
    }

    public string ExportMarkdown(ReleaseReadinessDashboardSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);

        var filePath = Path.Combine(folder, "RC30_4_Release_Readiness_Dashboard.md");
        var lines = new List<string>
        {
            "# RC30.4 - Release Readiness Dashboard",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Overall release readiness: {snapshot.OverallScore}%",
            $"Ready modules: {snapshot.ReadyModules}",
            $"Review modules: {snapshot.ReviewModules}",
            $"Blocked modules: {snapshot.BlockedModules}",
            $"Warnings: {snapshot.WarningChecks}",
            $"Blocking: {snapshot.BlockingChecks}",
            string.Empty,
            "## Summary",
            snapshot.Summary,
            string.Empty,
            "## Primary action",
            snapshot.PrimaryAction,
            string.Empty,
            "## Modules"
        };

        foreach (var module in snapshot.Modules)
        {
            lines.Add($"- [{module.Status}] {module.Name} ({module.Source}) — {module.Score}%: {module.Summary}");
        }

        File.WriteAllLines(filePath, lines);
        return filePath;
    }

    private static ReleaseReadinessDashboardModule BuildModule(
        string name,
        string source,
        int score,
        int warnings,
        int blocking,
        string summary)
    {
        var safeScore = Math.Clamp(score, 0, 100);
        var status = blocking > 0
            ? ReleaseReadinessDashboardStatus.Blocked
            : warnings > 0 || safeScore < 85
                ? ReleaseReadinessDashboardStatus.Review
                : ReleaseReadinessDashboardStatus.Ready;

        return new ReleaseReadinessDashboardModule(
            name,
            source,
            safeScore,
            status,
            Math.Max(0, warnings),
            Math.Max(0, blocking),
            string.IsNullOrWhiteSpace(summary) ? "No summary available." : summary);
    }

    private static int CalculateReleaseScore(CommercialReleaseReadinessSnapshot releaseReadiness)
    {
        var penalty = releaseReadiness.WarningChecks * 8 + releaseReadiness.BlockingChecks * 25;
        return Math.Clamp(100 - penalty, 0, 100);
    }

    private static int CalculateMemoryScore(PerformanceMemoryAuditSnapshot performance)
    {
        if (performance.CheckedAtUtc == DateTime.MinValue)
        {
            return 0;
        }

        var memoryPenalty = performance.WorkingSetBytes > 900L * 1024L * 1024L ? 12 : 0;
        var blockingPenalty = performance.BlockingChecks * 20;
        return Math.Clamp(performance.ReadinessScore - memoryPenalty - blockingPenalty, 0, 100);
    }

    private static int CalculateMemoryWarnings(PerformanceMemoryAuditSnapshot performance)
    {
        var warning = performance.WorkingSetBytes > 900L * 1024L * 1024L ? 1 : 0;
        return Math.Max(0, performance.WarningChecks + warning);
    }

    private static string BuildMemorySummary(PerformanceMemoryAuditSnapshot performance)
    {
        if (performance.CheckedAtUtc == DateTime.MinValue)
        {
            return "Memory audit has not run yet.";
        }

        return $"Working set: {PerformanceMemoryAuditService.FormatBytes(performance.WorkingSetBytes)}, managed heap: {PerformanceMemoryAuditService.FormatBytes(performance.ManagedMemoryBytes)}.";
    }

    private static int CalculateOverallScore(IReadOnlyList<ReleaseReadinessDashboardModule> modules)
    {
        if (modules.Count == 0)
        {
            return 0;
        }

        var average = modules.Average(x => x.Score);
        var warningPenalty = modules.Sum(x => x.WarningChecks) * 1.5d;
        var blockingPenalty = modules.Sum(x => x.BlockingChecks) * 12d;
        return Math.Clamp((int)Math.Round(average - warningPenalty - blockingPenalty, MidpointRounding.AwayFromZero), 0, 100);
    }
}

public sealed record ReleaseReadinessDashboardContext(
    int LocalizationScore,
    int LocalizationWarnings,
    string LocalizationSummary,
    int AiCenterScore,
    int AiCenterWarnings,
    string AiCenterSummary,
    int DatabaseScore,
    int DatabaseWarnings,
    string DatabaseSummary);

public sealed record ReleaseReadinessDashboardSnapshot(
    DateTime CheckedAtUtc,
    int OverallScore,
    int ReadyModules,
    int ReviewModules,
    int BlockedModules,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    string PrimaryAction,
    IReadOnlyList<ReleaseReadinessDashboardModule> Modules)
{
    public static ReleaseReadinessDashboardSnapshot Empty { get; } = new(
        DateTime.MinValue,
        0,
        0,
        0,
        0,
        0,
        0,
        "RC30.4 Release Readiness Dashboard еще не построен.",
        "Постройте аудит готовности релиза.",
        Array.Empty<ReleaseReadinessDashboardModule>());
}

public sealed record ReleaseReadinessDashboardModule(
    string Name,
    string Source,
    int Score,
    ReleaseReadinessDashboardStatus Status,
    int WarningChecks,
    int BlockingChecks,
    string Summary);

public enum ReleaseReadinessDashboardStatus
{
    Ready,
    Review,
    Blocked
}
