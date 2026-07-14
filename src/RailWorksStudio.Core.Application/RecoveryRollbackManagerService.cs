using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryRollbackManagerService
{
    public RecoveryRollbackReport BuildRollbackPlan(IntelligentAssetRecoveryReport report)
    {
        var result = new RecoveryRollbackReport { Mode = "Plan" };
        if (report == null || report.ExecutionPlan.Count == 0)
        {
            result.Status = "Review";
            result.Summary = "RC10.8 Rollback Manager: no execution plan is available. Build the recovery platform first.";
            result.AuditLog.Add(Log("Warning", "RollbackPlan", result.Summary, string.Empty));
            return result;
        }

        var operations = report.AutomaticRecovery?.Operations ?? new List<AutomaticRecoveryOperation>();
        var order = 1;
        foreach (var item in report.ExecutionPlan.OrderBy(x => x.Order))
        {
            var op = operations.FirstOrDefault(x => x.PackageName.Equals(item.PackageName, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(x.TargetPath));
            var targetPath = op?.TargetPath ?? BuildTargetPath(item.Target, item.Source);
            var backupPath = op?.BackupPath ?? BuildBackupPath(item.BackupFolder, targetPath);
            var backupExists = !string.IsNullOrWhiteSpace(backupPath) && File.Exists(backupPath);
            var targetExists = !string.IsNullOrWhiteSpace(targetPath) && File.Exists(targetPath);
            var sourceReady = !string.IsNullOrWhiteSpace(item.Source) && File.Exists(item.Source);
            var canRollback = backupExists && targetExists;
            var status = canRollback ? "Available" : backupExists ? "Review" : sourceReady ? "Planned" : "Blocked";

            var point = new RecoveryRollbackPoint
            {
                Order = order++,
                Status = status,
                PackageName = item.PackageName,
                MissingBlueprint = FindMissingBlueprint(report, item.PackageName),
                TargetPath = targetPath,
                BackupPath = backupPath,
                BackupExists = backupExists,
                TargetExists = targetExists,
                CanRollback = canRollback,
                Verification = BuildVerification(status, backupExists, targetExists, sourceReady),
                RecommendedAction = BuildRecommendation(status)
            };
            result.RollbackPoints.Add(point);
            AddActions(result.Actions, point);
            result.AuditLog.Add(Log(status == "Blocked" ? "Warning" : "Info", "RollbackPoint", point.Verification, backupPath));
        }

        result.RollbackPointCount = result.RollbackPoints.Count;
        result.AvailableRollbackCount = result.RollbackPoints.Count(x => x.Status == "Available");
        result.PlannedRollbackCount = result.RollbackPoints.Count(x => x.Status == "Planned" || x.Status == "Review");
        result.BlockedRollbackCount = result.RollbackPoints.Count(x => x.Status == "Blocked");
        result.RollbackReadinessScore = result.RollbackPointCount == 0 ? 0 : Math.Max(0, Math.Min(100, (int)Math.Round((result.AvailableRollbackCount * 100.0 + result.PlannedRollbackCount * 55.0) / result.RollbackPointCount)));
        result.Status = result.BlockedRollbackCount > 0 ? "Review" : result.AvailableRollbackCount > 0 ? "Ready" : "Planned";
        result.Summary = $"RC10.8 Rollback Manager: {result.Status}. Points {result.RollbackPointCount:N0}, available {result.AvailableRollbackCount:N0}, planned/review {result.PlannedRollbackCount:N0}, blocked {result.BlockedRollbackCount:N0}. Readiness {result.RollbackReadinessScore:N0}%.";
        return result;
    }

    public RecoveryRollbackReport ExecuteRollback(RecoveryRollbackReport plan, bool allowWrites)
    {
        if (!allowWrites)
        {
            return plan;
        }

        var result = new RecoveryRollbackReport { Mode = "Execute" };
        foreach (var point in plan.RollbackPoints.OrderBy(x => x.Order))
        {
            var copy = point;
            if (!point.CanRollback)
            {
                copy.Status = "Skipped";
                copy.Verification = "Rollback was skipped because backup or target path is not available.";
                result.RollbackPoints.Add(copy);
                result.AuditLog.Add(Log("Warning", "RollbackSkipped", copy.Verification, point.TargetPath));
                continue;
            }

            try
            {
                File.Copy(point.BackupPath, point.TargetPath, true);
                copy.Status = File.Exists(point.TargetPath) ? "Restored" : "Failed";
                copy.Verification = copy.Status == "Restored" ? "Backup was restored to target path. Route rescan is required." : "Target path was not found after restore.";
                result.RollbackPoints.Add(copy);
                result.AuditLog.Add(Log(copy.Status == "Restored" ? "Info" : "Error", "RollbackRestore", copy.Verification, point.TargetPath));
            }
            catch (Exception ex)
            {
                copy.Status = "Failed";
                copy.Verification = ex.Message;
                result.RollbackPoints.Add(copy);
                result.AuditLog.Add(Log("Error", "RollbackRestore", ex.Message, point.TargetPath));
            }
        }

        result.Actions = plan.Actions;
        result.RollbackPointCount = result.RollbackPoints.Count;
        result.AvailableRollbackCount = result.RollbackPoints.Count(x => x.Status == "Restored");
        result.BlockedRollbackCount = result.RollbackPoints.Count(x => x.Status == "Failed" || x.Status == "Skipped");
        result.PlannedRollbackCount = 0;
        result.RollbackReadinessScore = result.RollbackPointCount == 0 ? 0 : (int)Math.Round(result.AvailableRollbackCount * 100.0 / result.RollbackPointCount);
        result.Status = result.BlockedRollbackCount == 0 ? "Restored" : "Review";
        result.Summary = $"RC10.8 Rollback Manager: executed rollback for {result.AvailableRollbackCount:N0} of {result.RollbackPointCount:N0} points. Rescan the route before continuing.";
        return result;
    }

    public void ExportJson(string filePath, RecoveryRollbackReport report)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddActions(List<RecoveryRollbackActionItem> actions, RecoveryRollbackPoint point)
    {
        actions.Add(new RecoveryRollbackActionItem { Step = actions.Count + 1, PackageName = point.PackageName, Action = "Verify backup", Path = point.BackupPath, Safety = point.BackupExists ? "OK" : "Review", Details = "Confirm that the backup file exists before any restore operation." });
        actions.Add(new RecoveryRollbackActionItem { Step = actions.Count + 1, PackageName = point.PackageName, Action = "Restore target", Path = point.TargetPath, Safety = point.CanRollback ? "Safe" : "Blocked", Details = point.CanRollback ? "Restore backup over target and rescan route." : "Manual review required before restore." });
    }

    private static string BuildTargetPath(string targetFolder, string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(targetFolder) || string.IsNullOrWhiteSpace(sourcePath)) return string.Empty;
        return Path.Combine(targetFolder, Path.GetFileName(sourcePath));
    }

    private static string BuildBackupPath(string backupFolder, string targetPath)
    {
        if (string.IsNullOrWhiteSpace(backupFolder) || string.IsNullOrWhiteSpace(targetPath)) return string.Empty;
        return Path.Combine(backupFolder, Path.GetFileName(targetPath));
    }

    private static string FindMissingBlueprint(IntelligentAssetRecoveryReport report, string packageName)
    {
        return report.RecoveryCards.Where(x => x.PackageName.Equals(packageName, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.ConfidenceScore).Select(x => x.Blueprint).FirstOrDefault() ?? string.Empty;
    }

    private static string BuildVerification(string status, bool backupExists, bool targetExists, bool sourceReady)
    {
        return status switch
        {
            "Available" => "Backup and target exist. Rollback can be executed safely after user confirmation.",
            "Review" => backupExists ? "Backup exists but target is missing. Manual review is required." : "Rollback point requires manual review.",
            "Planned" => "Rollback path is planned. Backup will become available after controlled recovery execution.",
            _ => sourceReady ? "Rollback is blocked by missing backup information." : "Rollback is blocked because source candidate is not available."
        };
    }

    private static string BuildRecommendation(string status)
    {
        return status switch
        {
            "Available" => "Keep rollback point and rescan route after restore if rollback is used.",
            "Review" => "Check target/backup paths manually before restore.",
            "Planned" => "Run automatic recovery only with backup enabled; then refresh rollback report.",
            _ => "Resolve candidate path and backup plan before any write operation."
        };
    }

    private static AutomaticRecoveryTransactionLogItem Log(string level, string operation, string message, string path)
    {
        return new AutomaticRecoveryTransactionLogItem { CreatedAtUtc = DateTime.UtcNow, Level = level, Operation = operation, Message = message, Path = path };
    }
}
