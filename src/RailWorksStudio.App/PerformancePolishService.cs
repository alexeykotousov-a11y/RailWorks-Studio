using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC33.3 - Performance Polish.
/// Lightweight, read-only performance readiness service for the final release-candidate cycle.
/// It focuses on UI responsiveness, workspace switch cost, large-grid readiness and safe long-operation behavior.
/// </summary>
public sealed class PerformancePolishService
{
    private const int TargetWorkspaceSwitchMs = 250;
    private const int WarningWorkspaceSwitchMs = 600;
    private const int TargetUiRefreshMs = 120;
    private const int WarningUiRefreshMs = 350;
    private const int LargeDatasetThreshold = 1500;
    private const int VeryLargeDatasetThreshold = 6000;

    public PerformancePolishSnapshot Analyze(PerformancePolishContext context)
    {
        var process = Process.GetCurrentProcess();
        var totalVisibleItems = Math.Max(0, context.VisibleRouteCount)
            + Math.Max(0, context.VisibleResultCount)
            + Math.Max(0, context.VisibleScenarioCount)
            + Math.Max(0, context.VisibleDiagnosticCount);

        var checks = new List<PerformancePolishCheck>();
        checks.AddRange(AnalyzeUiResponsiveness(context));
        checks.AddRange(AnalyzeDatasets(context, totalVisibleItems));
        checks.AddRange(AnalyzeWorkspaceNavigation(context));
        checks.AddRange(AnalyzeLongOperations(context));
        checks.AddRange(AnalyzeRuntime(process));

        var passed = checks.Count(x => x.Severity == PerformancePolishSeverity.Pass);
        var warnings = checks.Count(x => x.Severity == PerformancePolishSeverity.Warning);
        var blocking = checks.Count(x => x.Severity == PerformancePolishSeverity.Blocking);
        var score = Math.Clamp(100 - warnings * 6 - blocking * 25, 0, 100);

        var summary = blocking > 0
            ? $"RC33.3 Performance Polish: обнаружено {blocking} блокирующих проблем, {warnings} предупреждений, производительность {score}%."
            : warnings > 0
                ? $"RC33.3 Performance Polish: производительность рабочая, есть {warnings} предупреждений, оценка {score}%."
                : $"RC33.3 Performance Polish: UI, workspace-навигация и долгие операции готовы к release-candidate циклу, оценка {score}%.";

        return new PerformancePolishSnapshot(
            DateTime.UtcNow,
            process.WorkingSet64,
            GC.GetTotalMemory(forceFullCollection: false),
            totalVisibleItems,
            Math.Max(0, context.LastWorkspaceSwitchMs),
            Math.Max(0, context.LastUiRefreshMs),
            context.IsBusy,
            score,
            passed,
            warnings,
            blocking,
            summary,
            checks.ToArray());
    }

    public string ExportMarkdown(PerformancePolishSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);
        var filePath = Path.Combine(folder, "RC33_3_Performance_Polish.md");

