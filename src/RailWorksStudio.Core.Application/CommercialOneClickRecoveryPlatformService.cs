using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC35.0: единая коммерческая платформа восстановления маршрута в один клик.
/// Оркестрирует предварительную проверку, построение плана, безопасное выполнение RC34.9,
/// постпроверку и выпуск итогового операторского отчёта.
/// </summary>
public sealed class CommercialOneClickRecoveryPlatformService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly CommercialRecoveryAutomationEngineService _automation = new();

    public CommercialOneClickRecoveryResult Execute(
        IEnumerable<AssetItem> assets,
        string routePath,
        IProgress<CommercialOneClickRecoveryProgress>? progress = null,
        CancellationToken cancellationToken = default,
        CommercialRecoveryExecutionControl? executionControl = null)
    {
        var source = assets?.Where(x => x is not null).ToList() ?? new List<AssetItem>();
        executionControl ??= new CommercialRecoveryExecutionControl();
        var stopwatch = Stopwatch.StartNew();
        var etaEstimator = new RecoveryEtaEstimator();
        var result = new CommercialOneClickRecoveryResult
        {
            RoutePath = routePath?.Trim() ?? string.Empty,
            StartedAtUtc = DateTime.UtcNow,
            RequestedCount = source.Count,
            Status = "Running"
        };

        try
        {
            Report(progress, 1, 8, 2, "Предварительная проверка", "Проверка маршрута и данных восстановления.", stopwatch, etaEstimator);
            executionControl.WaitIfPaused(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(result.RoutePath) || !Directory.Exists(result.RoutePath))
            {
                result.Status = "Blocked";
                result.Summary = "Восстановление не запущено: выберите существующую папку маршрута.";
                return Finish(result, stopwatch);
            }

            if (source.Count == 0)
            {
                result.Status = "NothingToDo";
                result.Summary = "Недостающие объекты не обнаружены. Восстановление не требуется.";
                return Finish(result, stopwatch);
            }

            result.PlatformRoot = Path.Combine(result.RoutePath, "_RailWorksStudioBackups", "RC35_2");
            Directory.CreateDirectory(result.PlatformRoot);
            result.SessionId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N")[..8];
            result.SessionRoot = Path.Combine(result.PlatformRoot, result.SessionId);
            Directory.CreateDirectory(result.SessionRoot);
            result.RuntimeStatePath = Path.Combine(result.SessionRoot, "one_click_runtime_state.json");
            WriteRuntimeState(result, 1, "Предварительная проверка завершена.");

            Report(progress, 2, 8, 10, "Анализ готовности", "Оценка рекомендаций и ограничений автоматического восстановления.", stopwatch, etaEstimator);
            executionControl.WaitIfPaused(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            result.ReadyCount = source.Count(IsAutomationReady);
            result.ManualReviewCount = source.Count - result.ReadyCount;
            WriteRuntimeState(result, 2, "Анализ готовности завершён.");

            Report(progress, 3, 8, 22, "Построение Recovery Plan", "Формирование dependency-aware очереди восстановления.", stopwatch, etaEstimator);
            executionControl.WaitIfPaused(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            result.DryRun = _automation.BuildDryRun(source, result.RoutePath);
            result.PlannedCount = result.DryRun.PlannedCount;

            WriteCheckpoint(result, "plan_created.json");
            WriteRuntimeState(result, 3, "Recovery Plan сохранён.");

            Report(progress, 4, 8, 32, "Подготовка безопасности", "Инициализация резервных копий, журналов и rollback-контура.", stopwatch, etaEstimator);
            executionControl.WaitIfPaused(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            WriteRuntimeState(result, 4, "Контур безопасности подготовлен.");

            Report(progress, 5, 8, 40, "Автоматическое восстановление", "Запуск безопасной очереди RC34.9.", stopwatch, etaEstimator);
            var automationProgress = new Progress<CommercialRecoveryAutomationProgress>(value =>
            {
                var mappedPercent = 40 + (int)Math.Round(value.Percent * 0.42d);
                Report(progress, 5, 8, mappedPercent, "Автоматическое восстановление", value.Message, stopwatch, etaEstimator);
            });
            result.Automation = _automation.Execute(
                source,
                result.RoutePath,
                automationProgress,
                executionControl,
                cancellationToken);

            executionControl.WaitIfPaused(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            Report(progress, 6, 8, 84, "Постпроверка", "Проверка статусов применения и результатов валидации.", stopwatch, etaEstimator);
            result.ValidatedCount = result.Automation.ValidatedCount;
            result.AlreadyRecoveredCount = result.Automation.AlreadyRecoveredCount;
            result.FailedCount = result.Automation.FailedCount;
            result.CompletedCount = result.Automation.CompletedCount;
            result.ResumedCount = result.Automation.ResumedCount;
            result.AutomationDuration = result.Automation.Duration;
            WriteRuntimeState(result, 6, "Постпроверка завершена.");

            Report(progress, 7, 8, 92, "Коммерческий итог", "Формирование сводки, ссылок на журналы и отчёты.", stopwatch, etaEstimator);
            result.Status = result.FailedCount > 0
                ? "CompletedWithWarnings"
                : result.ManualReviewCount > 0
                    ? "CompletedWithManualReview"
                    : "Completed";

            result.Summary = BuildSummary(result);
            result.Duration = stopwatch.Elapsed;
            WriteRuntimeState(result, 7, "Коммерческий итог сформирован.");
            WriteReports(result);

            Report(progress, 8, 8, 100, "Завершено", result.Summary, stopwatch, etaEstimator);
            return Finish(result, stopwatch);
        }
        catch (OperationCanceledException)
        {
            result.Status = "Cancelled";
            result.Summary = "Операция остановлена пользователем. Уже завершённые безопасные операции и журналы сохранены.";
            result.Duration = stopwatch.Elapsed;
            WriteReports(result);
            return Finish(result, stopwatch);
        }
        catch (Exception ex)
        {
            result.Status = "Failed";
            result.ErrorMessage = ex.Message;
            result.Summary = "One-Click Recovery завершился с ошибкой: " + ex.Message;
            result.Duration = stopwatch.Elapsed;
            WriteReports(result);
            return Finish(result, stopwatch);
        }
    }

    private static bool IsAutomationReady(AssetItem item) =>
        !string.IsNullOrWhiteSpace(item.ReplacementBlueprint) &&
        item.ReplacementScore >= 62 &&
        !string.IsNullOrWhiteSpace(item.SourceFile);

    private static string BuildSummary(CommercialOneClickRecoveryResult result)
    {
        var summary = $"RC35.2 завершён: подтверждено {result.ValidatedCount}, уже восстановлено {result.AlreadyRecoveredCount}, ручная проверка {result.ManualReviewCount}, ошибок {result.FailedCount}.";
        return result.Status == "Completed" ? summary + " Маршрут прошёл автоматический контур без ошибок." : summary;
    }

    private static void Report(
        IProgress<CommercialOneClickRecoveryProgress>? progress,
        int stage,
        int stageCount,
        int percent,
        string stageName,
        string message,
        Stopwatch stopwatch,
        RecoveryEtaEstimator etaEstimator)
    {
        var elapsed = stopwatch.Elapsed;
        var eta = etaEstimator.Estimate(percent, elapsed);

        progress?.Report(new CommercialOneClickRecoveryProgress
        {
            Stage = stage,
            StageCount = stageCount,
            Percent = Math.Clamp(percent, 0, 100),
            StageName = stageName,
            Message = message,
            Elapsed = elapsed,
            EstimatedRemaining = eta
        });
    }

    private static CommercialOneClickRecoveryResult Finish(CommercialOneClickRecoveryResult result, Stopwatch stopwatch)
    {
        stopwatch.Stop();
        result.Duration = stopwatch.Elapsed;
        result.FinishedAtUtc = DateTime.UtcNow;
        return result;
    }

    private static void WriteCheckpoint(CommercialOneClickRecoveryResult result, string fileName)
    {
        if (string.IsNullOrWhiteSpace(result.SessionRoot)) return;
        try
        {
            var path = Path.Combine(result.SessionRoot, fileName);
            File.WriteAllText(path, JsonSerializer.Serialize(result.DryRun, JsonOptions), Encoding.UTF8);
            result.PlanPath = path;
        }
        catch
        {
            // Контрольная копия плана не должна блокировать сам recovery pipeline.
        }
    }

    private static void WriteRuntimeState(CommercialOneClickRecoveryResult result, int stage, string message)
    {
        if (string.IsNullOrWhiteSpace(result.RuntimeStatePath)) return;
        try
        {
            var state = new CommercialOneClickRuntimeState
            {
                SessionId = result.SessionId,
                RoutePath = result.RoutePath,
                Stage = stage,
                Message = message,
                UpdatedAtUtc = DateTime.UtcNow,
                RequestedCount = result.RequestedCount,
                PlannedCount = result.PlannedCount,
                CompletedCount = result.CompletedCount,
                FailedCount = result.FailedCount
            };
            var temporary = result.RuntimeStatePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(state, JsonOptions), Encoding.UTF8);
            File.Move(temporary, result.RuntimeStatePath, overwrite: true);
        }
        catch
        {
            // Runtime checkpoint is diagnostic and must not stop recovery.
        }
    }

    private static void WriteReports(CommercialOneClickRecoveryResult result)
    {
        if (string.IsNullOrWhiteSpace(result.SessionRoot)) return;
        try
        {
            Directory.CreateDirectory(result.SessionRoot);
            result.JsonReportPath = Path.Combine(result.SessionRoot, "commercial_one_click_recovery_report.json");
            result.TextReportPath = Path.Combine(result.SessionRoot, "commercial_one_click_recovery_report.txt");
            File.WriteAllText(result.JsonReportPath, JsonSerializer.Serialize(result, JsonOptions), Encoding.UTF8);
            File.WriteAllLines(result.TextReportPath, new[]
            {
                "RailWorks Studio RC35.2 — One-Click Recovery Performance & Stability Optimization",
                "Сессия: " + result.SessionId,
                "Маршрут: " + result.RoutePath,
                "Статус: " + result.Status,
                "Запрошено: " + result.RequestedCount,
                "Готово к автоматизации: " + result.ReadyCount,
                "Запланировано: " + result.PlannedCount,
                "Завершено: " + result.CompletedCount,
                "Подтверждено: " + result.ValidatedCount,
                "Уже восстановлено: " + result.AlreadyRecoveredCount,
                "Ручная проверка: " + result.ManualReviewCount,
                "Ошибки: " + result.FailedCount,
                "Возобновлено: " + result.ResumedCount,
                "Длительность автоматизации: " + result.AutomationDuration.ToString(@"hh\:mm\:ss"),
                "Длительность: " + result.Duration.ToString(@"hh\:mm\:ss"),
                "План: " + result.PlanPath,
                "Отчёт автоматизации RC34.9: " + (result.Automation?.FinalReportPath ?? string.Empty),
                "Итог: " + result.Summary,
                string.IsNullOrWhiteSpace(result.ErrorMessage) ? string.Empty : "Ошибка: " + result.ErrorMessage
            }, Encoding.UTF8);
        }
        catch
        {
            // Итоговый отчёт не должен скрывать фактический результат восстановления.
        }
    }
}

public sealed class CommercialOneClickRecoveryResult
{
    public string RoutePath { get; set; } = string.Empty;
    public string PlatformRoot { get; set; } = string.Empty;
    public string SessionId { get; set; } = string.Empty;
    public string SessionRoot { get; set; } = string.Empty;
    public string PlanPath { get; set; } = string.Empty;
    public string JsonReportPath { get; set; } = string.Empty;
    public string TextReportPath { get; set; } = string.Empty;
    public string RuntimeStatePath { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime FinishedAtUtc { get; set; }
    public TimeSpan Duration { get; set; }
    public string Status { get; set; } = "NotStarted";
    public string Summary { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public int RequestedCount { get; set; }
    public int ReadyCount { get; set; }
    public int PlannedCount { get; set; }
    public int CompletedCount { get; set; }
    public int ValidatedCount { get; set; }
    public int AlreadyRecoveredCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int FailedCount { get; set; }
    public int ResumedCount { get; set; }
    public TimeSpan AutomationDuration { get; set; }
    public CommercialRecoveryAutomationResult? DryRun { get; set; }
    public CommercialRecoveryAutomationResult? Automation { get; set; }
}

public sealed class CommercialOneClickRuntimeState
{
    public string SessionId { get; set; } = string.Empty;
    public string RoutePath { get; set; } = string.Empty;
    public int Stage { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public int RequestedCount { get; set; }
    public int PlannedCount { get; set; }
    public int CompletedCount { get; set; }
    public int FailedCount { get; set; }
}

internal sealed class RecoveryEtaEstimator
{
    private int _lastPercent;
    private TimeSpan _lastElapsed;
    private double? _secondsPerPercent;

    public TimeSpan? Estimate(int percent, TimeSpan elapsed)
    {
        percent = Math.Clamp(percent, 0, 100);
        if (percent <= 2 || percent >= 100) return percent >= 100 ? TimeSpan.Zero : null;

        if (percent > _lastPercent)
        {
            var deltaPercent = percent - _lastPercent;
            var deltaSeconds = Math.Max(0, (elapsed - _lastElapsed).TotalSeconds);
            if (deltaPercent > 0 && deltaSeconds > 0)
            {
                var sample = deltaSeconds / deltaPercent;
                _secondsPerPercent = _secondsPerPercent is null
                    ? sample
                    : (_secondsPerPercent.Value * 0.75d) + (sample * 0.25d);
            }

            _lastPercent = percent;
            _lastElapsed = elapsed;
        }

        var rate = _secondsPerPercent ?? (elapsed.TotalSeconds / Math.Max(1, percent));
        return TimeSpan.FromSeconds(Math.Max(0, rate * (100 - percent)));
    }
}

public sealed class CommercialOneClickRecoveryProgress
{
    public int Stage { get; set; }
    public int StageCount { get; set; }
    public int Percent { get; set; }
    public string StageName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public TimeSpan Elapsed { get; set; }
    public TimeSpan? EstimatedRemaining { get; set; }

    public string EtaText => EstimatedRemaining.HasValue
        ? EstimatedRemaining.Value.ToString(@"hh\:mm\:ss")
        : "расчёт...";
}
