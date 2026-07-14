using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC33.2 - Stability & Memory Optimization.
/// Provides a safe, read-only stability pass that can be used before and after
/// large route/scenario scans. The service avoids forced collection by default
/// and focuses on actionable diagnostics: memory pressure, long-running state,
/// visible dataset size, cache pressure and safe cleanup recommendations.
/// </summary>
public sealed class StabilityMemoryOptimizationService
{
    private const long ElevatedWorkingSetBytes = 850L * 1024L * 1024L;
    private const long HighWorkingSetBytes = 1300L * 1024L * 1024L;
    private const long ElevatedManagedBytes = 260L * 1024L * 1024L;
    private const int ElevatedVisibleItems = 1500;
    private const int HighVisibleItems = 6000;
    private const int ElevatedCacheEntries = 500;
    private const int HighCacheEntries = 2000;

    public StabilityMemoryOptimizationSnapshot Analyze(StabilityMemoryOptimizationContext context)
    {
        var process = Process.GetCurrentProcess();
        var workingSetBytes = Math.Max(0L, process.WorkingSet64);
        var privateMemoryBytes = Math.Max(0L, process.PrivateMemorySize64);
        var managedMemoryBytes = Math.Max(0L, GC.GetTotalMemory(forceFullCollection: false));
        var visibleItems = Math.Max(0, context.RouteCount)
            + Math.Max(0, context.ResultCount)
            + Math.Max(0, context.ScenarioCount)
            + Math.Max(0, context.DiagnosticEntryCount);
        var cacheEntries = Math.Max(0, context.RouteAnalysisCacheCount)
            + Math.Max(0, context.ScenarioAnalysisCacheCount)
            + Math.Max(0, context.NavigationHistoryCount)
            + Math.Max(0, context.TransientWorkspaceCacheCount);

        var checks = new List<StabilityMemoryOptimizationCheck>();
        checks.AddRange(AnalyzeMemory(workingSetBytes, privateMemoryBytes, managedMemoryBytes));
        checks.AddRange(AnalyzeCollections(visibleItems, cacheEntries, context));
        checks.AddRange(AnalyzeOperations(context));
        checks.AddRange(AnalyzeCleanupPolicy(context));
        checks.AddRange(AnalyzeReleaseSafety(context));

        var passed = checks.Count(x => x.Severity == StabilityMemoryOptimizationSeverity.Pass);
        var warnings = checks.Count(x => x.Severity == StabilityMemoryOptimizationSeverity.Warning);
        var blocking = checks.Count(x => x.Severity == StabilityMemoryOptimizationSeverity.Blocking);
        var score = Math.Clamp(100 - warnings * 7 - blocking * 25, 0, 100);

        var summary = blocking > 0
            ? $"RC33.2 Stability & Memory Optimization: найдено {blocking} критических рисков, {warnings} предупреждений, стабильность {score}%."
            : warnings > 0
                ? $"RC33.2 Stability & Memory Optimization: приложение стабильно, есть {warnings} предупреждений, стабильность {score}%."
                : $"RC33.2 Stability & Memory Optimization: память, кэши и долгие операции находятся в стабильном состоянии, стабильность {score}%.";

        return new StabilityMemoryOptimizationSnapshot(
            DateTime.UtcNow,
            workingSetBytes,
            privateMemoryBytes,
            managedMemoryBytes,
            visibleItems,
            cacheEntries,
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

    public string ExportMarkdown(StabilityMemoryOptimizationSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);
        var filePath = Path.Combine(folder, "RC33_2_Stability_Memory_Optimization.md");

        var lines = new List<string>
        {
            "# RC33.2 - Stability & Memory Optimization",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Working set: {FormatBytes(snapshot.WorkingSetBytes)}",
            $"Private memory: {FormatBytes(snapshot.PrivateMemoryBytes)}",
            $"Managed memory: {FormatBytes(snapshot.ManagedMemoryBytes)}",
            $"Visible UI items: {snapshot.VisibleItemCount:N0}",
            $"Cache entries: {snapshot.CacheEntryCount:N0}",
            $"Busy: {snapshot.IsBusy}",
            $"Active scan cancellation source: {snapshot.HasActiveScanCancellation}",
            $"Startup warmup cancellation source: {snapshot.HasStartupWarmupCancellation}",
            $"Stability score: {snapshot.StabilityScore}%",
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

    public StabilityMemoryOptimizationAdvice BuildAdvice(StabilityMemoryOptimizationSnapshot snapshot)
    {
        var actions = new List<string>();

        if (snapshot.WorkingSetBytes >= ElevatedWorkingSetBytes)
        {
            actions.Add("Закрыть неиспользуемые workspace перед большим сканированием маршрута.");
        }

        if (snapshot.CacheEntryCount >= ElevatedCacheEntries)
        {
            actions.Add("Очистить временные кэши анализа после завершения текущей операции.");
        }

        if (snapshot.VisibleItemCount >= ElevatedVisibleItems)
        {
            actions.Add("Использовать постраничный вывод или фильтры для больших таблиц результатов.");
        }

        if (snapshot.IsBusy)
        {
            actions.Add("Не запускать вторую тяжелую операцию до завершения текущей фоновой задачи.");
        }

        if (actions.Count == 0)
        {
            actions.Add("Состояние стабильное: специальных действий по памяти не требуется.");
        }

        return new StabilityMemoryOptimizationAdvice(
            DateTime.UtcNow,
            snapshot.StabilityScore,
            actions.ToArray());
    }

    private static IEnumerable<StabilityMemoryOptimizationCheck> AnalyzeMemory(long workingSetBytes, long privateMemoryBytes, long managedMemoryBytes)
    {
        if (workingSetBytes >= HighWorkingSetBytes)
        {
            yield return StabilityMemoryOptimizationCheck.Blocking("Memory", $"Working set слишком высокий: {FormatBytes(workingSetBytes)}. Требуется проверить большие коллекции и долгоживущие ссылки workspace.");
        }
        else if (workingSetBytes >= ElevatedWorkingSetBytes)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Memory", $"Working set повышен: {FormatBytes(workingSetBytes)}. Рекомендуется контролировать память при сканировании крупных маршрутов.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Memory", $"Working set в норме: {FormatBytes(workingSetBytes)}.");
        }

        if (managedMemoryBytes >= ElevatedManagedBytes)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Managed memory", $"Managed-память повышена: {FormatBytes(managedMemoryBytes)}. Проверьте удержание результатов анализа и временных коллекций.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Managed memory", $"Managed-память в норме: {FormatBytes(managedMemoryBytes)}.");
        }

        if (privateMemoryBytes <= 0)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Private memory", "Private memory не удалось определить корректно.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Private memory", $"Private memory читается корректно: {FormatBytes(privateMemoryBytes)}.");
        }
    }

