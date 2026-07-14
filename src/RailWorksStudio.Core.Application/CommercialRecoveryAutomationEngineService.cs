using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Diagnostics;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC34.9: коммерческий движок автоматизации восстановления.
/// Строит детерминированный dependency-aware план, сохраняет очередь и прогресс,
/// пропускает уже завершённые элементы, безопасно возобновляет прерванный сеанс
/// и передаёт фактические изменения в проверенный RC34.8 recovery/rollback контур.
/// </summary>
public sealed class CommercialRecoveryAutomationEngineService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly SemaphoreSlim ExecutionGate = new(1, 1);
    private static readonly TimeSpan ProgressThrottle = TimeSpan.FromMilliseconds(125);
    private readonly OneClickIntelligentAssetRecoveryService _recovery = new();

    public CommercialRecoveryAutomationResult Execute(
        IEnumerable<AssetItem> assets,
        string routePath,
        IProgress<CommercialRecoveryAutomationProgress>? progress = null,
        CommercialRecoveryExecutionControl? executionControl = null,
        CancellationToken cancellationToken = default)
    {
        var source = assets?.Where(x => x is not null).ToList() ?? new List<AssetItem>();
        executionControl ??= new CommercialRecoveryExecutionControl();
        var gateAcquired = false;
        var totalStopwatch = Stopwatch.StartNew();
        var result = new CommercialRecoveryAutomationResult
        {
            RoutePath = routePath ?? string.Empty,
            StartedAtUtc = DateTime.UtcNow,
            RequestedCount = source.Count
        };

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            result.Status = "Маршрут не выбран";
            result.Summary = "Автоматизация не запущена: выберите существующую папку маршрута.";
            return result.Finish();
        }

        try
        {
            gateAcquired = ExecutionGate.Wait(0, cancellationToken);
            if (!gateAcquired)
            {
                result.Status = "AlreadyRunning";
                result.Summary = "Другой процесс автоматического восстановления уже выполняется. Повторный запуск заблокирован.";
                return result.Finish();
            }

        var root = Path.Combine(routePath, "_RailWorksStudioBackups", "RC34_9");
        Directory.CreateDirectory(root);
        result.AutomationRoot = root;
        result.StatePath = Path.Combine(root, "commercial_recovery_automation_state.json");

        var previous = LoadState(result.StatePath, routePath);
        RecoverInterruptedItems(previous);
        var completedKeys = previous.Items
            .Where(x => x.Status is "Applied" or "Validated" or "AlreadyRecovered")
            .Select(x => x.ItemKey)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        result.Items = BuildPlan(source, completedKeys);
        result.PlannedCount = result.Items.Count;
        result.ResumedCount = result.Items.Count(x => x.Status == "AlreadyRecovered");
        SaveState(result);

        var executable = result.Items.Where(x => x.Status == "Queued").ToList();
        var sourceByKey = source
            .GroupBy(BuildItemKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
        var processed = 0;
        var lastProgressAt = DateTime.MinValue;
        foreach (var group in executable.GroupBy(x => x.SourceFileKey, StringComparer.OrdinalIgnoreCase))
        {
            // Операции, затрагивающие один файл, намеренно выполняются последовательно.
            // Это предотвращает гонки записи и сохраняет корректность RC34.8 rollback-манифеста.
            foreach (var planItem in group)
            {
                executionControl.WaitIfPaused(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                processed++;
                planItem.Status = "Running";
                planItem.StartedAtUtc = DateTime.UtcNow;
                SaveState(result);
                var now = DateTime.UtcNow;
                if (now - lastProgressAt >= ProgressThrottle || processed == executable.Count)
                {
                    progress?.Report(new CommercialRecoveryAutomationProgress
                    {
                        Current = processed,
                        Total = executable.Count,
                        Percent = executable.Count == 0 ? 100 : (int)Math.Round(processed * 100d / executable.Count),
                        Message = "Восстановление: " + planItem.DisplayName
                    });
                    lastProgressAt = now;
                }

                sourceByKey.TryGetValue(planItem.ItemKey, out var asset);
                if (asset is null)
                {
                    planItem.Status = "Failed";
                    planItem.Message = "Исходный элемент очереди больше недоступен.";
                    planItem.CompletedAtUtc = DateTime.UtcNow;
                    SaveState(result);
                    continue;
                }

                executionControl.WaitIfPaused(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                var session = _recovery.RecoverSelected(asset, routePath);
                result.RecoverySessions.Add(new CommercialRecoveryAutomationSessionReference
                {
                    ItemKey = planItem.ItemKey,
                    Status = session.Status,
                    JournalPath = session.JournalPath,
                    FinalReportPath = session.FinalReportPath,
                    BackupRoot = session.BackupRoot
                });

                var applied = session.Items.FirstOrDefault();
                planItem.Status = applied?.Status == "Applied" && session.ValidationReport.FailedCount == 0
                    ? "Validated"
                    : applied?.Status ?? "Failed";
                planItem.Message = applied?.Message ?? session.Summary;
                planItem.TargetPath = applied?.TargetPath ?? string.Empty;
                planItem.BackupPath = applied?.BackupPath ?? string.Empty;
                planItem.CompletedAtUtc = DateTime.UtcNow;
                SaveState(result);
            }
        }

        Complete(result);
        result.Duration = totalStopwatch.Elapsed;
        WriteReports(result);
        SaveState(result);
        progress?.Report(new CommercialRecoveryAutomationProgress
        {
            Current = executable.Count,
            Total = executable.Count,
            Percent = 100,
            Message = result.Summary
        });
        return result;
        }
        finally
        {
            totalStopwatch.Stop();
            if (gateAcquired)
            {
                ExecutionGate.Release();
            }
        }
    }

    public CommercialRecoveryAutomationResult BuildDryRun(IEnumerable<AssetItem> assets, string routePath)
    {
        var source = assets?.Where(x => x is not null).ToList() ?? new List<AssetItem>();
        var result = new CommercialRecoveryAutomationResult
        {
            RoutePath = routePath ?? string.Empty,
            StartedAtUtc = DateTime.UtcNow,
            RequestedCount = source.Count,
            Status = "DryRun"
        };
        result.Items = BuildPlan(source, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        result.PlannedCount = result.Items.Count;
        Complete(result, dryRun: true);
        return result;
    }

    private static List<CommercialRecoveryAutomationItem> BuildPlan(
        IEnumerable<AssetItem> assets,
        HashSet<string> completedKeys)
    {
        return assets
            .Select((asset, index) => new CommercialRecoveryAutomationItem
            {
                ItemKey = BuildItemKey(asset),
                DisplayName = string.IsNullOrWhiteSpace(asset.Name) ? asset.Blueprint : asset.Name,
                Provider = asset.Provider ?? string.Empty,
                Product = asset.Product ?? string.Empty,
                Blueprint = asset.Blueprint ?? string.Empty,
                ReplacementBlueprint = asset.ReplacementBlueprint ?? string.Empty,
                ReplacementScore = asset.ReplacementScore,
                SourceFileKey = NormalizeSourceFile(asset.SourceFile),
                OriginalOrder = index,
                Status = completedKeys.Contains(BuildItemKey(asset)) ||
                         string.Equals(asset.RecoveryStatus, "Восстановлено", StringComparison.OrdinalIgnoreCase)
                    ? "AlreadyRecovered"
                    : CanQueue(asset) ? "Queued" : "ManualReview",
                Message = CanQueue(asset)
                    ? "Готово к безопасному автоматическому восстановлению."
                    : "Недостаточно данных или уверенности; требуется ручная проверка."
            })
            .OrderBy(x => x.Status == "Queued" ? 0 : x.Status == "AlreadyRecovered" ? 1 : 2)
            .ThenBy(x => x.SourceFileKey, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(x => x.ReplacementScore)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.OriginalOrder)
            .ToList();
    }

    private static bool CanQueue(AssetItem item) =>
        !string.IsNullOrWhiteSpace(item.ReplacementBlueprint) &&
        item.ReplacementScore >= 62 &&
        !string.IsNullOrWhiteSpace(item.SourceFile);

    private static string NormalizeSourceFile(string? sourceFile) =>
        string.IsNullOrWhiteSpace(sourceFile) ? "~manual-review" : sourceFile.Trim().Replace('/', '\\');

    private static string BuildItemKey(AssetItem item)
    {
        var raw = string.Join("|", new[]
        {
            item.Provider ?? string.Empty,
            item.Product ?? string.Empty,
            item.Blueprint ?? item.Name ?? string.Empty,
            item.SourceFile ?? string.Empty,
            item.ReplacementBlueprint ?? string.Empty
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    private static CommercialRecoveryAutomationResult LoadState(string path, string routePath)
    {
        try
        {
            if (!File.Exists(path)) return new CommercialRecoveryAutomationResult();
            var state = JsonSerializer.Deserialize<CommercialRecoveryAutomationResult>(File.ReadAllText(path), JsonOptions);
            return state is not null && string.Equals(state.RoutePath, routePath, StringComparison.OrdinalIgnoreCase)
                ? state
                : new CommercialRecoveryAutomationResult();
        }
        catch
        {
            return new CommercialRecoveryAutomationResult();
        }
    }

    private static void SaveState(CommercialRecoveryAutomationResult result)
    {
        if (string.IsNullOrWhiteSpace(result.StatePath)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(result.StatePath) ?? ".");
            var temporary = result.StatePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(result, JsonOptions), Encoding.UTF8);
            File.Move(temporary, result.StatePath, overwrite: true);
        }
        catch
        {
            // Сбой сохранения прогресса не должен повреждать маршрут или recovery-сессию.
        }
    }

    private static void RecoverInterruptedItems(CommercialRecoveryAutomationResult state)
    {
        foreach (var item in state.Items.Where(x => x.Status == "Running"))
        {
            item.Status = "Queued";
            item.Message = "Операция была прервана аварийным завершением и возвращена в безопасную очередь.";
            item.StartedAtUtc = null;
            item.CompletedAtUtc = null;
        }
    }

    private static void Complete(CommercialRecoveryAutomationResult result, bool dryRun = false)
    {
        result.QueuedCount = result.Items.Count(x => x.Status == "Queued");
        result.ValidatedCount = result.Items.Count(x => x.Status == "Validated");
        result.AlreadyRecoveredCount = result.Items.Count(x => x.Status == "AlreadyRecovered");
        result.ManualReviewCount = result.Items.Count(x => x.Status == "ManualReview");
        result.FailedCount = result.Items.Count(x => x.Status is "Failed" or "ValidationFailed");
        result.CompletedCount = result.ValidatedCount + result.AlreadyRecoveredCount;
        result.ProgressPercent = result.PlannedCount == 0
            ? 100
            : Math.Clamp((int)Math.Round(result.CompletedCount * 100d / result.PlannedCount), 0, 100);
        result.Status = dryRun
            ? "DryRunReady"
            : result.FailedCount > 0 ? "CompletedWithErrors"
            : result.ManualReviewCount > 0 ? "CompletedWithReview"
            : "Completed";
        result.Summary = dryRun
            ? $"RC34.9 Dry Run: запланировано {result.PlannedCount:N0}, готово {result.QueuedCount:N0}, ручная проверка {result.ManualReviewCount:N0}."
            : $"RC34.9 Automation: подтверждено {result.ValidatedCount:N0}, ранее восстановлено {result.AlreadyRecoveredCount:N0}, ручная проверка {result.ManualReviewCount:N0}, ошибок {result.FailedCount:N0}.";
        result.FinishedAtUtc = DateTime.UtcNow;
    }

    private static void WriteReports(CommercialRecoveryAutomationResult result)
    {
        try
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            result.FinalReportPath = Path.Combine(result.AutomationRoot, $"commercial_recovery_automation_{stamp}.json");
            File.WriteAllText(result.FinalReportPath, JsonSerializer.Serialize(result, JsonOptions), Encoding.UTF8);
            var textPath = Path.ChangeExtension(result.FinalReportPath, ".txt");
            File.WriteAllLines(textPath, new[]
            {
                "RailWorks Studio RC34.9 — Commercial Recovery Automation Engine",
                "Маршрут: " + result.RoutePath,
                "Статус: " + result.Status,
                "Запрошено: " + result.RequestedCount,
                "Запланировано: " + result.PlannedCount,
                "Подтверждено: " + result.ValidatedCount,
                "Уже восстановлено: " + result.AlreadyRecoveredCount,
                "Ручная проверка: " + result.ManualReviewCount,
                "Ошибки: " + result.FailedCount,
                "Прогресс: " + result.ProgressPercent + "%",
                "Состояние: " + result.StatePath,
                "Длительность: " + result.Duration.ToString(@"hh\:mm\:ss"),
                "Итог: " + result.Summary
            }, Encoding.UTF8);
        }
        catch
        {
            // Отчёт дополняет журналы RC34.8 и не должен прерывать восстановление.
        }
    }
}

public sealed class CommercialRecoveryAutomationResult
{
    public string RoutePath { get; set; } = string.Empty;
    public string AutomationRoot { get; set; } = string.Empty;
    public string StatePath { get; set; } = string.Empty;
    public string FinalReportPath { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime FinishedAtUtc { get; set; }
    public TimeSpan Duration { get; set; }
    public string Status { get; set; } = "NotStarted";
    public string Summary { get; set; } = string.Empty;
    public int RequestedCount { get; set; }
    public int PlannedCount { get; set; }
    public int QueuedCount { get; set; }
    public int CompletedCount { get; set; }
    public int ValidatedCount { get; set; }
    public int AlreadyRecoveredCount { get; set; }
    public int ResumedCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int FailedCount { get; set; }
    public int ProgressPercent { get; set; }
    public List<CommercialRecoveryAutomationItem> Items { get; set; } = new();
    public List<CommercialRecoveryAutomationSessionReference> RecoverySessions { get; set; } = new();

    public CommercialRecoveryAutomationResult Finish()
    {
        FinishedAtUtc = DateTime.UtcNow;
        return this;
    }
}

public sealed class CommercialRecoveryAutomationItem
{
    public string ItemKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string ReplacementBlueprint { get; set; } = string.Empty;
    public int ReplacementScore { get; set; }
    public string SourceFileKey { get; set; } = string.Empty;
    public int OriginalOrder { get; set; }
    public string Status { get; set; } = "Queued";
    public string Message { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string BackupPath { get; set; } = string.Empty;
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class CommercialRecoveryAutomationSessionReference
{
    public string ItemKey { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string JournalPath { get; set; } = string.Empty;
    public string FinalReportPath { get; set; } = string.Empty;
    public string BackupRoot { get; set; } = string.Empty;
}

public sealed class CommercialRecoveryAutomationProgress
{
    public int Current { get; set; }
    public int Total { get; set; }
    public int Percent { get; set; }
    public string Message { get; set; } = string.Empty;
}


public sealed class CommercialRecoveryExecutionControl : IDisposable
{
    private readonly ManualResetEventSlim _resumeGate = new(initialState: true);

    public bool IsPaused => !_resumeGate.IsSet;

    public void Pause() => _resumeGate.Reset();

    public void Resume() => _resumeGate.Set();

    public void WaitIfPaused(CancellationToken cancellationToken)
    {
        _resumeGate.Wait(cancellationToken);
    }

    public void Dispose() => _resumeGate.Dispose();
}
