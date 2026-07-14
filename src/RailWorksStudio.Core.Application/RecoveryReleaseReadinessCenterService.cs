using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryReleaseReadinessCenterService
{
    public RecoveryReleaseReadinessSummary Build(RecoveryQualityGateAuditSummary qualityGate, RecoveryClientReportSummary clientReport, RecoveryPresetProfileSummary presets, RecoveryWorkflowAutomationSummary automation, RecoveryCommandCenterSummary commandCenter, CommercialRecoveryWorkspaceSummary workspace, IntelligentAssetRecoveryReport recoveryReport)
    {
        qualityGate ??= RecoveryQualityGateAuditSummary.Empty;
        clientReport ??= RecoveryClientReportSummary.Empty;
        presets ??= RecoveryPresetProfileSummary.Empty;
        automation ??= RecoveryWorkflowAutomationSummary.Empty;
        commandCenter ??= RecoveryCommandCenterSummary.Empty;
        workspace ??= CommercialRecoveryWorkspaceSummary.Empty;
        recoveryReport ??= IntelligentAssetRecoveryReport.Empty;

        var summary = new RecoveryReleaseReadinessSummary();

        AddArea(summary, "Recovery engine", recoveryReport.BlockedByRiskCount > 0 ? "Blocked" : recoveryReport.MissingCount > 0 ? "Ready" : "Review", recoveryReport.OverallConfidence, $"Missing assets {recoveryReport.MissingCount:N0}, confidence {recoveryReport.OverallConfidence:N0}%.", recoveryReport.BlockedByRiskCount > 0 ? "Resolve blocked recovery risks before release." : "Keep dry-run validation as the default commercial path.");
        AddArea(summary, "Commercial workspace", workspace.BlockedProblemCardCount > 0 ? "Blocked" : workspace.WorkspaceScore >= 75 ? "Ready" : "Review", workspace.WorkspaceScore, workspace.Summary, "Use the workspace as the main user-facing recovery screen.");
        AddArea(summary, "Automation workflow", automation.BlockedWorkflowCount > 0 ? "Blocked" : automation.AutomationScore >= 75 ? "Ready" : "Review", automation.AutomationScore, automation.Summary, "Keep recovery automation gated by readiness checks.");
        AddArea(summary, "Command center", commandCenter.BlockedCommandCount > 0 ? "Blocked" : commandCenter.CommandScore >= 75 ? "Ready" : "Review", commandCenter.CommandScore, commandCenter.Summary, "Use quick actions only after command center is Ready.");
        AddArea(summary, "Client reporting", clientReport.ReportScore >= 80 ? "Ready" : clientReport.ReportScore >= 60 ? "Review" : "Blocked", clientReport.ReportScore, clientReport.Summary, "Export client TXT and technical JSON before packaging.");
        AddArea(summary, "Quality gate", qualityGate.BlockedGateCount > 0 ? "Blocked" : qualityGate.QualityScore >= 80 ? "Ready" : "Review", qualityGate.QualityScore, qualityGate.Summary, "Close RC11 only after quality gate is Ready or documented as Review.");
        AddArea(summary, "Preset profile", string.IsNullOrWhiteSpace(presets.SelectedPresetName) ? "Review" : "Ready", presets.ProfileScore, string.IsNullOrWhiteSpace(presets.SelectedPresetName) ? "No recovery preset is selected." : $"Selected preset: {presets.SelectedPresetName}.", "Ship with Safe Diagnostic as default profile for new users.");

        AddMilestone(summary, "RC11 commercial UX baseline", summary.BlockedAreaCount > 0 ? "Blocked" : "Ready", "Product", "Commercial recovery workflow is visible in one workspace.");
        AddMilestone(summary, "Support-ready reporting", clientReport.ClientSummaryCount > 0 ? "Ready" : "Review", "Support", "Client report and technical exports can be generated.");
        AddMilestone(summary, "Safe recovery defaults", recoveryReport.BlockedByRiskCount > 0 ? "Blocked" : "Ready", "Engineering", "Dry-run, rollback and integrity checks are part of the release path.");
        AddMilestone(summary, "RC11 release freeze", summary.BlockedAreaCount > 0 ? "Blocked" : "Ready", "Product", "RC11 commercial recovery workspace can be closed as a stable branch.");
        AddMilestone(summary, "RC12 AI Recovery handoff", summary.BlockedAreaCount > 0 ? "Review" : "Ready", "Product", "Next stage can focus on AI package/source recognition instead of UI stabilization.");

        AddPackageItem(summary, "Recovery workspace state", "JSON", workspace.WorkspaceScore >= 70 ? "Ready" : "Review", "Snapshot of the commercial recovery screen.");
        AddPackageItem(summary, "Client recovery summary", "TXT/JSON", clientReport.ClientSummaryCount > 0 ? "Ready" : "Review", "Customer-facing result explanation.");
        AddPackageItem(summary, "Quality gate audit", "JSON", qualityGate.GateCount > 0 ? "Ready" : "Review", "Internal release checklist.");
        AddPackageItem(summary, "Release readiness center", "JSON", "Ready", "Final RC11.9 readiness artifact.");
        AddPackageItem(summary, "RC12 handoff notes", "TXT", summary.BlockedAreaCount > 0 ? "Review" : "Ready", "Engineering notes for starting AI Recovery Platform.");

        Finish(summary);
        return summary;
    }

    public void ExportJson(string filePath, RecoveryReleaseReadinessSummary summary)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddArea(RecoveryReleaseReadinessSummary summary, string area, string status, int score, string evidence, string nextAction)
    {
        summary.Areas.Add(new RecoveryReleaseReadinessArea { Order = summary.Areas.Count + 1, Area = area, Status = NormalizeStatus(status), Score = Math.Clamp(score, 0, 100), Evidence = evidence, NextAction = nextAction });
    }

    private static void AddMilestone(RecoveryReleaseReadinessSummary summary, string milestone, string status, string owner, string result)
    {
        summary.Milestones.Add(new RecoveryReleaseReadinessMilestone { Order = summary.Milestones.Count + 1, Milestone = milestone, Status = NormalizeStatus(status), Owner = owner, Result = result });
    }

    private static void AddPackageItem(RecoveryReleaseReadinessSummary summary, string item, string type, string status, string purpose)
    {
        summary.PackageItems.Add(new RecoveryReleasePackageItem { Order = summary.PackageItems.Count + 1, Item = item, Type = type, Status = NormalizeStatus(status), Purpose = purpose });
    }

    private static string NormalizeStatus(string status)
    {
        if (string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase)) return "Ready";
        if (string.Equals(status, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        return "Review";
    }

    private static void Finish(RecoveryReleaseReadinessSummary summary)
    {
        summary.AreaCount = summary.Areas.Count;
        summary.ReadyAreaCount = summary.Areas.Count(x => x.Status == "Ready");
        summary.ReviewAreaCount = summary.Areas.Count(x => x.Status == "Review");
        summary.BlockedAreaCount = summary.Areas.Count(x => x.Status == "Blocked");
        summary.MilestoneCount = summary.Milestones.Count;
        summary.PackageItemCount = summary.PackageItems.Count;
        var average = summary.Areas.Count == 0 ? 0 : (int)Math.Round(summary.Areas.Average(x => x.Score));
        summary.ReadinessScore = Math.Max(0, average - summary.BlockedAreaCount * 12 - summary.ReviewAreaCount * 4);
        summary.ReadinessStatus = summary.BlockedAreaCount > 0 ? "Blocked" : summary.ReviewAreaCount > 0 ? "Needs Review" : "Ready";
        summary.PrimaryReleaseAction = summary.ReadinessStatus == "Blocked" ? "Resolve blocked release areas before RC11 freeze." : summary.ReadinessStatus == "Needs Review" ? "Review open release areas, export freeze report, then decide RC12 handoff." : "Freeze RC11, export handoff artifacts and begin RC12 AI Recovery.";
        summary.Summary = $"RC11.9 Release Freeze & Handoff: {summary.ReadinessStatus}. Score {summary.ReadinessScore:N0}%. Areas ready {summary.ReadyAreaCount:N0}, review {summary.ReviewAreaCount:N0}, blocked {summary.BlockedAreaCount:N0}.";
    }
}
