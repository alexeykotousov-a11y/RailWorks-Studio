using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>RC37.4: durable transaction journal, atomic file replacement and crash recovery.</summary>
public sealed class RecoveryTransactionSafetyService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public RecoveryTransactionState Begin(OneClickRecoverySessionResult session)
    {
        var state = new RecoveryTransactionState
        {
            TransactionId = Guid.NewGuid().ToString("N"),
            RoutePath = session.RoutePath,
            BackupRoot = session.BackupRoot,
            StartedAtUtc = DateTime.UtcNow,
            Status = "Active"
        };
        state.StatePath = Path.Combine(session.BackupRoot, "recovery_transaction_state.json");
        session.TransactionId = state.TransactionId;
        session.TransactionStatePath = state.StatePath;
        session.TransactionStatus = state.Status;
        Save(state);
        return state;
    }

    public void RegisterPrepared(RecoveryTransactionState state, string targetPath, string backupPath)
    {
        state.Entries.Add(new RecoveryTransactionEntry
        {
            TargetPath = targetPath,
            BackupPath = backupPath,
            OriginalSha256 = File.Exists(backupPath) ? Hash(backupPath) : string.Empty,
            Status = "Prepared",
            UpdatedAtUtc = DateTime.UtcNow
        });
        Save(state);
    }

    public void AtomicWrite(RecoveryTransactionState state, string targetPath, string content)
    {
        var entry = state.Entries.Last(x => string.Equals(x.TargetPath, targetPath, StringComparison.OrdinalIgnoreCase));
        var tempPath = targetPath + ".rws-tmp-" + state.TransactionId;
        entry.TempPath = tempPath;
        Save(state);
        File.WriteAllText(tempPath, content, new UTF8Encoding(false));
        using (var stream = new FileStream(tempPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) stream.Flush(true);
        File.Move(tempPath, targetPath, true);
        entry.ResultSha256 = Hash(targetPath);
        entry.Status = "Committed";
        entry.UpdatedAtUtc = DateTime.UtcNow;
        Save(state);
    }

    public bool VerifyBackups(RecoveryTransactionState state, out string message)
    {
        foreach (var entry in state.Entries)
        {
            if (!File.Exists(entry.BackupPath)) { message = "Резервная копия отсутствует: " + entry.BackupPath; return false; }
            if (!string.Equals(Hash(entry.BackupPath), entry.OriginalSha256, StringComparison.OrdinalIgnoreCase))
            { message = "Контрольная сумма резервной копии не совпадает: " + entry.BackupPath; return false; }
        }
        message = "Целостность резервных копий подтверждена.";
        return true;
    }

    public void Complete(RecoveryTransactionState state, OneClickRecoverySessionResult session)
    {
        state.CompletedAtUtc = DateTime.UtcNow;
        state.Status = session.FailedCount == 0 ? "Committed" : "CommittedWithErrors";
        session.TransactionStatus = state.Status;
        Save(state);
    }

    public void Fail(RecoveryTransactionState state, OneClickRecoverySessionResult session, string error)
    {
        state.Status = "Interrupted";
        state.LastError = error;
        state.CompletedAtUtc = DateTime.UtcNow;
        session.TransactionStatus = state.Status;
        Save(state);
    }

    public RecoveryTransactionRecoveryResult RecoverInterrupted(string statePath)
    {
        if (!File.Exists(statePath)) return new(false, "Журнал транзакции не найден.", 0);
        var state = JsonSerializer.Deserialize<RecoveryTransactionState>(File.ReadAllText(statePath)) ?? new();
        if (state.Status is "Committed" or "RolledBack") return new(true, "Транзакция уже завершена.", 0);
        var restored = 0;
        foreach (var entry in state.Entries.Where(x => x.Status == "Committed" || File.Exists(x.TempPath)))
        {
            if (File.Exists(entry.TempPath)) File.Delete(entry.TempPath);
            if (!File.Exists(entry.BackupPath)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(entry.TargetPath) ?? state.RoutePath);
            File.Copy(entry.BackupPath, entry.TargetPath, true);
            entry.Status = "RolledBack";
            entry.UpdatedAtUtc = DateTime.UtcNow;
            restored++;
        }
        state.Status = "RolledBack";
        state.CompletedAtUtc = DateTime.UtcNow;
        Save(state);
        return new(true, $"Аварийное восстановление завершено. Восстановлено файлов: {restored}.", restored);
    }

    private static void Save(RecoveryTransactionState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(state.StatePath) ?? ".");
        var temp = state.StatePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(state, JsonOptions), new UTF8Encoding(false));
        File.Move(temp, state.StatePath, true);
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}

public sealed class RecoveryTransactionState
{
    public string TransactionId { get; set; } = string.Empty;
    public string StatePath { get; set; } = string.Empty;
    public string RoutePath { get; set; } = string.Empty;
    public string BackupRoot { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string Status { get; set; } = "NotStarted";
    public string LastError { get; set; } = string.Empty;
    public List<RecoveryTransactionEntry> Entries { get; set; } = new();
}

public sealed class RecoveryTransactionEntry
{
    public string TargetPath { get; set; } = string.Empty;
    public string BackupPath { get; set; } = string.Empty;
    public string TempPath { get; set; } = string.Empty;
    public string OriginalSha256 { get; set; } = string.Empty;
    public string ResultSha256 { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed record RecoveryTransactionRecoveryResult(bool Success, string Message, int RestoredCount);