    private static IEnumerable<StabilityMemoryOptimizationCheck> AnalyzeCollections(int visibleItems, int cacheEntries, StabilityMemoryOptimizationContext context)
    {
        if (visibleItems >= HighVisibleItems)
        {
            yield return StabilityMemoryOptimizationCheck.Blocking("UI collections", $"Очень большой объем видимых данных: {visibleItems:N0} элементов. Нужна фильтрация или виртуализация таблиц.");
        }
        else if (visibleItems >= ElevatedVisibleItems)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("UI collections", $"Большой объем видимых данных: {visibleItems:N0} элементов. Желательна проверка виртуализации DataGrid/ListView.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("UI collections", $"Видимые коллекции в норме: {visibleItems:N0} элементов.");
        }

        if (cacheEntries >= HighCacheEntries)
        {
            yield return StabilityMemoryOptimizationCheck.Blocking("Caches", $"Кэши слишком большие: {cacheEntries:N0} записей. Требуется ограничение/очистка временных кэшей.");
        }
        else if (cacheEntries >= ElevatedCacheEntries)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Caches", $"Кэши повышены: {cacheEntries:N0} записей. Рекомендуется очистка после завершения workflow.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Caches", $"Размер кэшей в норме: {cacheEntries:N0} записей.");
        }

