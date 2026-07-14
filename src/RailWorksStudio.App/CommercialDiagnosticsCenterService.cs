using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace RailWorksStudio.App;

/// <summary>
/// RC33.4 - Commercial Diagnostics Center.
/// Provides a safe, read-only release-candidate diagnostics layer for runtime health,
/// workspace availability, logs, memory state and long-operation readiness.
/// The service is intentionally UI-independent so it can be called from any workspace
/// without creating new coupling or blocking the WPF shell.
/// </summary>
public sealed class CommercialDiagnosticsCenterService
{
    private const long WarningWorkingSetBytes = 900L * 1024L * 1024L;
    private const long BlockingWorkingSetBytes = 1400L * 1024L * 1024L;
    private const long WarningManagedMemoryBytes = 350L * 1024L * 1024L;
    private const int MinimumRequiredWorkspaces = 4;

    public CommercialDiagnosticsSnapshot Analyze(CommercialDiagnosticsContext context)
    {
        var process = Process.GetCurrentProcess();
        var checks = new List<CommercialDiagnosticsCheck>();

        checks.AddRange(AnalyzeRuntime(process));
        checks.AddRange(AnalyzeDiagnosticsLog(context));
        checks.AddRange(AnalyzeWorkspaces(context));
        checks.AddRange(AnalyzeWorkflowState(context));
        checks.AddRange(AnalyzeReleaseReadiness(context));

        var passed = checks.Count(x => x.Severity == CommercialDiagnosticsSeverity.Pass);
        var warnings = checks.Count(x => x.Severity == CommercialDiagnosticsSeverity.Warning);
        var blocking = checks.Count(x => x.Severity == CommercialDiagnosticsSeverity.Blocking);
        var score = Math.Clamp(100 - warnings * 5 - blocking * 30, 0, 100);

        var summary = blocking > 0
            ? $"RC33.4 Diagnostics Center: есть {blocking} блокирующих проблем, {warnings} предупреждений, readiness {score}%."
            : warnings > 0
                ? $"RC33.4 Diagnostics Center: критичных проблем нет, есть {warnings} предупреждений, readiness {score}%."
                : $"RC33.4 Diagnostics Center: приложение готово к финальному release-candidate freeze, readiness {score}%.";

        return new CommercialDiagnosticsSnapshot(
            DateTime.UtcNow,
            process.ProcessName,
            process.Id,
            process.WorkingSet64,
            GC.GetTotalMemory(forceFullCollection: false),
            context.AvailableWorkspaceCount,
            context.ActiveWorkspaceName,
            context.IsLongOperationRunning,
            context.LastOperationName,
            score,
            passed,
            warnings,
            blocking,
            summary,
            checks.ToArray());
    }

    public string ExportMarkdown(CommercialDiagnosticsSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "DiagnosticsCenter");

        Directory.CreateDirectory(folder);
        var filePath = Path.Combine(folder, "RC33_4_Commercial_Diagnostics_Center.md");

        var lines = new List<string>
        {
            "# RC33.4 - Commercial Diagnostics Center",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Process: {snapshot.ProcessName} ({snapshot.ProcessId})",
            $"Working set: {FormatBytes(snapshot.WorkingSetBytes)}",
            $"Managed memory: {FormatBytes(snapshot.ManagedMemoryBytes)}",
            $"Available workspaces: {snapshot.AvailableWorkspaceCount}",
            $"Active workspace: {snapshot.ActiveWorkspaceName}",
            $"Long operation running: {snapshot.IsLongOperationRunning}",
            $"Last operation: {snapshot.LastOperationName}",
            $"Diagnostics readiness score: {snapshot.DiagnosticsReadinessScore}%",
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

        File.WriteAllLines(filePath, lines, Encoding.UTF8);
        return filePath;
    }

