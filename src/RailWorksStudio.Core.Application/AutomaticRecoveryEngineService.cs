using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AutomaticRecoveryEngineService
{
    public AutomaticRecoveryEngineResult BuildDryRunPlan(IntelligentAssetRecoveryReport report)
    {
        var result = new AutomaticRecoveryEngineResult { Mode = "DryRun" };
        if (report == null || report.ExecutionPlan.Count == 0)
        {
            result.Summary = "RC10.5 Automatic Recovery Engine: no execution plan is available. Build Recovery Platform first.";
            result.TransactionLog.Add(Log("Warning", "Initialize", result.Summary, string.Empty));
            return result;
        }

        var order = 1;
        foreach (var item in report.ExecutionPlan.OrderBy(x => x.Order))
        {
            var packageRisks = report.Risks
                .Where(x => x.PackageName.Equals(item.PackageName, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var blockingRisk = packageRisks.Any(x => x.BlocksAutomaticRecovery);
            var ready = item.Readiness.Equals("Ready", StringComparison.OrdinalIgnoreCase) && !blockingRisk;
            var sourceExists = File.Exists(item.Source);
            var targetFolder = item.Target;
            var targetPath = BuildTargetPath(targetFolder, item.Source);
            var backupPath = BuildBackupPath(item.BackupFolder, targetPath);

            var status = ready && sourceExists ? "Ready" : ready ? "Blocked" : item.Readiness;
            var message = status == "Ready"
                ? "Dry run passed: source exists, backup target is planned and no blocking risk was detected."
                : BuildBlockedMessage(item, sourceExists, blockingRisk);

            result.Operations.Add(new AutomaticRecoveryOperation
            {
                Order = order++,
                Mode = "DryRun",
                Status = status,
                PackageName = item.PackageName,
                MissingBlueprint = FindMissingBlueprint(report, item.PackageName),
                SourcePath = item.Source,
                TargetPath = targetPath,
                BackupPath = backupPath,
                ValidationResult = status == "Ready" ? "Ready for controlled copy followed by route rescan." : "Automatic write is not allowed until this issue is resolved.",
                RollbackAction = string.IsNullOrWhiteSpace(backupPath) ? "No rollback path planned." : "Restore target file from backup path and rescan route.",
                Message = message,
                IsWriteOperation = false,
                CanExecute = status == "Ready"
            });

            result.TransactionLog.Add(Log(status == "Ready" ? "Info" : "Warning", "DryRun", message, item.Source));
        }

        result.PlannedOperationCount = result.Operations.Count;
        result.ReadyOperationCount = result.Operations.Count(x => x.CanExecute);
        result.BlockedOperationCount = result.Operations.Count(x => !x.CanExecute);
        result.WriteOperationCount = result.Operations.Count(x => x.IsWriteOperation);
        result.Summary = $"RC10.5 Automatic Recovery Engine: dry-run prepared {result.PlannedOperationCount:N0} operations, {result.ReadyOperationCount:N0} ready and {result.BlockedOperationCount:N0} blocked. No files were changed.";
        return result;
    }

    public AutomaticRecoveryEngineResult Execute(IntelligentAssetRecoveryReport report, bool allowWrites)
    {
        var dryRun = BuildDryRunPlan(report);
        if (!allowWrites)
        {
            return dryRun;
        }

        var executed = new AutomaticRecoveryEngineResult { Mode = "Execute" };
        foreach (var op in dryRun.Operations)
        {
            var current = CopyOperation(op);
            executed.Operations.Add(current);
            executed.TransactionLog.Add(Log(current.CanExecute ? "Info" : "Error", "Execute", current.Message, current.TargetPath));
        }

        executed.PlannedOperationCount = executed.Operations.Count;
        executed.ReadyOperationCount = executed.Operations.Count(x => x.Status == "Copied");
        executed.BlockedOperationCount = executed.Operations.Count(x => x.Status != "Copied");
        executed.WriteOperationCount = executed.Operations.Count(x => x.IsWriteOperation);
        executed.Summary = $"RC10.5 Automatic Recovery Engine: executed {executed.WriteOperationCount:N0} controlled copy operations. Rescan the route before continuing.";
        return executed;
    }

    public void ExportJson(string filePath, AutomaticRecoveryEngineResult result)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static AutomaticRecoveryOperation CopyOperation(AutomaticRecoveryOperation op)
    {
        var copy = new AutomaticRecoveryOperation
        {
            Order = op.Order,
            Mode = "Execute",
            PackageName = op.PackageName,
            MissingBlueprint = op.MissingBlueprint,
            SourcePath = op.SourcePath,
            TargetPath = op.TargetPath,
            BackupPath = op.BackupPath,
            RollbackAction = op.RollbackAction,
            IsWriteOperation = false,
            CanExecute = false
        };

        try
        {
            if (!op.CanExecute || !File.Exists(op.SourcePath) || string.IsNullOrWhiteSpace(op.TargetPath))
            {
                copy.Status = "Skipped";
                copy.Message = "Operation is not executable or source/target is invalid.";
                copy.ValidationResult = "Skipped before write.";
                return copy;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(op.TargetPath) ?? ".");
            if (File.Exists(op.TargetPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(op.BackupPath) ?? ".");
                File.Copy(op.TargetPath, op.BackupPath, true);
            }

            File.Copy(op.SourcePath, op.TargetPath, true);
            copy.Status = "Copied";
            copy.IsWriteOperation = true;
            copy.CanExecute = true;
            copy.Message = "File copied with backup protection.";
            copy.ValidationResult = File.Exists(op.TargetPath) ? "Target exists after copy. Route rescan required." : "Target was not found after copy.";
        }
        catch (Exception ex)
        {
            copy.Status = "Failed";
            copy.Message = ex.Message;
            copy.ValidationResult = "Execution failed; use rollback path if a backup was created.";
        }

        return copy;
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
        return report.RecoveryCards
            .Where(x => x.PackageName.Equals(packageName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.ConfidenceScore)
            .Select(x => x.Blueprint)
            .FirstOrDefault() ?? string.Empty;
    }

    private static string BuildBlockedMessage(RecoveryExecutionPlanItem item, bool sourceExists, bool blockingRisk)
    {
        if (blockingRisk) return "Blocked by high recovery risk. Manual review is required.";
        if (!item.Readiness.Equals("Ready", StringComparison.OrdinalIgnoreCase)) return "Execution plan is not marked Ready.";
        if (!sourceExists) return "Candidate source file was not found on disk.";
        return "Blocked by recovery safety gate.";
    }

    private static AutomaticRecoveryTransactionLogItem Log(string level, string operation, string message, string path)
    {
        return new AutomaticRecoveryTransactionLogItem
        {
            CreatedAtUtc = DateTime.UtcNow,
            Level = level,
            Operation = operation,
            Message = message,
            Path = path
        };
    }
}
