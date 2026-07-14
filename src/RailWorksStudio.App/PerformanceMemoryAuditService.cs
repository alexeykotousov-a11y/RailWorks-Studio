using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC30.3 Release Readiness Audit - Performance & Memory Audit.
/// Builds a lightweight runtime snapshot of memory pressure, UI dataset size,
/// cache growth, background operation state and workspace lifecycle readiness.
/// The service is read-only: it does not force GC, does not change UI controls
/// and does not interrupt user operations.
/// </summary>
public sealed class PerformanceMemoryAuditService
{
    private const long WarningWorkingSetBytes = 900L * 1024L * 1024L;
    private const long BlockingWorkingSetBytes = 1400L * 1024L * 1024L;
    private const long WarningManagedMemoryBytes = 300L * 1024L * 1024L;
    private const int LargeUiDatasetThreshold = 750;
    private const int VeryLargeUiDatasetThreshold = 5000;

    public PerformanceMemoryAuditSnapshot BuildSnapshot(PerformanceMemoryAuditContext context)
    {
        var process = Process.GetCurrentProcess();
        var workingSetBytes = Math.Max(0L, process.WorkingSet64);
        var privateMemoryBytes = Math.Max(0L, process.PrivateMemorySize64);
        var managedMemoryBytes = Math.Max(0L, GC.GetTotalMemory(false));
        var totalUiItems = Math.Max(0, context.RouteCount) + Math.Max(0, context.ResultCount) + Math.Max(0, context.ScenarioCount);

        var checks = new List<PerformanceMemoryAuditCheck>();
        checks.AddRange(ValidateMemory(workingSetBytes, privateMemoryBytes, managedMemoryBytes));
        checks.AddRange(ValidateUiDataset(context, totalUiItems));
        checks.AddRange(ValidateCaches(context));
        checks.AddRange(ValidateBackgroundOperations(context));
        checks.AddRange(ValidateWorkspaceLifecycle(context));
        checks.AddRange(ValidateReleaseReadinessInputs(context));

        var passed = checks.Count(x => x.Severity == PerformanceMemoryAuditSeverity.Pass);
        var warnings = checks.Count(x => x.Severity == PerformanceMemoryAuditSeverity.Warning);
        var blocking = checks.Count(x => x.Severity == PerformanceMemoryAuditSeverity.Blocking);
        var score = CalculateScore(passed, warnings, blocking);

        var summary = blocking > 0
            ? $"RC30.3 Performance & Memory Audit: {blocking} блокирующих проблем, {warnings} предупреждений, готовность {score}%."
            : warnings > 0
                ? $"RC30.3 Performance & Memory Audit: производительность стабильна, есть {warnings} предупреждений, готовность {score}%."
                : $"RC30.3 Performance & Memory Audit: память, фоновые задачи и workspace lifecycle прошли проверку, готовность {score}%.";

        return new PerformanceMemoryAuditSnapshot(
            DateTime.UtcNow,
            workingSetBytes,
            privateMemoryBytes,
            managedMemoryBytes,
            totalUiItems,
            Math.Max(0, context.RouteAnalysisCacheCount) + Math.Max(0, context.ScenarioAnalysisCacheCount),
            context.IsBusy,
            context.HasActiveScanCancellation,
            context.HasStartupWarmupCancellation,
            score,
            passed,
            warnings,
            blocking,
            summary,
            checks.ToArray());
    }

    public string ExportMarkdown(PerformanceMemoryAuditSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);