    public CommercialDiagnosticsAdvice BuildAdvice(CommercialDiagnosticsSnapshot snapshot)
    {
        var actions = new List<string>();

        if (snapshot.BlockingChecks > 0)
        {
            actions.Add("Перед RC33.5 устранить блокирующие диагностические проблемы и повторить release-readiness проверку.");
        }

        if (snapshot.WorkingSetBytes >= WarningWorkingSetBytes)
        {
            actions.Add("Проверить сценарии долгого сканирования и очистку крупных коллекций после закрытия проекта.");
        }

        if (snapshot.IsLongOperationRunning)
        {
            actions.Add("Убедиться, что длительная операция показывает прогресс, поддерживает отмену и не блокирует навигацию.");
        }

        if (snapshot.WarningChecks > 0 && actions.Count == 0)
        {
            actions.Add("Проверить предупреждения Diagnostics Center перед финальной заморозкой RC33.5.");
        }

        if (actions.Count == 0)
        {
            actions.Add("Критичных действий не требуется: Diagnostics Center подтверждает готовность к Release Candidate Freeze.");
        }

        return new CommercialDiagnosticsAdvice(DateTime.UtcNow, snapshot.DiagnosticsReadinessScore, actions.ToArray());
    }

    public string BuildStatusLine(CommercialDiagnosticsSnapshot snapshot)
    {
        var state = snapshot.BlockingChecks > 0
            ? "BLOCKED"
            : snapshot.WarningChecks > 0
                ? "WARNINGS"
                : "READY";

        return $"Diagnostics Center: {state} • Score {snapshot.DiagnosticsReadinessScore}% • Warnings {snapshot.WarningChecks} • Blocking {snapshot.BlockingChecks}";
    }

    private static IEnumerable<CommercialDiagnosticsCheck> AnalyzeRuntime(Process process)
    {
        if (process.WorkingSet64 >= BlockingWorkingSetBytes)
        {
            yield return CommercialDiagnosticsCheck.Blocking("Runtime memory", $"Working set слишком высокий: {FormatBytes(process.WorkingSet64)}.");
        }
        else if (process.WorkingSet64 >= WarningWorkingSetBytes)
        {
            yield return CommercialDiagnosticsCheck.Warning("Runtime memory", $"Working set приближается к верхнему порогу: {FormatBytes(process.WorkingSet64)}.");
        }
        else
        {
            yield return CommercialDiagnosticsCheck.Pass("Runtime memory", $"Working set в рабочем диапазоне: {FormatBytes(process.WorkingSet64)}.");
        }

        var managedMemory = GC.GetTotalMemory(forceFullCollection: false);
        yield return managedMemory >= WarningManagedMemoryBytes
            ? CommercialDiagnosticsCheck.Warning("Managed memory", $"Managed memory повышена: {FormatBytes(managedMemory)}.")
            : CommercialDiagnosticsCheck.Pass("Managed memory", $"Managed memory в норме: {FormatBytes(managedMemory)}.");
    }

    private static IEnumerable<CommercialDiagnosticsCheck> AnalyzeDiagnosticsLog(CommercialDiagnosticsContext context)
    {
        if (!context.DiagnosticsLoggingEnabled)
        {
            yield return CommercialDiagnosticsCheck.Warning("Diagnostics log", "Журнал диагностики не подтвержден как активный.");
            yield break;
        }

        yield return string.IsNullOrWhiteSpace(context.DiagnosticsLogPath)
            ? CommercialDiagnosticsCheck.Warning("Diagnostics log", "Путь к журналу диагностики не задан.")
            : CommercialDiagnosticsCheck.Pass("Diagnostics log", $"Журнал диагностики доступен: {context.DiagnosticsLogPath}.");
    }

    private static IEnumerable<CommercialDiagnosticsCheck> AnalyzeWorkspaces(CommercialDiagnosticsContext context)
    {
        if (context.AvailableWorkspaceCount < MinimumRequiredWorkspaces)
        {
            yield return CommercialDiagnosticsCheck.Blocking("Workspace availability", $"Доступно только {context.AvailableWorkspaceCount} workspace. Минимум для коммерческого RC: {MinimumRequiredWorkspaces}.");
        }
        else
        {
            yield return CommercialDiagnosticsCheck.Pass("Workspace availability", $"Доступно workspace: {context.AvailableWorkspaceCount}.");
        }

        yield return string.IsNullOrWhiteSpace(context.ActiveWorkspaceName)
            ? CommercialDiagnosticsCheck.Warning("Active workspace", "Активный workspace не определен.")
            : CommercialDiagnosticsCheck.Pass("Active workspace", $"Активный workspace: {context.ActiveWorkspaceName}.");
    }

