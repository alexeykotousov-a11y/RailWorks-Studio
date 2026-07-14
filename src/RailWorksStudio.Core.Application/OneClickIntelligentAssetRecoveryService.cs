using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC34.6: безопасный движок восстановления недостающих объектов в один клик.
/// Движок применяет только операторски подтверждаемые текстовые замены в файлах маршрута,
/// всегда создает резервную копию изменяемых файлов и пишет журнал с возможностью отката.
/// Бинарные .bin-файлы и слабые рекомендации отправляются на ручную проверку.
/// </summary>
public sealed class OneClickIntelligentAssetRecoveryService
{
    private readonly CommercialRecoveryValidationRollbackEngineService _validationRollback = new();
    private readonly RecoveryTransactionSafetyService _transactionSafety = new();
    public OneClickRecoverySessionResult RecoverSelected(AssetItem item, string routePath)
    {
        if (item is null) throw new ArgumentNullException(nameof(item));
        return Recover(new[] { item }, routePath);
    }

    public OneClickRecoverySessionResult Recover(IEnumerable<AssetItem> assets, string routePath)
    {
        var candidates = assets?.Where(x => x is not null).ToList() ?? new List<AssetItem>();
        var session = new OneClickRecoverySessionResult
        {
            RoutePath = routePath ?? string.Empty,
            StartedAtUtc = DateTime.UtcNow,
            RequestedCount = candidates.Count
        };

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            session.Status = "Маршрут не выбран";
            session.Summary = "Выберите папку маршрута перед запуском восстановления.";
            foreach (var item in candidates)
            {
                MarkSkipped(item, "Маршрут не выбран", "Невозможно применить восстановление без папки маршрута.");
                session.Items.Add(BuildItem(item, "Skipped", item.RecoveryMessage));
            }
            return session.Finish();
        }

        var backupRoot = Path.Combine(routePath, "_RailWorksStudioBackups", "RC34_8", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(backupRoot);
        session.BackupRoot = backupRoot;
        var transaction = _transactionSafety.Begin(session);

        foreach (var item in candidates)
        {
            var result = RecoverOne(item, routePath, backupRoot, session, _validationRollback, _transactionSafety, transaction);
            session.Items.Add(result);
        }

        ApplySummary(session);
        session.Finish();
        _validationRollback.ValidateRecovery(session);
        if (_transactionSafety.VerifyBackups(transaction, out var integrityMessage))
            session.TransactionIntegrityMessage = integrityMessage;
        else
        {
            session.TransactionIntegrityMessage = integrityMessage;
            session.FailedCount++;
            session.Status = "Нарушена целостность транзакции";
        }
        _transactionSafety.Complete(transaction, session);
        WriteJournal(session);
        return session;
    }

    public OneClickRecoverySessionResult Rollback(string journalPath)
    {
        var session = new OneClickRecoverySessionResult
        {
            StartedAtUtc = DateTime.UtcNow,
            JournalPath = journalPath ?? string.Empty,
            Status = "Откат"
        };

        if (string.IsNullOrWhiteSpace(journalPath) || !File.Exists(journalPath))
        {
            session.Summary = "Журнал восстановления не найден.";
            return session.Finish();
        }

        var stored = JsonSerializer.Deserialize<OneClickRecoverySessionResult>(File.ReadAllText(journalPath)) ?? new OneClickRecoverySessionResult();
        session.RoutePath = stored.RoutePath;
        session.BackupRoot = stored.BackupRoot;
        session.BackupManifest = stored.BackupManifest ?? new List<CommercialRecoveryBackupManifestItem>();
        session.BackupManifestPath = stored.BackupManifestPath;
        session.OperationLogPath = stored.OperationLogPath;
        foreach (var item in stored.Items.Where(x => x.Changed))
        {
            if (string.IsNullOrWhiteSpace(item.TargetPath) || string.IsNullOrWhiteSpace(item.BackupPath) || !File.Exists(item.BackupPath))
            {
                session.Items.Add(item with { Status = "RollbackFailed", Message = "Резервная копия или целевой путь недоступны." });
                continue;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(item.TargetPath) ?? stored.RoutePath);
                File.Copy(item.BackupPath, item.TargetPath, overwrite: true);
                session.Items.Add(item with { Status = "RolledBack", Message = "Файл восстановлен из резервной копии." });
            }
            catch (Exception ex)
            {
                session.Items.Add(item with { Status = "RollbackFailed", Message = ex.Message });
            }
        }

