using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class CommercialUxPolishOverviewService
{
    public CommercialUxOverviewSummary Build(CommercialRecoveryWorkspaceSummary workspace, GuidedRecoveryAssistantSummary assistant, IntelligentAssetRecoveryReport report)
    {
        workspace ??= CommercialRecoveryWorkspaceSummary.Empty;
        assistant ??= GuidedRecoveryAssistantSummary.Empty;
        report ??= IntelligentAssetRecoveryReport.Empty;

        var overview = new CommercialUxOverviewSummary();

        AddHealth(overview, "Recovery readiness", workspace.WorkspaceStatus, workspace.WorkspaceScore,
            workspace.WorkspaceStatus == "Ready" ? "Route recovery is ready for guided execution." : "Some recovery decisions still require review.",
            $"Workspace score {workspace.WorkspaceScore:N0}%, ready cards {workspace.ReadyProblemCardCount:N0}, review cards {workspace.ReviewProblemCardCount:N0}, blocked cards {workspace.BlockedProblemCardCount:N0}.");

        AddHealth(overview, "Assistant guidance", assistant.AssistantStatus, assistant.AssistantScore,
            string.IsNullOrWhiteSpace(assistant.PrimaryGuidance) ? "Guided assistant has not been generated yet." : assistant.PrimaryGuidance,
            $"Next actions {assistant.NextActionCount:N0}, high priority {assistant.HighPriorityActionCount:N0}, manual review {assistant.ManualReviewCount:N0}.");

        AddHealth(overview, "Safety and rollback", report.RollbackReport.Status, report.RollbackReport.RollbackReadinessScore,
            report.RollbackReport.RollbackReadinessScore >= 75 ? "Rollback protection is strong enough for commercial recovery flow." : "Refresh backup and rollback points before write operations.",
            $"Rollback points {report.RollbackReport.RollbackPointCount:N0}, available {report.RollbackReport.AvailableRollbackCount:N0}, blocked {report.RollbackReport.BlockedRollbackCount:N0}.");

        AddHealth(overview, "Integrity guard", report.IntegrityReport.Status, report.IntegrityReport.IntegrityScore,
            report.IntegrityReport.BlockedChecks == 0 ? "Integrity guard allows the recovery plan to continue." : "Resolve blocked integrity checks before recovery.",
            $"Integrity score {report.IntegrityReport.IntegrityScore:N0}%, warnings {report.IntegrityReport.WarningChecks:N0}, blocked {report.IntegrityReport.BlockedChecks:N0}.");

        AddNavigation(overview, "Commercial Workspace", "Start here after scanning a route.", "Shows route status, wizard steps and problem cards in customer-facing language.", "High");
        AddNavigation(overview, "Guided Assistant", "Use when the user needs the next safe action.", "Turns technical recovery results into simple instructions.", "High");
        AddNavigation(overview, "Rollback Manager", "Use before automatic write operations.", "Confirms that recovery can be undone safely.", "High");
        AddNavigation(overview, "Technical RC10 tabs", "Use only for diagnostics and advanced review.", "Keeps expert details available without overwhelming normal users.", "Normal");

        AddFunnel(overview, "Detected missing assets", report.MissingCount > 0 ? "Ready" : "Review", report.MissingCount, "Scan or rescan the route if the count is zero unexpectedly.");
        AddFunnel(overview, "Matched candidates", report.HighConfidenceCount > 0 ? "Ready" : "Review", report.HighConfidenceCount + report.MediumConfidenceCount, "Prioritize high-confidence candidates first.");
        AddFunnel(overview, "Ready actions", report.ReadyToRecoverCount > 0 ? "Ready" : "Review", report.ReadyToRecoverCount, "Move Ready items into the guided recovery flow.");
        AddFunnel(overview, "Manual review", workspace.ReviewProblemCardCount > 0 ? "Review" : "Ready", workspace.ReviewProblemCardCount, "Confirm uncertain matches before file operations.");
        AddFunnel(overview, "Blocked actions", report.BlockedByRiskCount > 0 ? "Blocked" : "Ready", report.BlockedByRiskCount, "Keep blocked items out of automatic recovery.");

        Finish(overview);
        return overview;
    }

    public void ExportJson(string filePath, CommercialUxOverviewSummary overview)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(overview, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddHealth(CommercialUxOverviewSummary overview, string area, string status, int score, string message, string evidence)
    {
        overview.HealthCards.Add(new CommercialUxHealthCard
        {
            Order = overview.HealthCards.Count + 1,
            Area = area,
            Status = NormalizeStatus(status),
            Score = Math.Max(0, Math.Min(100, score)),
            CustomerMessage = message,
            InternalEvidence = evidence
        });
    }

    private static void AddNavigation(CommercialUxOverviewSummary overview, string destination, string whenToUse, string benefit, string priority)
    {
        overview.NavigationItems.Add(new CommercialUxNavigationItem
        {
            Order = overview.NavigationItems.Count + 1,
            Destination = destination,
            WhenToUse = whenToUse,
            UserBenefit = benefit,
            Priority = priority
        });
    }

    private static void AddFunnel(CommercialUxOverviewSummary overview, string step, string status, int count, string nextAction)
    {
        overview.FunnelSteps.Add(new CommercialUxFunnelStep
        {
            Order = overview.FunnelSteps.Count + 1,
            Step = step,
            Status = NormalizeStatus(status),
            Count = Math.Max(0, count),
            NextAction = nextAction
        });
    }

    private static string NormalizeStatus(string status)
    {
        if (string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Available", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Release Ready", StringComparison.OrdinalIgnoreCase)) return "Ready";
        if (string.Equals(status, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(status, "Needs Review", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Review", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Planned", StringComparison.OrdinalIgnoreCase)) return "Review";
        return string.IsNullOrWhiteSpace(status) || status == "Not built" ? "Review" : status;
    }

    private static void Finish(CommercialUxOverviewSummary overview)
    {
        overview.HealthCardCount = overview.HealthCards.Count;
        overview.NavigationItemCount = overview.NavigationItems.Count;
        overview.FunnelStepCount = overview.FunnelSteps.Count;
        overview.ReadyActionCount = overview.FunnelSteps.Count(x => x.Status == "Ready") + overview.HealthCards.Count(x => x.Status == "Ready");
        overview.ReviewActionCount = overview.FunnelSteps.Count(x => x.Status == "Review") + overview.HealthCards.Count(x => x.Status == "Review");
        overview.BlockedActionCount = overview.FunnelSteps.Count(x => x.Status == "Blocked") + overview.HealthCards.Count(x => x.Status == "Blocked");
        overview.OverviewScore = overview.HealthCards.Count == 0 ? 0 : (int)Math.Round(overview.HealthCards.Average(x => x.Score));
        overview.OverviewStatus = overview.BlockedActionCount > 0 ? "Blocked" : overview.ReviewActionCount > 0 ? "Needs Review" : "Ready";
        overview.PrimaryMessage = overview.OverviewStatus == "Ready" ? "The commercial recovery flow is ready for user-guided execution." : overview.OverviewStatus == "Needs Review" ? "Review highlighted recovery decisions before continuing." : "Resolve blocked items before any recovery operation.";
        overview.Summary = $"RC11.2 Commercial UX Overview: {overview.OverviewStatus}. Score {overview.OverviewScore:N0}%, health cards {overview.HealthCardCount:N0}, navigation items {overview.NavigationItemCount:N0}, funnel steps {overview.FunnelStepCount:N0}.";
    }
}