    private static IEnumerable<CommercialDiagnosticsCheck> AnalyzeWorkflowState(CommercialDiagnosticsContext context)
    {
        if (context.IsLongOperationRunning && !context.CancellationAvailable)
        {
            yield return CommercialDiagnosticsCheck.Warning("Long operation", "Долгая операция активна без подтвержденной отмены.");
        }
        else
        {
            yield return CommercialDiagnosticsCheck.Pass("Long operation", "Состояние долгих операций безопасно для коммерческого workflow.");
        }

        yield return context.LastOperationSucceeded
            ? CommercialDiagnosticsCheck.Pass("Last operation", $"Последняя операция завершена успешно: {SafeText(context.LastOperationName)}.")
            : CommercialDiagnosticsCheck.Warning("Last operation", $"Последняя операция требует внимания: {SafeText(context.LastOperationName)}.");
    }

    private static IEnumerable<CommercialDiagnosticsCheck> AnalyzeReleaseReadiness(CommercialDiagnosticsContext context)
    {
        yield return context.ReleaseReadinessAuditPassed
            ? CommercialDiagnosticsCheck.Pass("Release readiness", "Release-readiness audit подтвержден.")
            : CommercialDiagnosticsCheck.Warning("Release readiness", "Release-readiness audit не подтвержден в текущем контексте.");

        yield return context.PerformancePolishPassed
            ? CommercialDiagnosticsCheck.Pass("Performance polish", "Performance polish подтвержден.")
            : CommercialDiagnosticsCheck.Warning("Performance polish", "Performance polish не подтвержден в текущем контексте.");
    }

    private static string SafeText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? "не задано" : value.Trim();
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        var kb = bytes / 1024d;
        if (kb < 1024) return $"{kb:N1} KB";
        var mb = kb / 1024d;
        if (mb < 1024) return $"{mb:N1} MB";
        return $"{mb / 1024d:N2} GB";
    }
}

public sealed record CommercialDiagnosticsContext(
    int AvailableWorkspaceCount,
    string ActiveWorkspaceName,
    bool DiagnosticsLoggingEnabled,
    string DiagnosticsLogPath,
    bool IsLongOperationRunning,
    bool CancellationAvailable,
    string LastOperationName,
    bool LastOperationSucceeded,
    bool ReleaseReadinessAuditPassed,
    bool PerformancePolishPassed);

public sealed record CommercialDiagnosticsSnapshot(
    DateTime CheckedAtUtc,
    string ProcessName,
    int ProcessId,
    long WorkingSetBytes,
    long ManagedMemoryBytes,
    int AvailableWorkspaceCount,
    string ActiveWorkspaceName,
    bool IsLongOperationRunning,
    string LastOperationName,
    int DiagnosticsReadinessScore,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    IReadOnlyList<CommercialDiagnosticsCheck> Checks);

public sealed record CommercialDiagnosticsAdvice(
    DateTime CreatedAtUtc,
    int DiagnosticsReadinessScore,
    IReadOnlyList<string> RecommendedActions);

public sealed record CommercialDiagnosticsCheck(
    CommercialDiagnosticsSeverity Severity,
    string Area,
    string Message)
{
    public static CommercialDiagnosticsCheck Pass(string area, string message) => new(CommercialDiagnosticsSeverity.Pass, area, message);
    public static CommercialDiagnosticsCheck Warning(string area, string message) => new(CommercialDiagnosticsSeverity.Warning, area, message);
    public static CommercialDiagnosticsCheck Blocking(string area, string message) => new(CommercialDiagnosticsSeverity.Blocking, area, message);
}

public enum CommercialDiagnosticsSeverity
{
    Pass,
    Warning,
    Blocking
}