        var filePath = Path.Combine(folder, "RC30_3_Performance_Memory_Audit.md");
        var lines = new List<string>
        {
            "# RC30.3 - Performance & Memory Audit",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Working set: {FormatBytes(snapshot.WorkingSetBytes)}",
            $"Private memory: {FormatBytes(snapshot.PrivateMemoryBytes)}",
            $"Managed memory: {FormatBytes(snapshot.ManagedMemoryBytes)}",
            $"Visible UI items: {snapshot.TotalUiItems:N0}",
            $"Workspace cache entries: {snapshot.WorkspaceCacheEntries:N0}",
            $"Busy: {snapshot.IsBusy}",
            $"Active scan cancellation source: {snapshot.HasActiveScanCancellation}",
            $"Startup warmup cancellation source: {snapshot.HasStartupWarmupCancellation}",
            $"Readiness score: {snapshot.ReadinessScore}%",
            $"Passed: {snapshot.PassedChecks}",
            $"Warnings: {snapshot.WarningChecks}",
            $"Blocking: {snapshot.BlockingChecks}",
            string.Empty,
            "## Summary",
            snapshot.Summary,
            string.Empty,
            "## Checks"
        };

        foreach (var check in snapshot.Checks)
        {
            lines.Add($"- [{check.Severity}] {check.Area}: {check.Message}");
        }