        ApplySummary(session);
        session.Finish();
        _validationRollback.ValidateRollback(session);
        WriteJournal(session, suffix: "rollback");
        return session;
    }

    private static OneClickRecoveryItemResult RecoverOne(AssetItem item, string routePath, string backupRoot, OneClickRecoverySessionResult session, CommercialRecoveryValidationRollbackEngineService validationRollback, RecoveryTransactionSafetyService transactionSafety, RecoveryTransactionState transaction)
    {
        if (string.IsNullOrWhiteSpace(item.ReplacementBlueprint))
        {
            MarkSkipped(item, "Нет кандидата", "Для объекта нет подобранной замены.");
            return BuildItem(item, "Skipped", item.RecoveryMessage);
        }

        if (item.ReplacementScore < 62)
        {
            MarkSkipped(item, "Требуется ручная проверка", "Оценка совпадения ниже безопасного порога 62/100.");
            return BuildItem(item, "ManualReview", item.RecoveryMessage);
        }

        var sourceFile = ResolveSourceFile(routePath, item.SourceFile);
        if (string.IsNullOrWhiteSpace(sourceFile) || !File.Exists(sourceFile))
        {
            MarkSkipped(item, "Файл-источник не найден", "Невозможно определить файл маршрута, где используется объект.");
            return BuildItem(item, "ManualReview", item.RecoveryMessage);
        }

        if (!LooksTextEditable(sourceFile))
        {
            MarkSkipped(item, "Нужна ручная проверка", "Файл похож на бинарный .bin или неподдерживаемый формат. Автозамена не применялась.");
            return BuildItem(item, "ManualReview", item.RecoveryMessage, sourceFile);
        }

        var originalBlueprint = string.IsNullOrWhiteSpace(item.Blueprint) ? item.Name : item.Blueprint;
        if (string.IsNullOrWhiteSpace(originalBlueprint))
        {
            MarkSkipped(item, "Нет исходного Blueprint", "В записи отсутствует исходный Blueprint для замены.");
            return BuildItem(item, "ManualReview", item.RecoveryMessage, sourceFile);
        }

        string text;
        try
        {
            text = File.ReadAllText(sourceFile);
        }
        catch (Exception ex)
        {
            MarkSkipped(item, "Ошибка чтения", ex.Message);
            return BuildItem(item, "Failed", item.RecoveryMessage, sourceFile);
        }

        var replacements = BuildReplacementPairs(item, originalBlueprint);
        var changed = false;
        var updated = text;
        foreach (var pair in replacements)
        {
            if (string.IsNullOrWhiteSpace(pair.From) || string.IsNullOrWhiteSpace(pair.To)) continue;
            if (updated.Contains(pair.From, StringComparison.OrdinalIgnoreCase))
            {
                updated = ReplaceOrdinalIgnoreCase(updated, pair.From, pair.To);
                changed = true;
            }
        }

        if (!changed)
        {
            MarkSkipped(item, "Совпадение не найдено", "В файле-источнике не найден текст исходного Blueprint/Provider/Product для безопасной замены.");
            return BuildItem(item, "ManualReview", item.RecoveryMessage, sourceFile);
        }

        try
        {
            var backupPath = BuildBackupPath(routePath, backupRoot, sourceFile);
            Directory.CreateDirectory(Path.GetDirectoryName(backupPath) ?? backupRoot);
            File.Copy(sourceFile, backupPath, overwrite: true);
            validationRollback.CapturePreChange(session, sourceFile, backupPath);
            transactionSafety.RegisterPrepared(transaction, sourceFile, backupPath);
            transactionSafety.AtomicWrite(transaction, sourceFile, updated);
            validationRollback.CapturePostChange(session, sourceFile);

            item.RecoveryStatus = "Восстановлено";
            item.RecoveryMessage = "Применена рекомендованная замена с резервной копией.";
            item.RecoveryJournalPath = backupRoot;
            item.RecoveryBackupPath = backupPath;
            item.RecoveredAtUtc = DateTime.UtcNow.ToString("u");
            item.RecoveryAction = "Восстановлено: " + item.ReplacementSummary + ". Резервная копия: " + backupPath;

            return BuildItem(item, "Applied", item.RecoveryMessage, sourceFile, backupPath, changed: true);
        }
        catch (Exception ex)
        {
            MarkSkipped(item, "Ошибка применения", ex.Message);
            return BuildItem(item, "Failed", item.RecoveryMessage, sourceFile);
        }
    }

    private static IEnumerable<(string From, string To)> BuildReplacementPairs(AssetItem item, string originalBlueprint)
    {
        yield return (originalBlueprint, item.ReplacementBlueprint);
        if (!string.IsNullOrWhiteSpace(item.Provider) && !string.IsNullOrWhiteSpace(item.ReplacementProvider))
        {
            yield return (item.Provider, item.ReplacementProvider);
        }
        if (!string.IsNullOrWhiteSpace(item.Product) && !string.IsNullOrWhiteSpace(item.ReplacementProduct))
        {
            yield return (item.Product, item.ReplacementProduct);
        }
    }

    private static bool LooksTextEditable(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".xml" or ".proxyxml" or ".txt" or ".csv") return true;
        if (ext == ".bin")
        {
            try
            {
                using var stream = File.OpenRead(path);
                var buffer = new byte[Math.Min(512, (int)stream.Length)];
                var read = stream.Read(buffer, 0, buffer.Length);
                return read > 0 && buffer.Take(read).All(b => b == 9 || b == 10 || b == 13 || b >= 32);
            }
            catch
            {
                return false;
            }
        }
        return false;
    }

    private static string ResolveSourceFile(string routePath, string sourceFile)
    {
        if (string.IsNullOrWhiteSpace(sourceFile)) return string.Empty;
        if (Path.IsPathRooted(sourceFile)) return sourceFile;
        return Path.Combine(routePath, sourceFile);
    }

    private static string BuildBackupPath(string routePath, string backupRoot, string sourceFile)
    {
        var relative = Path.GetRelativePath(routePath, sourceFile);
        if (relative.StartsWith("..", StringComparison.Ordinal)) relative = Path.GetFileName(sourceFile);
        return Path.Combine(backupRoot, relative);
    }

    private static void MarkSkipped(AssetItem item, string status, string message)
    {
        item.RecoveryStatus = status;
        item.RecoveryMessage = message;
        item.RecoveredAtUtc = string.Empty;
        item.RecoveryAction = status + ": " + message;
    }

    private static OneClickRecoveryItemResult BuildItem(AssetItem item, string status, string message, string targetPath = "", string backupPath = "", bool changed = false)
    {
        return new OneClickRecoveryItemResult(
            MissingProvider: item.Provider,
            MissingProduct: item.Product,
            MissingBlueprint: string.IsNullOrWhiteSpace(item.Blueprint) ? item.Name : item.Blueprint,
            ReplacementProvider: item.ReplacementProvider,
            ReplacementProduct: item.ReplacementProduct,
            ReplacementBlueprint: item.ReplacementBlueprint,
            Score: item.ReplacementScore,
            Status: status,
            Message: message,
            TargetPath: targetPath,
            BackupPath: backupPath,
            Changed: changed);
    }

    private static string ReplaceOrdinalIgnoreCase(string input, string search, string replacement)
    {
        var result = input;
        var index = result.IndexOf(search, StringComparison.OrdinalIgnoreCase);
        while (index >= 0)
        {
            result = result.Substring(0, index) + replacement + result.Substring(index + search.Length);
            index = result.IndexOf(search, index + replacement.Length, StringComparison.OrdinalIgnoreCase);
        }
        return result;
    }

    private static void WriteJournal(OneClickRecoverySessionResult session, string suffix = "journal")
    {
        var root = string.IsNullOrWhiteSpace(session.BackupRoot)
            ? Path.Combine(Path.GetTempPath(), "RailWorksStudio", "RC34_6")
            : session.BackupRoot;
        Directory.CreateDirectory(root);
        session.JournalPath = Path.Combine(root, "one_click_recovery_" + suffix + ".json");
        File.WriteAllText(session.JournalPath, JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void ApplySummary(OneClickRecoverySessionResult session)
    {
        session.AppliedCount = session.Items.Count(x => x.Status == "Applied");
        session.ManualReviewCount = session.Items.Count(x => x.Status == "ManualReview");
        session.SkippedCount = session.Items.Count(x => x.Status == "Skipped");
        session.FailedCount = session.Items.Count(x => x.Status == "Failed" || x.Status == "RollbackFailed");
        session.Status = session.FailedCount > 0
            ? "Завершено с ошибками"
            : session.AppliedCount > 0
                ? "Восстановление применено"
                : "Требуется ручная проверка";
        session.Summary = $"Восстановление: применено {session.AppliedCount:N0}, ручная проверка {session.ManualReviewCount:N0}, пропущено {session.SkippedCount:N0}, ошибок {session.FailedCount:N0}.";
    }
}

public sealed class OneClickRecoverySessionResult
{
    public string RoutePath { get; set; } = string.Empty;
    public string BackupRoot { get; set; } = string.Empty;
    public string JournalPath { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime FinishedAtUtc { get; set; }
    public int RequestedCount { get; set; }
    public int AppliedCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int SkippedCount { get; set; }
    public int FailedCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string OperationLogPath { get; set; } = string.Empty;
    public string BackupManifestPath { get; set; } = string.Empty;
    public string FinalReportPath { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public string TransactionStatePath { get; set; } = string.Empty;
    public string TransactionStatus { get; set; } = "NotStarted";
    public string TransactionIntegrityMessage { get; set; } = string.Empty;
    public CommercialRecoveryValidationReport ValidationReport { get; set; } = CommercialRecoveryValidationReport.Empty;
    public List<CommercialRecoveryBackupManifestItem> BackupManifest { get; set; } = new();
    public List<OneClickRecoveryItemResult> Items { get; set; } = new();

    public OneClickRecoverySessionResult Finish()
    {
        FinishedAtUtc = DateTime.UtcNow;
        return this;
    }
}

public sealed record OneClickRecoveryItemResult(
    string MissingProvider,
    string MissingProduct,
    string MissingBlueprint,
    string ReplacementProvider,
    string ReplacementProduct,
    string ReplacementBlueprint,
    int Score,
    string Status,
    string Message,
    string TargetPath,
    string BackupPath,
    bool Changed);
