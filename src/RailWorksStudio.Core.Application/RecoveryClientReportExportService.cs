using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryClientReportExportService
{
    public RecoveryClientReportSummary Build(RecoveryPresetProfileSummary presets, RecoveryWorkflowAutomationSummary automation, RecoveryCommandCenterSummary commandCenter, CommercialRecoveryWorkspaceSummary workspace, IntelligentAssetRecoveryReport report)
    {
        presets ??= RecoveryPresetProfileSummary.Empty;
        automation ??= RecoveryWorkflowAutomationSummary.Empty;
        commandCenter ??= RecoveryCommandCenterSummary.Empty;
        workspace ??= CommercialRecoveryWorkspaceSummary.Empty;
        report ??= IntelligentAssetRecoveryReport.Empty;

        var summary = new RecoveryClientReportSummary();
        var blocked = report.BlockedByRiskCount + automation.BlockedWorkflowCount + commandCenter.BlockedCommandCount + workspace.BlockedProblemCardCount;
        var review = automation.ReviewWorkflowCount + commandCenter.ReviewCommandCount + workspace.ReviewProblemCardCount + report.MediumConfidenceCount + report.LowConfidenceCount;
        var ready = report.ReadyToRecoverCount + automation.ReadyWorkflowCount + commandCenter.ReadyCommandCount + workspace.ReadyProblemCardCount;

        AddClient(summary, "Route recovery status", blocked > 0 ? "Blocked" : review > 0 ? "Review" : "Ready", blocked > 0 ? "Recovery is not ready for automatic execution. Some checks must be resolved first." : review > 0 ? "Recovery plan is available, but some objects require user confirmation." : "Recovery plan is ready for controlled execution.", $"Ready {ready:N0}, review {review:N0}, blocked {blocked:N0}.");
        AddClient(summary, "Missing assets", report.MissingCount == 0 ? "Ready" : "Review", report.MissingCount == 0 ? "No missing assets are currently reported." : $"The scan found {report.MissingCount:N0} missing asset references.", $"High confidence {report.HighConfidenceCount:N0}, medium {report.MediumConfidenceCount:N0}, low {report.LowConfidenceCount:N0}.");
        AddClient(summary, "Recommended preset", presets.ProfileStatus == "Blocked" ? "Blocked" : "Ready", string.IsNullOrWhiteSpace(presets.SelectedPresetName) ? "No recovery preset has been selected yet." : $"Recommended mode: {presets.SelectedPresetName}.", presets.PrimaryProfileAction);
        AddClient(summary, "Safety controls", blocked > 0 ? "Blocked" : "Ready", blocked > 0 ? "Safety guards detected blocking conditions." : "Rollback, integrity and dry-run controls are available for the planned recovery.", $"Automation score {automation.AutomationScore:N0}%, command score {commandCenter.CommandScore:N0}%.");

        AddArtifact(summary, "Client Recovery Summary", "JSON", "Customer-facing status, findings and next actions.", "RC11.6 Report Center", "Ready");
        AddArtifact(summary, "Technical Recovery Report", "JSON", "Full technical export for support and diagnostics.", "RC10 Recovery Platform", report.MissingCount > 0 ? "Ready" : "Review");
        AddArtifact(summary, "Preset Profile Export", "JSON", "Selected preset, user profiles and applied safety rules.", "RC11.5 Presets", presets.PresetCount > 0 ? "Ready" : "Review");
        AddArtifact(summary, "Workflow Export", "JSON", "Automation queue and readiness gates.", "RC11.4 Workflow", automation.WorkflowCount > 0 ? "Ready" : "Review");
        AddArtifact(summary, "Command Center Export", "JSON", "Priority queue and quick actions.", "RC11.3 Command Center", commandCenter.CommandCount > 0 ? "Ready" : "Review");

        if (blocked > 0)
        {
            AddFinding(summary, "High", "Safety", "Blocked recovery gates are present.", "Automatic recovery must remain disabled until blocked items are resolved.");
            AddRecommendation(summary, "High", "Open Integrity Guard and Rollback Manager before any write operation.", "User", "Recovery remains safe and reversible.");
        }
        if (review > 0)
        {
            AddFinding(summary, "Medium", "Manual review", "Some candidates need confirmation.", "The user should approve medium/low confidence items before execution.");
            AddRecommendation(summary, "Medium", "Use Guided Repair mode and approve candidate matches one group at a time.", "User", "Reduces risk of installing wrong asset packages.");
        }
        if (report.MissingCount == 0)
        {
            AddFinding(summary, "Info", "Scan", "No missing assets were found in the current report.", "Recovery exports can be used as a clean audit record.");
        }
        else
        {
            AddFinding(summary, "Info", "Recovery", $"{report.ReadyToRecoverCount:N0} items are ready for recovery planning.", "The user can proceed with dry-run planning for ready items.");
        }

        AddRecommendation(summary, "Normal", "Export the RC11.6 client summary together with the technical recovery JSON.", "User", "Creates a support-ready package for later review.");
        AddRecommendation(summary, "Normal", "Save a recovery session before closing the application.", "User", "The recovery plan can be restored without repeating the full scan.");

        Finish(summary, blocked, review, ready, presets);
        return summary;
    }

    public void ExportJson(string filePath, RecoveryClientReportSummary summary)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    }

    public void ExportClientText(string filePath, RecoveryClientReportSummary summary)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        var sb = new StringBuilder();
        sb.AppendLine("RailWorks Asset Inspector Pro — RC11.6 Client Recovery Summary");
        sb.AppendLine("===============================================================");
        sb.AppendLine(summary.ClientHeadline);
        sb.AppendLine();
        sb.AppendLine(summary.Summary);
        sb.AppendLine();
        sb.AppendLine("Client summary:");
        foreach (var item in summary.ClientSummaryItems) sb.AppendLine($"{item.Order}. [{item.Status}] {item.Section}: {item.ClientMessage} Evidence: {item.Evidence}");
        sb.AppendLine();
        sb.AppendLine("Findings:");
        foreach (var item in summary.Findings) sb.AppendLine($"{item.Order}. [{item.Severity}] {item.Area}: {item.Finding} Impact: {item.Impact}");
        sb.AppendLine();
        sb.AppendLine("Recommendations:");
        foreach (var item in summary.Recommendations) sb.AppendLine($"{item.Order}. [{item.Priority}] {item.Recommendation} Owner: {item.Owner}. Expected: {item.ExpectedResult}");
        File.WriteAllText(filePath, sb.ToString());
    }

    private static void AddClient(RecoveryClientReportSummary summary, string section, string status, string message, string evidence)
    {
        summary.ClientSummaryItems.Add(new RecoveryClientSummaryItem { Order = summary.ClientSummaryItems.Count + 1, Section = section, Status = SafeStatus(status), ClientMessage = message, Evidence = evidence });
    }

    private static void AddArtifact(RecoveryClientReportSummary summary, string name, string format, string purpose, string module, string status)
    {
        summary.ExportArtifacts.Add(new RecoveryExportArtifactItem { Order = summary.ExportArtifacts.Count + 1, ArtifactName = name, Format = format, Purpose = purpose, SourceModule = module, Status = SafeStatus(status) });
    }

    private static void AddFinding(RecoveryClientReportSummary summary, string severity, string area, string finding, string impact)
    {
        summary.Findings.Add(new RecoveryReportFindingItem { Order = summary.Findings.Count + 1, Severity = severity, Area = area, Finding = finding, Impact = impact });
    }

    private static void AddRecommendation(RecoveryClientReportSummary summary, string priority, string recommendation, string owner, string expected)
    {
        summary.Recommendations.Add(new RecoveryReportRecommendationItem { Order = summary.Recommendations.Count + 1, Priority = priority, Recommendation = recommendation, Owner = owner, ExpectedResult = expected });
    }

    private static string SafeStatus(string status)
    {
        if (string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase)) return "Ready";
        if (string.Equals(status, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        return "Review";
    }

    private static void Finish(RecoveryClientReportSummary summary, int blocked, int review, int ready, RecoveryPresetProfileSummary presets)
    {
        summary.ClientSummaryCount = summary.ClientSummaryItems.Count;
        summary.ExportArtifactCount = summary.ExportArtifacts.Count;
        summary.FindingCount = summary.Findings.Count;
        summary.RecommendationCount = summary.Recommendations.Count;
        summary.ReportScore = Math.Max(0, 100 - (blocked > 0 ? 30 : 0) - (review > 0 ? 12 : 0) - (ready == 0 ? 8 : 0));
        summary.ReportStatus = blocked > 0 ? "Blocked" : review > 0 ? "Needs Review" : "Ready";
        var preset = string.IsNullOrWhiteSpace(presets.SelectedPresetName) ? "not selected" : presets.SelectedPresetName;
        summary.ClientHeadline = summary.ReportStatus == "Ready" ? $"Recovery is ready. Recommended preset: {preset}." : summary.ReportStatus == "Blocked" ? $"Recovery is blocked. Recommended preset: {preset}." : $"Recovery needs review. Recommended preset: {preset}.";
        summary.PrimaryReportAction = summary.ReportStatus == "Blocked" ? "Resolve blocked safety checks, then export a new client summary." : summary.ReportStatus == "Needs Review" ? "Review candidate matches and export the client summary for documentation." : "Export the client summary and proceed with the selected recovery preset.";
        summary.Summary = $"RC11.6 Client Report: {summary.ReportStatus}. Score {summary.ReportScore:N0}%. Sections {summary.ClientSummaryCount:N0}, findings {summary.FindingCount:N0}, recommendations {summary.RecommendationCount:N0}, artifacts {summary.ExportArtifactCount:N0}.";
    }
}