        File.WriteAllLines(filePath, lines);
        return filePath;
    }

    private static IEnumerable<PerformanceMemoryAuditCheck> ValidateMemory(long workingSetBytes, long privateMemoryBytes, long managedMemoryBytes)
    {
        if (workingSetBytes >= BlockingWorkingSetBytes)
        {
            yield return PerformanceMemoryAuditCheck.Blocking("Memory", $"Working set is high: {FormatBytes(workingSetBytes)}. Review large collections, image caches and long-lived workspace references.");
        }
        else if (workingSetBytes >= WarningWorkingSetBytes)
        {
            yield return PerformanceMemoryAuditCheck.Warning("Memory", $"Working set is elevated: {FormatBytes(workingSetBytes)}. Monitor route/scenario loading on large installations.");
        }
        else
        {
            yield return PerformanceMemoryAuditCheck.Pass("Memory", $"Working set is within release-readiness range: {FormatBytes(workingSetBytes)}.");
        }

        yield return privateMemoryBytes > 0
            ? PerformanceMemoryAuditCheck.Pass("Memory", $"Private memory is readable: {FormatBytes(privateMemoryBytes)}.")
            : PerformanceMemoryAuditCheck.Warning("Memory", "Private memory counter returned zero; runtime process metrics may be unavailable.");

        yield return managedMemoryBytes < WarningManagedMemoryBytes
            ? PerformanceMemoryAuditCheck.Pass("Managed heap", $"Managed heap is within normal range: {FormatBytes(managedMemoryBytes)}.")
            : PerformanceMemoryAuditCheck.Warning("Managed heap", $"Managed heap is elevated: {FormatBytes(managedMemoryBytes)}. Check retained view models and report data collections.");
    }

    private static IEnumerable<PerformanceMemoryAuditCheck> ValidateUiDataset(PerformanceMemoryAuditContext context, int totalUiItems)
    {
        yield return context.PerformanceOptimizedAreaCount >= 3
            ? PerformanceMemoryAuditCheck.Pass("UI virtualization", $"Optimized UI areas: {context.PerformanceOptimizedAreaCount}/3.")
            : PerformanceMemoryAuditCheck.Warning("UI virtualization", $"Only {context.PerformanceOptimizedAreaCount}/3 primary UI areas report virtualization/recycling optimization.");

        if (totalUiItems >= VeryLargeUiDatasetThreshold && !context.LargeDatasetMode)
        {
            yield return PerformanceMemoryAuditCheck.Warning("Dataset size", $"Very large dataset detected ({totalUiItems:N0} UI items), but large dataset mode is not active.");
        }
        else if (totalUiItems >= LargeUiDatasetThreshold)
        {
            yield return PerformanceMemoryAuditCheck.Pass("Dataset size", $"Large dataset handling is active for {totalUiItems:N0} UI items.");
        }
        else
        {
            yield return PerformanceMemoryAuditCheck.Pass("Dataset size", $"Dataset size is normal: {totalUiItems:N0} UI items.");
        }

        yield return context.RouteCount >= 0 && context.ResultCount >= 0 && context.ScenarioCount >= 0
            ? PerformanceMemoryAuditCheck.Pass("Dataset counters", $"Counters are valid: routes={context.RouteCount:N0}, results={context.ResultCount:N0}, scenarios={context.ScenarioCount:N0}.")
            : PerformanceMemoryAuditCheck.Blocking("Dataset counters", "One or more dataset counters are negative.");
    }

    private static IEnumerable<PerformanceMemoryAuditCheck> ValidateCaches(PerformanceMemoryAuditContext context)
    {
        var routeCacheCount = Math.Max(0, context.RouteAnalysisCacheCount);
        var scenarioCacheCount = Math.Max(0, context.ScenarioAnalysisCacheCount);
        var total = routeCacheCount + scenarioCacheCount;

        yield return total <= 20
            ? PerformanceMemoryAuditCheck.Pass("Workspace cache", $"Workspace cache size is bounded: {total} entries.")
            : PerformanceMemoryAuditCheck.Warning("Workspace cache", $"Workspace cache contains {total} entries. Consider eviction if route switching becomes memory-heavy.");

        yield return routeCacheCount <= 10
            ? PerformanceMemoryAuditCheck.Pass("Route analysis cache", $"Route analysis cache entries: {routeCacheCount}.")
            : PerformanceMemoryAuditCheck.Warning("Route analysis cache", $"Route analysis cache has {routeCacheCount} entries; verify it does not retain stale route data.");

        yield return scenarioCacheCount <= 10
            ? PerformanceMemoryAuditCheck.Pass("Scenario analysis cache", $"Scenario analysis cache entries: {scenarioCacheCount}.")
            : PerformanceMemoryAuditCheck.Warning("Scenario analysis cache", $"Scenario analysis cache has {scenarioCacheCount} entries; verify it does not retain stale scenario data.");
    }

    private static IEnumerable<PerformanceMemoryAuditCheck> ValidateBackgroundOperations(PerformanceMemoryAuditContext context)
    {
        if (context.IsBusy && !context.HasActiveScanCancellation)
        {
            yield return PerformanceMemoryAuditCheck.Warning("Background operations", "Application is busy but active scan cancellation source is not available.");
        }
        else if (context.IsBusy)
        {
            yield return PerformanceMemoryAuditCheck.Pass("Background operations", "Busy operation has a cancellation source.");
        }
        else
        {
            yield return PerformanceMemoryAuditCheck.Pass("Background operations", "No blocking operation is active.");
        }

        yield return context.HasStartupWarmupCancellation
            ? PerformanceMemoryAuditCheck.Pass("Startup warmup", "Startup warmup cancellation source is tracked.")
            : PerformanceMemoryAuditCheck.Pass("Startup warmup", "No startup warmup cancellation source is currently active.");
    }

    private static IEnumerable<PerformanceMemoryAuditCheck> ValidateWorkspaceLifecycle(PerformanceMemoryAuditContext context)
    {
        yield return context.WorkspaceCount >= 7
            ? PerformanceMemoryAuditCheck.Pass("Workspace lifecycle", $"Commercial workspace registry contains {context.WorkspaceCount} workspaces.")
            : PerformanceMemoryAuditCheck.Warning("Workspace lifecycle", $"Commercial workspace registry contains only {context.WorkspaceCount} workspaces.");

        yield return context.NavigationHistoryCount <= 50
            ? PerformanceMemoryAuditCheck.Pass("Navigation history", $"Navigation history is bounded: {context.NavigationHistoryCount} entries.")
            : PerformanceMemoryAuditCheck.Warning("Navigation history", $"Navigation history has {context.NavigationHistoryCount} entries. Consider trimming long sessions.");

        yield return !string.IsNullOrWhiteSpace(context.ActiveWorkspaceId)
            ? PerformanceMemoryAuditCheck.Pass("Active workspace", $"Active workspace id: {context.ActiveWorkspaceId}.")
            : PerformanceMemoryAuditCheck.Warning("Active workspace", "Active workspace id is empty during audit.");
    }

    private static IEnumerable<PerformanceMemoryAuditCheck> ValidateReleaseReadinessInputs(PerformanceMemoryAuditContext context)
    {
        yield return context.ReleaseReadinessScore >= 0 && context.ReleaseReadinessScore <= 100
            ? PerformanceMemoryAuditCheck.Pass("Release readiness", $"Release readiness score is within range: {context.ReleaseReadinessScore}%.")
            : PerformanceMemoryAuditCheck.Blocking("Release readiness", $"Release readiness score is outside 0-100: {context.ReleaseReadinessScore}%.");

        yield return context.NavigationReadinessScore >= 0 && context.NavigationReadinessScore <= 100
            ? PerformanceMemoryAuditCheck.Pass("Navigation readiness", $"Navigation readiness score is within range: {context.NavigationReadinessScore}%.")
            : PerformanceMemoryAuditCheck.Blocking("Navigation readiness", $"Navigation readiness score is outside 0-100: {context.NavigationReadinessScore}%.");
    }

    private static int CalculateScore(int passed, int warnings, int blocking)
    {
        var total = passed + warnings + blocking;
        if (total == 0)
        {
            return 0;
        }

        var penalty = warnings * 6 + blocking * 22;
        return Math.Clamp(100 - penalty, 0, 100);
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024L)
        {
            return bytes + " B";
        }

        var kb = bytes / 1024d;
        if (kb < 1024d)
        {
            return kb.ToString("N1") + " KB";
        }

        var mb = kb / 1024d;
        if (mb < 1024d)
        {
            return mb.ToString("N1") + " MB";
        }

        var gb = mb / 1024d;
        return gb.ToString("N2") + " GB";
    }
}

