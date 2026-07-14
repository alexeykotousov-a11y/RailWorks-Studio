using System;
using System.Diagnostics;
using System.Threading;

namespace RailWorksStudio.App;

public sealed record LongOperationSnapshot(
    bool IsActive,
    bool CancellationRequested,
    string OperationName,
    string TargetName,
    string CurrentStep,
    string StageText,
    int Percent,
    int TotalItems,
    TimeSpan Elapsed,
    DateTimeOffset StartedAt)
{
    public static LongOperationSnapshot Idle { get; } = new(
        false,
        false,
        "Нет активной операции",
        string.Empty,
        "Ожидание команды пользователя",
        "Готово",
        0,
        0,
        TimeSpan.Zero,
        DateTimeOffset.MinValue);

    public string BuildStatusText()
    {
        if (!IsActive)
        {
            return CurrentStep;
        }

        var target = string.IsNullOrWhiteSpace(TargetName) ? string.Empty : $" • {TargetName}";
        var cancel = CancellationRequested ? " • запрошена отмена" : string.Empty;
        return $"{OperationName}{target} • {Percent}% • {CurrentStep}{cancel}";
    }
}

public sealed class LongOperationBackgroundTaskService
{
    private readonly Stopwatch _stopwatch = new();
    private LongOperationSnapshot _current = LongOperationSnapshot.Idle;

    public LongOperationSnapshot Current => _current;

    public bool IsActive => _current.IsActive;

    public LongOperationSnapshot Begin(string operationName, string targetName, int totalItems)
    {
        _stopwatch.Restart();
        _current = new LongOperationSnapshot(
            true,
            false,
            Normalize(operationName, "Долгая операция"),
            Normalize(targetName, string.Empty),
            "Подготовка фоновой операции",
            "Stage 0 / 5",
            0,
            Math.Max(0, totalItems),
            TimeSpan.Zero,
            DateTimeOffset.Now);

        RuntimeDiagnosticsService.RecordInfo("LongOperation", $"Started: {_current.OperationName} / {_current.TargetName}");
        return _current;
    }

    public LongOperationSnapshot Report(int percent, string currentStep, string stageText)
    {
        if (!_current.IsActive)
        {
            return _current;
        }

        _current = _current with
        {
            Percent = Math.Clamp(percent, 0, 100),
            CurrentStep = Normalize(currentStep, "Выполнение фоновой операции"),
            StageText = Normalize(stageText, _current.StageText),
            Elapsed = _stopwatch.Elapsed
        };

        return _current;
    }

    public LongOperationSnapshot RequestCancellation()
    {
        if (!_current.IsActive)
        {
            return _current;
        }

        _current = _current with
        {
            CancellationRequested = true,
            CurrentStep = "Запрошена отмена. Ожидаем безопасную точку остановки.",
            StageText = "Отмена операции",
            Elapsed = _stopwatch.Elapsed
        };

        RuntimeDiagnosticsService.RecordInfo("LongOperation", $"Cancellation requested: {_current.OperationName}");
        return _current;
    }

    public LongOperationSnapshot Complete(string finalStep = "Операция завершена")
    {
        if (!_current.IsActive)
        {
            return LongOperationSnapshot.Idle;
        }

        _stopwatch.Stop();
        _current = _current with
        {
            IsActive = false,
            Percent = 100,
            CurrentStep = Normalize(finalStep, "Операция завершена"),
            StageText = "Готово",
            Elapsed = _stopwatch.Elapsed
        };

        RuntimeDiagnosticsService.RecordInfo("LongOperation", $"Completed: {_current.OperationName} in {_current.Elapsed}");
        return _current;
    }

    public LongOperationSnapshot Cancel()
    {
        if (!_current.IsActive)
        {
            return LongOperationSnapshot.Idle;
        }

        _stopwatch.Stop();
        _current = _current with
        {
            IsActive = false,
            CancellationRequested = true,
            CurrentStep = "Операция отменена пользователем",
            StageText = "Отменено",
            Elapsed = _stopwatch.Elapsed
        };

        RuntimeDiagnosticsService.RecordInfo("LongOperation", $"Cancelled: {_current.OperationName} in {_current.Elapsed}");
        return _current;
    }

    public LongOperationSnapshot Fail(Exception ex)
    {
        if (!_current.IsActive)
        {
            return LongOperationSnapshot.Idle;
        }

        _stopwatch.Stop();
        _current = _current with
        {
            IsActive = false,
            CurrentStep = "Операция завершилась ошибкой: " + ex.Message,
            StageText = "Ошибка",
            Elapsed = _stopwatch.Elapsed
        };

        RuntimeDiagnosticsService.RecordException("LongOperation", ex);
        return _current;
    }

    public static bool ShouldRunInBackground(string commandKey)
    {
        if (string.IsNullOrWhiteSpace(commandKey))
        {
            return false;
        }

        return commandKey.Contains("scan", StringComparison.OrdinalIgnoreCase)
            || commandKey.Contains("analy", StringComparison.OrdinalIgnoreCase)
            || commandKey.Contains("build", StringComparison.OrdinalIgnoreCase)
            || commandKey.Contains("export", StringComparison.OrdinalIgnoreCase)
            || commandKey.Contains("repair", StringComparison.OrdinalIgnoreCase)
            || commandKey.Contains("recover", StringComparison.OrdinalIgnoreCase);
    }

    public static CancellationToken ThrowIfCancellationRequested(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return token;
    }

    private static string Normalize(string value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}
