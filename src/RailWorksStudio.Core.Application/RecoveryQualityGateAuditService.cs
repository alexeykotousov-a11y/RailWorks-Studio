using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryQualityGateAuditService
{
    public RecoveryQualityGateAuditSummary Build(RecoveryClientReportSummary clientReport, RecoveryPresetProfileSummary presets, RecoveryWorkflowAutomationSummary automation, RecoveryCommandCenterSummary commandCenter, CommercialUxOverviewSummary uxOverview, IntelligentAssetRecoveryReport recoveryReport)
    {
        clientReport ??= RecoveryClientReportSummary.Empty;
        presets ??= RecoveryPresetProfileSummary.Empty;
        automation ??= RecoveryWorkflowAutomationSummary.Empty;
        commandCenter ??= RecoveryCommandCenterSummary.Empty;
        uxOverview ??= CommercialUxOverviewSummary.Empty;
        recoveryReport ??= IntelligentAssetRecoveryReport.Empty;

        var summary = new RecoveryQualityGateAuditSummary();
        var blocked = recoveryReport.BlockedByRiskCount + automation.BlockedWorkflowCount + commandCenter.BlockedCommandCount + uxOverview.BlockedActionCount;
        var review = recoveryReport.MediumConfidenceCount + recoveryReport.LowConfidenceCount + automation.ReviewWorkflowCount + commandCenter.ReviewCommandCount + uxOverview.ReviewActionCount;
        var ready = recoveryReport.ReadyToRecoverCount + automation.ReadyWorkflowCount + commandCenter.ReadyCommandCount;

        AddGate(summary, "Recovery data", recoveryReport.MissingCount > 0 || recoveryReport.RecoveryCards.Count > 0 ? "Ready" : "Review", recoveryReport.MissingCount > 0 ? "Recovery report contains missing asset data." : "No missing assets are available in the current recovery report.", "Run route scan and rebuild recovery if this is unexpected.");
        AddGate(summary, "Safety blocks", blocked > 0 ? "Blocked" : "Ready", blocked > 0 ? $"{blocked:N0} blocking safety conditions are present." : "No blocking recovery conditions are present.", blocked > 0 ? "Resolve blocked items before write operations." : "Keep dry-run and rollback enabled.");
        AddGate(summary, "Manual review", review > 0 ? "Review" : "Ready", review > 0 ? $"{review:N0} items still need user confirmation." : "No manual review pressure detected.", review > 0 ? "Approve candidates in Guided Assistant before release." : "Proceed with selected preset.");
        AddGate(summary, "Client report", clientReport.ClientSummaryCount > 0 ? "Ready" : "Review", clientReport.ClientSummaryCount > 0 ? "Client-facing report is available." : "Client report was not generated.", "Export TXT and JSON reports before packaging.");
        AddGate(summary, "Preset selection", string.IsNullOrWhiteSpace(presets.SelectedPresetName) ? "Review" : "Ready", string.IsNullOrWhiteSpace(presets.SelectedPresetName) ? "No preset is selected." : $"Selected preset: {presets.SelectedPresetName}.", "Use Safe Diagnostic or Guided Repair for customer builds.");

        AddFinding(summary, blocked > 0 ? "High" : "Info", "Safety", blocked > 0 ? "Blocked gates must be fixed before release." : "Safety guard state is acceptable.", blocked > 0 ? "Release should remain internal until resolved." : "Recovery workspace is safe for guided usage.");
        AddFinding(summary, review > 0 ? "Medium" : "Info", "UX readiness", review > 0 ? "User still needs to confirm recovery decisions." : "Recovery flow is clear enough for a guided workflow.", review > 0 ? "More commercial polish may be useful in RC11.8." : "RC11 can move toward release freeze.");
        AddFinding(summary, clientReport.ReportScore >= 80 ? "Info" : "Medium", "Reporting", $"Client report score is {clientReport.ReportScore:N0}%.", "This score is used as a commercial readiness indicator.");

        AddAction(summary, "Export client package", clientReport.ClientSummaryCount > 0 ? "Ready" : "Review", "Export client TXT plus technical JSON.", "Creates a support-ready package.");
        AddAction(summary, "Run final dry-run", blocked > 0 ? "Blocked" : "Ready", "Run dry-run before any recovery write operation.", "Confirms source and target paths.");
        AddAction(summary, "Save recovery session", "Ready", "Save .rwsession.json after final review.", "Allows user to resume without repeating scan.");
        AddAction(summary, "Prepare RC11 freeze", blocked > 0 ? "Blocked" : review > 0 ? "Review" : "Ready", "Use this gate as the final RC11 pre-freeze checklist.", "Prepares RC11.8/RC11.9 planning.");

        Finish(summary, blocked, review, ready, clientReport, presets, automation, commandCenter, uxOverview);
        return summary;
    }

    public void ExportJson(string filePath, RecoveryQualityGateAuditSummary summary)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddGate(RecoveryQualityGateAuditSummary summary, string gate, string status, string evidence, string requiredAction)
    {
        summary.Gates.Add(new RecoveryQualityGateItem { Order = summary.Gates.Count + 1, Gate = gate, Status = NormalizeStatus(status), Evidence = evidence, RequiredAction = requiredAction });
    }

    private static void AddFinding(RecoveryQualityGateAuditSummary summary, string severity, string area, string finding, string impact)
    {
        summary.Findings.Add(new RecoveryQualityFindingItem { Order = summary.Findings.Count + 1, Severity = severity, Area = area, Finding = finding, Impact = impact });
    }

    private static void AddAction(RecoveryQualityGateAuditSummary summary, string action, string status, string description, string expectedResult)
    {
        summary.Actions.Add(new RecoveryQualityActionItem { Order = summary.Actions.Count + 1, Action = action, Status = NormalizeStatus(status), Description = description, ExpectedResult = expectedResult });
    }

    private static string NormalizeStatus(string status)
    {
        if (string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase)) return "Ready";
        if (string.Equals(status, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        return "Review";
    }

    private static void Finish(RecoveryQualityGateAuditSummary summary, int blocked, int review, int ready, RecoveryClientReportSummary clientReport, RecoveryPresetProfileSummary presets, RecoveryWorkflowAutomationSummary automation, RecoveryCommandCenterSummary commandCenter, CommercialUxOverviewSummary uxOverview)
    {
        summary.GateCount = summary.Gates.Count;
        summary.ReadyGateCount = summary.Gates.Count(x => x.Status == "Ready");
        summary.ReviewGateCount = summary.Gates.Count(x => x.Status == "Review");
        summary.BlockedGateCount = summary.Gates.Count(x => x.Status == "Blocked");
        summary.FindingCount = summary.Findings.Count;
        summary.ActionCount = summary.Actions.Count;
        summary.QualityScore = Math.Max(0, 100 - summary.BlockedGateCount * 18 - summary.ReviewGateCount * 7 - (clientReport.ReportScore < 70 ? 8 : 0));
        summary.QualityStatus = summary.BlockedGateCount > 0 ? "Blocked" : summary.ReviewGateCount > 0 ? "Needs Review" : "Ready";
        summary.SelectedPresetName = presets.SelectedPresetName;
        summary.PrimaryQualityAction = summary.QualityStatus == "Blocked" ? "Resolve blocked quality gates before continuing RC11." : summary.QualityStatus == "Needs Review" ? "Review open quality gates, then export the RC11.7 audit." : "Export RC11.7 audit and prepare RC11 release freeze.";
        summary.Summary = $"RC11.7 Quality Gate: {summary.QualityStatus}. Score {summary.QualityScore:N0}%. Gates ready {summary.ReadyGateCount:N0}, review {summary.ReviewGateCount:N0}, blocked {summary.BlockedGateCount:N0}. Client score {clientReport.ReportScore:N0}%, automation {automation.AutomationScore:N0}%, command {commandCenter.CommandScore:N0}%, UX {uxOverview.OverviewScore:N0}%.";
    }
}