        var lines = new List<string>
        {
            "# RC33.3 - Performance Polish",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Working set: {FormatBytes(snapshot.WorkingSetBytes)}",
            $"Managed memory: {FormatBytes(snapshot.ManagedMemoryBytes)}",
            $"Visible UI items: {snapshot.TotalVisibleItems:N0}",
            $"Last workspace switch: {snapshot.LastWorkspaceSwitchMs:N0} ms",
            $"Last UI refresh: {snapshot.LastUiRefreshMs:N0} ms",
            $"Busy: {snapshot.IsBusy}",
            $"Performance score: {snapshot.PerformanceScore}%",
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

    public PerformancePolishAdvice BuildAdvice(PerformancePolishSnapshot snapshot)
    {
        var actions = new List<string>();

        if (snapshot.TotalVisibleItems >= LargeDatasetThreshold)
        {
            actions.Add("Использовать фильтры, виртуализацию и постраничную выдачу для крупных таблиц результатов.");
        }

        if (snapshot.LastWorkspaceSwitchMs >= TargetWorkspaceSwitchMs)
        {
            actions.Add("Проверить, не выполняются ли тяжелые пересчеты при переключении workspace; переносить их в фоновые операции.");
        }

        if (snapshot.LastUiRefreshMs >= TargetUiRefreshMs)
        {
            actions.Add("Сгруппировать обновления UI и избегать частых одиночных Dispatcher-вызовов.");
        }

        if (snapshot.IsBusy)
        {
            actions.Add("Во время долгой операции блокировать запуск второй тяжелой операции и показывать понятный статус пользователю.");
        }

        if (actions.Count == 0)
        {
            actions.Add("Критичных действий не требуется: производительность находится в целевом диапазоне RC33.3.");
        }

        return new PerformancePolishAdvice(DateTime.UtcNow, snapshot.PerformanceScore, actions.ToArray());
    }

    private static IEnumerable<PerformancePolishCheck> AnalyzeUiResponsiveness(PerformancePolishContext context)
    {
        if (context.LastUiRefreshMs >= WarningUiRefreshMs)
        {
            yield return PerformancePolishCheck.Warning("UI refresh", $"Последнее обновление UI заняло {context.LastUiRefreshMs:N0} ms. Желательно сократить число синхронных обновлений.");
        }
        else if (context.LastUiRefreshMs >= TargetUiRefreshMs)
        {
            yield return PerformancePolishCheck.Warning("UI refresh", $"Последнее обновление UI выше целевого значения: {context.LastUiRefreshMs:N0} ms.");
        }
        else
        {
            yield return PerformancePolishCheck.Pass("UI refresh", $"Последнее обновление UI в целевом диапазоне: {Math.Max(0, context.LastUiRefreshMs):N0} ms.");
        }

        yield return context.UsesDeferredGridScrolling
            ? PerformancePolishCheck.Pass("Grid scrolling", "Для крупных таблиц включена отложенная прокрутка/виртуализация.")
            : PerformancePolishCheck.Warning("Grid scrolling", "Для крупных таблиц не подтверждена отложенная прокрутка. Возможны микролаги на больших списках.");
    }

    private static IEnumerable<PerformancePolishCheck> AnalyzeDatasets(PerformancePolishContext context, int totalVisibleItems)
    {
        if (totalVisibleItems >= VeryLargeDatasetThreshold && !context.LargeDatasetMode)
        {
            yield return PerformancePolishCheck.Blocking("Large dataset", $"Очень большой набор данных ({totalVisibleItems:N0}), но LargeDatasetMode не активен.");
        }
        else if (totalVisibleItems >= LargeDatasetThreshold)
        {
            yield return PerformancePolishCheck.Warning("Large dataset", $"Крупный набор данных: {totalVisibleItems:N0}. Нужны фильтры и виртуализация.");
        }
        else
        {
            yield return PerformancePolishCheck.Pass("Large dataset", $"Размер видимых коллекций нормальный: {totalVisibleItems:N0}.");
        }

        yield return context.VisibleRouteCount >= 0 && context.VisibleResultCount >= 0 && context.VisibleScenarioCount >= 0
            ? PerformancePolishCheck.Pass("Dataset counters", "Счетчики видимых коллекций корректны.")
            : PerformancePolishCheck.Blocking("Dataset counters", "Один или несколько счетчиков видимых коллекций отрицательные.");
    }

    private static IEnumerable<PerformancePolishCheck> AnalyzeWorkspaceNavigation(PerformancePolishContext context)
    {
        if (context.LastWorkspaceSwitchMs >= WarningWorkspaceSwitchMs)
        {
            yield return PerformancePolishCheck.Warning("Workspace navigation", $"Переключение workspace заняло {context.LastWorkspaceSwitchMs:N0} ms. Проверьте синхронные пересчеты при активации.");
        }
        else if (context.LastWorkspaceSwitchMs >= TargetWorkspaceSwitchMs)
        {
            yield return PerformancePolishCheck.Warning("Workspace navigation", $"Переключение workspace выше целевого значения: {context.LastWorkspaceSwitchMs:N0} ms.");
        }
        else
        {
            yield return PerformancePolishCheck.Pass("Workspace navigation", $"Переключение workspace в целевом диапазоне: {Math.Max(0, context.LastWorkspaceSwitchMs):N0} ms.");
        }

        yield return context.WorkspaceStatePersistenceEnabled
            ? PerformancePolishCheck.Pass("Workspace state", "Сохранение состояния workspace включено.")
            : PerformancePolishCheck.Warning("Workspace state", "Сохранение состояния workspace не подтверждено.");
    }

    private static IEnumerable<PerformancePolishCheck> AnalyzeLongOperations(PerformancePolishContext context)
    {
        yield return context.IsBusy && !context.HasCancellationSupport
            ? PerformancePolishCheck.Warning("Long operations", "Активна долгая операция без подтвержденной поддержки отмены.")
            : PerformancePolishCheck.Pass("Long operations", "Долгие операции не блокируют release-candidate readiness.");

        yield return context.BackgroundExecutionEnabled
            ? PerformancePolishCheck.Pass("Background execution", "Фоновые операции включены для тяжелых workflow.")
            : PerformancePolishCheck.Warning("Background execution", "Фоновое выполнение тяжелых workflow не подтверждено.");
    }

    private static IEnumerable<PerformancePolishCheck> AnalyzeRuntime(Process process)
    {
        yield return process.WorkingSet64 > 0
            ? PerformancePolishCheck.Pass("Runtime metrics", $"Метрики процесса доступны: {FormatBytes(process.WorkingSet64)} working set.")
            : PerformancePolishCheck.Warning("Runtime metrics", "Working set процесса не удалось прочитать.");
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

public sealed record PerformancePolishContext(
    int VisibleRouteCount,
    int VisibleResultCount,
    int VisibleScenarioCount,
    int VisibleDiagnosticCount,
    int LastWorkspaceSwitchMs,
    int LastUiRefreshMs,
    bool LargeDatasetMode,
    bool UsesDeferredGridScrolling,
    bool WorkspaceStatePersistenceEnabled,
    bool BackgroundExecutionEnabled,
    bool HasCancellationSupport,
    bool IsBusy);

public sealed record PerformancePolishSnapshot(
    DateTime CheckedAtUtc,
    long WorkingSetBytes,
    long ManagedMemoryBytes,
    int TotalVisibleItems,
    int LastWorkspaceSwitchMs,
    int LastUiRefreshMs,
    bool IsBusy,
    int PerformanceScore,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    IReadOnlyList<PerformancePolishCheck> Checks);

public sealed record PerformancePolishAdvice(
    DateTime CreatedAtUtc,
    int PerformanceScore,
    IReadOnlyList<string> RecommendedActions);

public sealed record PerformancePolishCheck(
    PerformancePolishSeverity Severity,
    string Area,
    string Message)
{
    public static PerformancePolishCheck Pass(string area, string message) => new(PerformancePolishSeverity.Pass, area, message);
    public static PerformancePolishCheck Warning(string area, string message) => new(PerformancePolishSeverity.Warning, area, message);
    public static PerformancePolishCheck Blocking(string area, string message) => new(PerformancePolishSeverity.Blocking, area, message);
}

public enum PerformancePolishSeverity
{
    Pass,
    Warning,
    Blocking
}
