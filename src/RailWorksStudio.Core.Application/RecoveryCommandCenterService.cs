using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryCommandCenterService
{
    public RecoveryCommandCenterSummary Build(CommercialUxOverviewSummary ux, CommercialRecoveryWorkspaceSummary workspace, GuidedRecoveryAssistantSummary assistant, IntelligentAssetRecoveryReport report)
    {
        ux ??= CommercialUxOverviewSummary.Empty;
        workspace ??= CommercialRecoveryWorkspaceSummary.Empty;
        assistant ??= GuidedRecoveryAssistantSummary.Empty;
        report ??= IntelligentAssetRecoveryReport.Empty;

        var center = new RecoveryCommandCenterSummary();

        AddCommand(center, "Start guided recovery", "High", SafeStatus(workspace.WorkspaceStatus), workspace.PrimaryAction, "Open Commercial Workspace and follow the recovery wizard.");
        AddCommand(center, "Review uncertain matches", workspace.ReviewProblemCardCount > 0 ? "High" : "Normal", workspace.ReviewProblemCardCount > 0 ? "Review" : "Ready", $"{workspace.ReviewProblemCardCount:N0} cards require review.", "Confirm or exclude medium-confidence candidates before execution.");
        AddCommand(center, "Validate rollback safety", report.RollbackReport.BlockedRollbackCount > 0 ? "Critical" : "High", report.RollbackReport.BlockedRollbackCount > 0 ? "Blocked" : SafeStatus(report.RollbackReport.Status), $"Rollback readiness {report.RollbackReport.RollbackReadinessScore:N0}%.", "Check backup paths and rollback points before write operations.");
        AddCommand(center, "Check integrity guard", report.IntegrityReport.BlockedChecks > 0 ? "Critical" : "High", report.IntegrityReport.BlockedChecks > 0 ? "Blocked" : SafeStatus(report.IntegrityReport.Status), $"Integrity score {report.IntegrityReport.IntegrityScore:N0}%.", "Resolve blocked integrity items before automatic recovery.");
        AddCommand(center, "Export customer report", "Normal", ux.OverviewScore > 0 ? "Ready" : "Review", ux.PrimaryMessage, "Export the commercial overview when the current plan is ready for user review.");

        AddPriority(center, "Critical blockers", report.BlockedByRiskCount + report.IntegrityReport.BlockedChecks + report.RollbackReport.BlockedRollbackCount, "Blocked items must stay out of automatic recovery.");
        AddPriority(center, "Ready recovery items", report.ReadyToRecoverCount, "These items can move into safe execution after rollback validation.");
        AddPriority(center, "Manual decisions", assistant.ManualReviewCount + workspace.ReviewProblemCardCount, "These decisions need user confirmation.");
        AddPriority(center, "High confidence matches", report.HighConfidenceCount, "Use these matches as first recovery candidates.");

        AddQuickAction(center, "Build / refresh recovery", "Rebuilds RC10-RC11 recovery state from the selected route and Assets folder.");
        AddQuickAction(center, "Open Guided Assistant", "Shows the next safe action in plain language.");
        AddQuickAction(center, "Open Rollback Manager", "Confirms the operation can be undone.");
        AddQuickAction(center, "Export Command Center JSON", "Saves the command state for audit or support.");

        Finish(center);
        return center;
    }

    public void ExportJson(string filePath, RecoveryCommandCenterSummary center)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(center, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddCommand(RecoveryCommandCenterSummary center, string command, string priority, string status, string evidence, string nextStep)
    {
        center.Commands.Add(new RecoveryCommandCenterCommand
        {
            Order = center.Commands.Count + 1,
            Command = command,
            Priority = priority,
            Status = SafeStatus(status),
            Evidence = string.IsNullOrWhiteSpace(evidence) ? "No evidence available yet." : evidence,
            NextStep = nextStep
        });
    }

    private static void AddPriority(RecoveryCommandCenterSummary center, string area, int count, string action)
    {
        center.PriorityQueue.Add(new RecoveryCommandCenterPriorityItem
        {
            Order = center.PriorityQueue.Count + 1,
            Area = area,
            Count = Math.Max(0, count),
            Action = action,
            Severity = count > 0 && area.Contains("block", StringComparison.OrdinalIgnoreCase) ? "Critical" : count > 0 ? "High" : "Normal"
        });
    }

    private static void AddQuickAction(RecoveryCommandCenterSummary center, string title, string description)
    {
        center.QuickActions.Add(new RecoveryCommandCenterQuickAction
        {
            Order = center.QuickActions.Count + 1,
            Title = title,
            Description = description
        });
    }

    private static string SafeStatus(string status)
    {
        if (string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Available", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Release Ready", StringComparison.OrdinalIgnoreCase)) return "Ready";
        if (string.Equals(status, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(status, "Needs Review", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Review", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Planned", StringComparison.OrdinalIgnoreCase)) return "Review";
        return string.IsNullOrWhiteSpace(status) || status == "Not built" ? "Review" : status;
    }

    private static void Finish(RecoveryCommandCenterSummary center)
    {
        center.CommandCount = center.Commands.Count;
        center.PriorityItemCount = center.PriorityQueue.Count;
        center.QuickActionCount = center.QuickActions.Count;
        center.BlockedCommandCount = center.Commands.Count(x => x.Status == "Blocked");
        center.ReviewCommandCount = center.Commands.Count(x => x.Status == "Review");
        center.ReadyCommandCount = center.Commands.Count(x => x.Status == "Ready");
        center.CommandScore = Math.Max(0, 100 - center.BlockedCommandCount * 22 - center.ReviewCommandCount * 8);
        center.CommandStatus = center.BlockedCommandCount > 0 ? "Blocked" : center.ReviewCommandCount > 0 ? "Needs Review" : "Ready";
        center.PrimaryCommand = center.CommandStatus == "Ready" ? "Proceed with guided recovery workflow." : center.CommandStatus == "Needs Review" ? "Resolve review decisions before automatic recovery." : "Resolve blockers before any write operation.";
        center.Summary = $"RC11.3 Recovery Command Center: {center.CommandStatus}. Score {center.CommandScore:N0}%, commands {center.CommandCount:N0}, priorities {center.PriorityItemCount:N0}, quick actions {center.QuickActionCount:N0}.";
    }
}