public sealed record PerformanceMemoryAuditContext(
    bool IsBusy,
    bool HasActiveScanCancellation,
    bool HasStartupWarmupCancellation,
    int RouteCount,
    int ResultCount,
    int ScenarioCount,
    int RouteAnalysisCacheCount,
    int ScenarioAnalysisCacheCount,
    int PerformanceOptimizedAreaCount,
    bool LargeDatasetMode,
    int WorkspaceCount,
    int NavigationHistoryCount,
    string ActiveWorkspaceId,
    int ReleaseReadinessScore,
    int NavigationReadinessScore);

public sealed record PerformanceMemoryAuditSnapshot(
    DateTime CheckedAtUtc,
    long WorkingSetBytes,
    long PrivateMemoryBytes,
    long ManagedMemoryBytes,
    int TotalUiItems,
    int WorkspaceCacheEntries,
    bool IsBusy,
    bool HasActiveScanCancellation,
    bool HasStartupWarmupCancellation,
    int ReadinessScore,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    IReadOnlyList<PerformanceMemoryAuditCheck> Checks)
{
    public static PerformanceMemoryAuditSnapshot Empty { get; } = new(
        DateTime.MinValue,
        0,
        0,
        0,
        0,
        0,
        false,
        false,
        false,
        0,
        0,
        0,
        0,
        "RC30.3 Performance & Memory Audit еще не выполнен.",
        Array.Empty<PerformanceMemoryAuditCheck>());
}

public sealed record PerformanceMemoryAuditCheck(
    PerformanceMemoryAuditSeverity Severity,
    string Area,
    string Message)
{
    public static PerformanceMemoryAuditCheck Pass(string area, string message) => new(PerformanceMemoryAuditSeverity.Pass, area, message);
    public static PerformanceMemoryAuditCheck Warning(string area, string message) => new(PerformanceMemoryAuditSeverity.Warning, area, message);
    public static PerformanceMemoryAuditCheck Blocking(string area, string message) => new(PerformanceMemoryAuditSeverity.Blocking, area, message);
}

public enum PerformanceMemoryAuditSeverity
{
    Pass,
    Warning,
    Blocking
}
