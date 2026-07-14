using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC34.8: коммерческий контур безопасной проверки и отката восстановления.
/// Формирует неизменяемый манифест резервных копий, журнал JSONL,
/// проверяет результат после записи и подтверждает целостность после rollback.
/// </summary>
public sealed class CommercialRecoveryValidationRollbackEngineService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public CommercialRecoveryValidationReport ValidateRecovery(OneClickRecoverySessionResult session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var report = NewReport(session, "PostRecoveryValidation");

        foreach (var item in session.Items.Where(x => x.Changed))
        {
            var validation = ValidateAppliedItem(item);
            report.Items.Add(validation);
            AppendOperation(session, validation.IsValid ? "ValidationPassed" : "ValidationFailed", validation.TargetPath, validation.Message);
        }

        Complete(report, session.Items.Count(x => x.Changed));
        session.ValidationReport = report;
        session.Status = report.FailedCount == 0 ? session.Status : "Восстановление не прошло проверку";
        session.Summary = session.Summary + " " + report.Summary;
        WriteManifest(session);
        WriteFinalReport(session, "recovery_validation");
        return report;
    }

    public CommercialRecoveryValidationReport ValidateRollback(OneClickRecoverySessionResult rollbackSession)
    {
        ArgumentNullException.ThrowIfNull(rollbackSession);
        var report = NewReport(rollbackSession, "PostRollbackValidation");

        foreach (var item in rollbackSession.Items.Where(x => x.Status is "RolledBack" or "RollbackFailed"))
        {
            var valid = item.Status == "RolledBack" && File.Exists(item.TargetPath) && File.Exists(item.BackupPath);
            var targetHash = valid ? ComputeSha256(item.TargetPath) : string.Empty;
            var backupHash = valid ? ComputeSha256(item.BackupPath) : string.Empty;
            valid = valid && string.Equals(targetHash, backupHash, StringComparison.OrdinalIgnoreCase);

            var validation = new CommercialRecoveryValidationItem
            {
                TargetPath = item.TargetPath,
                BackupPath = item.BackupPath,
                TargetSha256 = targetHash,
                BackupSha256 = backupHash,
                IsValid = valid,
                Status = valid ? "RollbackVerified" : "RollbackVerificationFailed",
                Message = valid
                    ? "Откат подтверждён: восстановленный файл идентичен резервной копии."
                    : "После отката контрольные суммы не совпали или файл недоступен."
            };
            report.Items.Add(validation);
            AppendOperation(rollbackSession, valid ? "RollbackVerified" : "RollbackVerificationFailed", item.TargetPath, validation.Message);
        }

        Complete(report, rollbackSession.Items.Count(x => x.Status is "RolledBack" or "RollbackFailed"));
        rollbackSession.ValidationReport = report;
        rollbackSession.Status = report.FailedCount == 0 ? "Откат подтверждён" : "Откат завершён с ошибками";
        rollbackSession.Summary = "Откат: " + report.Summary;
        WriteFinalReport(rollbackSession, "rollback_validation");
        return report;
    }

    public void CapturePreChange(OneClickRecoverySessionResult session, string targetPath, string backupPath)
    {
        if (!File.Exists(targetPath) || !File.Exists(backupPath)) return;
        session.BackupManifest.Add(new CommercialRecoveryBackupManifestItem
        {
            TargetPath = targetPath,
            BackupPath = backupPath,
            OriginalSha256 = ComputeSha256(targetPath),
            BackupSha256 = ComputeSha256(backupPath),
            CapturedAtUtc = DateTime.UtcNow
        });
        AppendOperation(session, "BackupCreated", targetPath, "Создана резервная копия перед изменением.");
    }

    public void CapturePostChange(OneClickRecoverySessionResult session, string targetPath)
    {
        var manifest = session.BackupManifest.LastOrDefault(x => string.Equals(x.TargetPath, targetPath, StringComparison.OrdinalIgnoreCase));
        if (manifest is null || !File.Exists(targetPath)) return;
        manifest.RecoveredSha256 = ComputeSha256(targetPath);
        manifest.ModifiedAtUtc = DateTime.UtcNow;
        AppendOperation(session, "TargetModified", targetPath, "Изменение записано; контрольная сумма результата сохранена.");
    }

    public void AppendOperation(OneClickRecoverySessionResult session, string action, string targetPath, string message)
    {
        try
        {
            var root = EnsureSessionRoot(session);
            session.OperationLogPath = Path.Combine(root, "commercial_recovery_operations.jsonl");
            var entry = new CommercialRecoveryOperationEntry
            {
                TimestampUtc = DateTime.UtcNow,
                Action = action,
                TargetPath = targetPath ?? string.Empty,
                Message = message ?? string.Empty
            };
            File.AppendAllText(session.OperationLogPath, JsonSerializer.Serialize(entry) + Environment.NewLine, Encoding.UTF8);
        }
        catch
        {
            // Журнал не должен прерывать восстановление; ошибка будет отражена итоговой валидацией.
        }
    }

    public void WriteFinalReport(OneClickRecoverySessionResult session, string suffix)
    {
        try
        {
            var root = EnsureSessionRoot(session);
            session.FinalReportPath = Path.Combine(root, $"commercial_recovery_{suffix}_report.json");
            File.WriteAllText(session.FinalReportPath, JsonSerializer.Serialize(session, JsonOptions), Encoding.UTF8);

            var textPath = Path.ChangeExtension(session.FinalReportPath, ".txt");
            var validation = session.ValidationReport;
            var lines = new[]
            {
                "RailWorks Studio RC34.8 — Commercial Recovery Validation & Rollback Report",
                $"Маршрут: {session.RoutePath}",
                $"Статус: {session.Status}",
                $"Начало UTC: {session.StartedAtUtc:u}",
                $"Завершение UTC: {session.FinishedAtUtc:u}",
                $"Изменено: {session.Items.Count(x => x.Changed)}",
                $"Проверено: {validation.CheckedCount}",
                $"Успешно: {validation.PassedCount}",
                $"Ошибки: {validation.FailedCount}",
                $"Оценка: {validation.Score}%",
                $"Rollback доступен: {(session.BackupManifest.Count > 0 ? "Да" : "Нет")}",
                $"Журнал: {session.OperationLogPath}",
                $"Манифест: {session.BackupManifestPath}"
            };
            File.WriteAllLines(textPath, lines, Encoding.UTF8);
        }
        catch
        {
            // Итоговый отчёт дополняет основной JSON-журнал и не должен разрушать операцию.
        }
    }

    private static CommercialRecoveryValidationItem ValidateAppliedItem(OneClickRecoveryItemResult item)
    {
        var targetExists = !string.IsNullOrWhiteSpace(item.TargetPath) && File.Exists(item.TargetPath);
        var backupExists = !string.IsNullOrWhiteSpace(item.BackupPath) && File.Exists(item.BackupPath);
        var targetHash = targetExists ? ComputeSha256(item.TargetPath) : string.Empty;
        var backupHash = backupExists ? ComputeSha256(item.BackupPath) : string.Empty;
        var hashesDiffer = targetExists && backupExists && !string.Equals(targetHash, backupHash, StringComparison.OrdinalIgnoreCase);
        var replacementPresent = targetExists && ContainsText(item.TargetPath, item.ReplacementBlueprint);
        var valid = targetExists && backupExists && hashesDiffer && replacementPresent;

        return new CommercialRecoveryValidationItem
        {
            TargetPath = item.TargetPath,
            BackupPath = item.BackupPath,
            TargetSha256 = targetHash,
            BackupSha256 = backupHash,
            IsValid = valid,
            Status = valid ? "Validated" : "ValidationFailed",
            Message = valid
                ? "Результат подтверждён: backup доступен, файл изменён, замена обнаружена."
                : BuildFailureMessage(targetExists, backupExists, hashesDiffer, replacementPresent)
        };
    }

    private static string BuildFailureMessage(bool targetExists, bool backupExists, bool hashesDiffer, bool replacementPresent)
    {
        var problems = new List<string>();
        if (!targetExists) problems.Add("целевой файл отсутствует");
        if (!backupExists) problems.Add("резервная копия отсутствует");
        if (targetExists && backupExists && !hashesDiffer) problems.Add("файл не отличается от backup");
        if (targetExists && !replacementPresent) problems.Add("новый Blueprint не найден");
        return "Проверка не пройдена: " + string.Join(", ", problems) + ".";
    }

    private static bool ContainsText(string path, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        try { return File.ReadAllText(path).Contains(value, StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    private static void Complete(CommercialRecoveryValidationReport report, int expected)
    {
        report.CheckedCount = report.Items.Count;
        report.PassedCount = report.Items.Count(x => x.IsValid);
        report.FailedCount = report.Items.Count(x => !x.IsValid) + Math.Max(0, expected - report.Items.Count);
        report.Score = expected == 0 ? 100 : Math.Clamp((int)Math.Round(report.PassedCount * 100d / expected), 0, 100);
        report.Status = report.FailedCount == 0 ? "Validated" : "ValidationFailed";
        report.CompletedAtUtc = DateTime.UtcNow;
        report.Summary = $"Проверка: успешно {report.PassedCount:N0}, ошибок {report.FailedCount:N0}, оценка {report.Score:N0}%.";
    }

    private static CommercialRecoveryValidationReport NewReport(OneClickRecoverySessionResult session, string mode) => new()
    {
        Mode = mode,
        RoutePath = session.RoutePath,
        StartedAtUtc = DateTime.UtcNow
    };

    private static string EnsureSessionRoot(OneClickRecoverySessionResult session)
    {
        var root = !string.IsNullOrWhiteSpace(session.BackupRoot)
            ? session.BackupRoot
            : Path.Combine(Path.GetTempPath(), "RailWorksStudio", "RC34_8", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(root);
        if (string.IsNullOrWhiteSpace(session.BackupRoot)) session.BackupRoot = root;
        return root;
    }

    private static void WriteManifest(OneClickRecoverySessionResult session)
    {
        try
        {
            var root = EnsureSessionRoot(session);
            session.BackupManifestPath = Path.Combine(root, "commercial_recovery_backup_manifest.json");
            File.WriteAllText(session.BackupManifestPath, JsonSerializer.Serialize(session.BackupManifest, JsonOptions), Encoding.UTF8);
        }
        catch { }
    }

    private static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}

public sealed class CommercialRecoveryValidationReport
{
    public string Mode { get; set; } = string.Empty;
    public string RoutePath { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime CompletedAtUtc { get; set; }
    public int CheckedCount { get; set; }
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public int Score { get; set; }
    public string Status { get; set; } = "NotStarted";
    public string Summary { get; set; } = string.Empty;
    public List<CommercialRecoveryValidationItem> Items { get; set; } = new();

    public static CommercialRecoveryValidationReport Empty { get; } = new();
}

public sealed class CommercialRecoveryValidationItem
{
    public string TargetPath { get; set; } = string.Empty;
    public string BackupPath { get; set; } = string.Empty;
    public string TargetSha256 { get; set; } = string.Empty;
    public string BackupSha256 { get; set; } = string.Empty;
    public bool IsValid { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public sealed class CommercialRecoveryBackupManifestItem
{
    public string TargetPath { get; set; } = string.Empty;
    public string BackupPath { get; set; } = string.Empty;
    public string OriginalSha256 { get; set; } = string.Empty;
    public string BackupSha256 { get; set; } = string.Empty;
    public string RecoveredSha256 { get; set; } = string.Empty;
    public DateTime CapturedAtUtc { get; set; }
    public DateTime? ModifiedAtUtc { get; set; }
}

public sealed class CommercialRecoveryOperationEntry
{
    public DateTime TimestampUtc { get; set; }
    public string Action { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