        if (context.LargeDatasetMode)
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Large dataset mode", "Режим крупного набора данных включен и учитывается при оценке стабильности.");
        }
    }

    private static IEnumerable<StabilityMemoryOptimizationCheck> AnalyzeOperations(StabilityMemoryOptimizationContext context)
    {
        if (context.IsBusy && !context.HasActiveScanCancellation)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Background operations", "Есть активная операция без видимого токена отмены. Для долгих сканирований нужен безопасный путь отмены.");
        }
        else if (context.IsBusy)
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Background operations", "Активная операция имеет управляемый lifecycle и канал отмены.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Background operations", "Долгие операции сейчас не выполняются.");
        }

        if (context.HasStartupWarmupCancellation)
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Startup warmup", "Startup warmup управляется cancellation source.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Startup warmup", "Startup warmup cancellation source отсутствует или уже освобожден; это допустимо после завершения запуска.");
        }
    }

    private static IEnumerable<StabilityMemoryOptimizationCheck> AnalyzeCleanupPolicy(StabilityMemoryOptimizationContext context)
    {
        if (context.DisposableResourceCount < 0)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Cleanup policy", "Количество disposable-ресурсов передано некорректно.");
        }
        else if (context.DisposableResourceCount > 0 && !context.CleanupPolicyRegistered)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Cleanup policy", $"Есть disposable-ресурсы ({context.DisposableResourceCount}), но политика очистки не зарегистрирована.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Cleanup policy", "Политика очистки ресурсов не содержит блокирующих рисков.");
        }
    }

    private static IEnumerable<StabilityMemoryOptimizationCheck> AnalyzeReleaseSafety(StabilityMemoryOptimizationContext context)
    {
        if (context.ReleaseReadinessScore < 70)
        {
            yield return StabilityMemoryOptimizationCheck.Blocking("Release readiness", $"Release readiness score низкий: {context.ReleaseReadinessScore}%. Нельзя фиксировать релиз без повторного аудита.");
        }
        else if (context.ReleaseReadinessScore < 90)
        {
            yield return StabilityMemoryOptimizationCheck.Warning("Release readiness", $"Release readiness score требует внимания: {context.ReleaseReadinessScore}%.");
        }
        else
        {
            yield return StabilityMemoryOptimizationCheck.Pass("Release readiness", $"Release readiness score высокий: {context.ReleaseReadinessScore}%.");
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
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

public sealed record StabilityMemoryOptimizationContext(
    bool IsBusy,
    bool HasActiveScanCancellation,
    bool HasStartupWarmupCancellation,
    int RouteCount,
    int ResultCount,
    int ScenarioCount,
    int DiagnosticEntryCount,
    int RouteAnalysisCacheCount,
    int ScenarioAnalysisCacheCount,
    int NavigationHistoryCount,
    int TransientWorkspaceCacheCount,
    bool LargeDatasetMode,
    int DisposableResourceCount,
    bool CleanupPolicyRegistered,
    int ReleaseReadinessScore);

public sealed record StabilityMemoryOptimizationSnapshot(
    DateTime CheckedAtUtc,
    long WorkingSetBytes,
    long PrivateMemoryBytes,
    long ManagedMemoryBytes,
    int VisibleItemCount,
    int CacheEntryCount,
    bool IsBusy,
    bool HasActiveScanCancellation,
    bool HasStartupWarmupCancellation,
    int StabilityScore,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    IReadOnlyList<StabilityMemoryOptimizationCheck> Checks)
{
    public static StabilityMemoryOptimizationSnapshot Empty { get; } = new(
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
        "RC33.2 Stability & Memory Optimization еще не выполнен.",
        Array.Empty<StabilityMemoryOptimizationCheck>());
}

public sealed record StabilityMemoryOptimizationCheck(
    StabilityMemoryOptimizationSeverity Severity,
    string Area,
    string Message)
{
    public static StabilityMemoryOptimizationCheck Pass(string area, string message) => new(StabilityMemoryOptimizationSeverity.Pass, area, message);
    public static StabilityMemoryOptimizationCheck Warning(string area, string message) => new(StabilityMemoryOptimizationSeverity.Warning, area, message);
    public static StabilityMemoryOptimizationCheck Blocking(string area, string message) => new(StabilityMemoryOptimizationSeverity.Blocking, area, message);
}

public sealed record StabilityMemoryOptimizationAdvice(
    DateTime CreatedAtUtc,
    int StabilityScore,
    IReadOnlyList<string> RecommendedActions);

public enum StabilityMemoryOptimizationSeverity
{
    Pass,
    Warning,
    Blocking
}
