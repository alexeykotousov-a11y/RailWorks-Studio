using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryWorkflowAutomationService
{
    public RecoveryWorkflowAutomationSummary Build(RecoveryCommandCenterSummary commandCenter, CommercialUxOverviewSummary ux, GuidedRecoveryAssistantSummary assistant, IntelligentAssetRecoveryReport report)
    {
        commandCenter ??= RecoveryCommandCenterSummary.Empty;
        ux ??= CommercialUxOverviewSummary.Empty;
        assistant ??= GuidedRecoveryAssistantSummary.Empty;
        report ??= IntelligentAssetRecoveryReport.Empty;

        var summary = new RecoveryWorkflowAutomationSummary();

        AddWorkflow(summary, "Refresh recovery state", "Route/assets selected or session loaded", commandCenter.CommandCount > 0 ? "Ready" : "Review", "Dry Run", "Updated RC10/RC11 recovery state", "Run full recovery build before execution.");
        AddWorkflow(summary, "Resolve decisions", "Medium-confidence cards exist", assistant.ManualReviewCount > 0 ? "Review" : "Ready", "Manual Approval", $"{assistant.ManualReviewCount:N0} decisions tracked", assistant.ManualReviewCount > 0 ? "Confirm or exclude uncertain candidates." : "No manual decision is currently blocking automation.");
        AddWorkflow(summary, "Validate safe execution", "User starts automatic recovery", report.IntegrityReport.BlockedChecks > 0 || report.RollbackReport.BlockedRollbackCount > 0 ? "Blocked" : "Ready", "Dry Run + Rollback", "Integrity and rollback checks completed", "Keep write actions disabled until all gates pass.");
        AddWorkflow(summary, "Prepare user report", "Before applying recovery", ux.OverviewScore > 0 ? "Ready" : "Review", "Read Only", "Customer-facing overview and command report", "Export RC11 overview/report for review.");
        AddWorkflow(summary, "Queue one-click recovery", "All gates passed", commandCenter.BlockedCommandCount == 0 && commandCenter.ReviewCommandCount == 0 && report.ReadyToRecoverCount > 0 ? "Ready" : commandCenter.BlockedCommandCount > 0 ? "Blocked" : "Review", "Safe Execution", $"{report.ReadyToRecoverCount:N0} ready items", "Execute only ready items and keep rollback points active.");

        AddGate(summary, "Command center gate", commandCenter.BlockedCommandCount == 0 ? (commandCenter.ReviewCommandCount == 0 ? "Passed" : "Review") : "Failed", commandCenter.CommandScore, commandCenter.Summary, commandCenter.PrimaryCommand);
        AddGate(summary, "Integrity gate", report.IntegrityReport.BlockedChecks == 0 ? "Passed" : "Failed", report.IntegrityReport.IntegrityScore, $"Blocked checks: {report.IntegrityReport.BlockedChecks:N0}, warnings: {report.IntegrityReport.WarningChecks:N0}.", "Resolve blocked integrity checks before write operations.");
        AddGate(summary, "Rollback gate", report.RollbackReport.BlockedRollbackCount == 0 ? "Passed" : "Failed", report.RollbackReport.RollbackReadinessScore, $"Rollback points: {report.RollbackReport.RollbackPointCount:N0}, blocked: {report.RollbackReport.BlockedRollbackCount:N0}.", "Create valid backup/rollback paths.");
        AddGate(summary, "Decision gate", assistant.ManualReviewCount == 0 ? "Passed" : "Review", Math.Max(0, 100 - assistant.ManualReviewCount * 10), $"Manual decisions: {assistant.ManualReviewCount:N0}.", "Review medium-confidence recovery choices.");
        AddGate(summary, "Ready item gate", report.ReadyToRecoverCount > 0 ? "Passed" : "Review", report.ReadyToRecoverCount > 0 ? 100 : 50, $"Ready items: {report.ReadyToRecoverCount:N0}.", "Build recovery plan and candidate matches.");

        AddQueue(summary, "Export current recovery session", "High", "User", summary.FailedGateCount > 0 ? "Review" : "Ready", "Preserves recovery state before automation.");
        AddQueue(summary, "Approve review candidates", assistant.ManualReviewCount > 0 ? "High" : "Normal", "User", assistant.ManualReviewCount > 0 ? "Review" : "Ready", "Avoids copying wrong candidates.");
        AddQueue(summary, "Run dry-run automation", "High", "Application", summary.FailedGateCount == 0 ? "Ready" : "Blocked", "Confirms operations without changing files.");
        AddQueue(summary, "Execute ready operations", "Critical", "Application", summary.FailedGateCount == 0 && summary.ReviewWorkflowCount == 0 ? "Ready" : summary.FailedGateCount > 0 ? "Blocked" : "Review", "Only ready operations can move to write mode.");
        AddQueue(summary, "Export automation audit", "Normal", "User", "Ready", "Creates support/audit trail for the recovery workflow.");

        Finish(summary);
        return summary;
    }

    public void ExportJson(string filePath, RecoveryWorkflowAutomationSummary summary)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddWorkflow(RecoveryWorkflowAutomationSummary summary, string workflow, string trigger, string status, string safetyMode, string output, string nextStep)
    {
        summary.Workflows.Add(new RecoveryWorkflowAutomationItem
        {
            Order = summary.Workflows.Count + 1,
            Workflow = workflow,
            Trigger = trigger,
            Status = SafeStatus(status),
            SafetyMode = safetyMode,
            ExpectedOutput = output,
            NextStep = nextStep
        });
    }

    private static void AddGate(RecoveryWorkflowAutomationSummary summary, string gate, string result, int score, string evidence, string action)
    {
        summary.Gates.Add(new RecoveryWorkflowGate
        {
            Order = summary.Gates.Count + 1,
            Gate = gate,
            Result = SafeGate(result),
            Score = Math.Clamp(score, 0, 100),
            Evidence = evidence,
            RequiredAction = action
        });
    }

    private static void AddQueue(RecoveryWorkflowAutomationSummary summary, string action, string priority, string owner, string status, string reason)
    {
        summary.Queue.Add(new RecoveryWorkflowQueueItem
        {
            Order = summary.Queue.Count + 1,
            QueueAction = action,
            Priority = priority,
            Owner = owner,
            Status = SafeStatus(status),
            Reason = reason
        });
    }

    private static string SafeStatus(string status)
    {
        if (string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Passed", StringComparison.OrdinalIgnoreCase)) return "Ready";
        if (string.Equals(status, "Blocked", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        return "Review";
    }

    private static string SafeGate(string result)
    {
        if (string.Equals(result, "Passed", StringComparison.OrdinalIgnoreCase) || string.Equals(result, "Ready", StringComparison.OrdinalIgnoreCase)) return "Passed";
        if (string.Equals(result, "Failed", StringComparison.OrdinalIgnoreCase) || string.Equals(result, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Failed";
        return "Review";
    }

    private static void Finish(RecoveryWorkflowAutomationSummary summary)
    {
        summary.WorkflowCount = summary.Workflows.Count;
        summary.ReadyWorkflowCount = summary.Workflows.Count(x => x.Status == "Ready");
        summary.ReviewWorkflowCount = summary.Workflows.Count(x => x.Status == "Review");
        summary.BlockedWorkflowCount = summary.Workflows.Count(x => x.Status == "Blocked");
        summary.GateCount = summary.Gates.Count;
        summary.PassedGateCount = summary.Gates.Count(x => x.Result == "Passed");
        summary.FailedGateCount = summary.Gates.Count(x => x.Result == "Failed");
        summary.QueueItemCount = summary.Queue.Count;
        summary.AutomationScore = Math.Max(0, 100 - summary.BlockedWorkflowCount * 20 - summary.ReviewWorkflowCount * 8 - summary.FailedGateCount * 12);
        summary.AutomationStatus = summary.FailedGateCount > 0 || summary.BlockedWorkflowCount > 0 ? "Blocked" : summary.ReviewWorkflowCount > 0 ? "Needs Review" : "Ready";
        summary.PrimaryAutomationAction = summary.AutomationStatus == "Ready" ? "Run dry-run automation, then execute ready recovery operations." : summary.AutomationStatus == "Needs Review" ? "Resolve review gates before enabling write-mode recovery." : "Resolve blocked gates before automatic recovery.";
        summary.Summary = $"RC11.4 Recovery Workflow Automation: {summary.AutomationStatus}. Score {summary.AutomationScore:N0}%, workflows {summary.WorkflowCount:N0}, gates {summary.GateCount:N0}, queue items {summary.QueueItemCount:N0}.";
    }
}
