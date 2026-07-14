using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class CommercialRecoveryWorkspaceService
{
    public CommercialRecoveryWorkspaceSummary Build(IntelligentAssetRecoveryReport report, RecoverySessionSnapshot? session, RecoveryReleaseFreezeReport? freeze)
    {
        var workspace = new CommercialRecoveryWorkspaceSummary();
        report ??= IntelligentAssetRecoveryReport.Empty;
        freeze ??= report.ReleaseFreezeReport;

        AddWizardStep(workspace, 1, "Route recovery analysis", report.MissingCount > 0, report.OverallConfidence,
            "Review missing assets and confidence before running recovery.",
            $"Missing {report.MissingCount:N0}; confidence {report.OverallConfidence:N0}%.");

        AddWizardStep(workspace, 2, "Candidate matching", report.CandidateMatches.Count > 0, AverageCandidateScore(report),
            "Open Candidate Matcher and confirm low-score candidates manually.",
            $"Candidates {report.CandidateMatches.Count:N0}; average match {AverageCandidateScore(report):N0}%.");

        AddWizardStep(workspace, 3, "Recovery plan", report.ExecutionPlanCount > 0, PlanScore(report),
            "Use only Ready actions for automatic recovery; keep Review actions manual.",
            $"Plan {report.ExecutionPlanCount:N0}; ready {report.ReadyToRecoverCount:N0}; blocked {report.BlockedByRiskCount:N0}.");

        AddWizardStep(workspace, 4, "Safety and rollback", report.RollbackReport.RollbackPointCount > 0, report.RollbackReport.RollbackReadinessScore,
            "Create backup/rollback points before write operations.",
            $"Rollback points {report.RollbackReport.RollbackPointCount:N0}; available {report.RollbackReport.AvailableRollbackCount:N0}; blocked {report.RollbackReport.BlockedRollbackCount:N0}.");

        AddWizardStep(workspace, 5, "Commercial release gate", freeze.ModuleCount > 0, freeze.FreezeScore,
            "Resolve blocked gates before presenting one-click recovery to the user.",
            $"Freeze status {freeze.Status}; score {freeze.FreezeScore:N0}%; blockers {freeze.BlockingIssueCount:N0}.");

        foreach (var card in report.RecoveryCards.Take(150))
        {
            var confidence = Math.Max(0, Math.Min(100, card.ConfidenceScore));
            var status = confidence >= 75 ? "Ready" : confidence >= 45 ? "Review" : "Blocked";
            var candidate = report.CandidateMatches
                .Where(x => string.Equals(x.MissingBlueprint, card.Blueprint, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.MatchScore)
                .FirstOrDefault();

            workspace.ProblemCards.Add(new CommercialRecoveryProblemCard
            {
                Order = workspace.ProblemCards.Count + 1,
                Status = status,
                MissingBlueprint = card.Blueprint,
                Provider = card.Provider,
                Product = card.Product,
                BestCandidate = candidate?.CandidatePath ?? card.PackageName,
                Confidence = confidence,
                RecommendedAction = status == "Ready" ? "Can be included in guided recovery" : status == "Review" ? "Manual confirmation required" : "Do not auto-recover",
                UserMessage = BuildUserMessage(card.Blueprint, confidence, candidate?.CandidatePath ?? card.PackageName)
            });
        }

        AddRecommendation(workspace, "High", "User flow", "Start from the Commercial Workspace tab, not from technical RC10 tabs.", "RC11.1 presents recovery status in user-facing language.");
        AddRecommendation(workspace, report.BlockedByRiskCount > 0 ? "High" : "Normal", "Risk control", "Keep blocked items excluded from automatic recovery.", $"Blocked recovery actions: {report.BlockedByRiskCount:N0}.");
        AddRecommendation(workspace, report.RollbackReport.BlockedRollbackCount > 0 ? "High" : "Normal", "Rollback", "Refresh rollback points before applying write operations.", $"Rollback readiness: {report.RollbackReport.RollbackReadinessScore:N0}%.");
        AddRecommendation(workspace, freeze.BlockingIssueCount > 0 ? "High" : "Normal", "Release gate", "Resolve release blockers before shipping this build to end users.", $"Freeze blockers: {freeze.BlockingIssueCount:N0}.");

        Finish(workspace);
        return workspace;
    }

    public void ExportJson(string filePath, CommercialRecoveryWorkspaceSummary workspace)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(workspace, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddWizardStep(CommercialRecoveryWorkspaceSummary workspace, int order, string step, bool hasData, int score, string action, string evidence)
    {
        score = Math.Max(0, Math.Min(100, score));
        var status = !hasData ? "Review" : score >= 75 ? "Ready" : score >= 45 ? "Review" : "Blocked";
        workspace.WizardSteps.Add(new CommercialRecoveryWizardStep { Order = order, Step = step, Status = status, Score = score, UserAction = action, Evidence = evidence });
    }

    private static void AddRecommendation(CommercialRecoveryWorkspaceSummary workspace, string priority, string area, string recommendation, string reason)
    {
        workspace.Recommendations.Add(new CommercialRecoveryRecommendation { Order = workspace.Recommendations.Count + 1, Priority = priority, Area = area, Recommendation = recommendation, Reason = reason });
    }

    private static void Finish(CommercialRecoveryWorkspaceSummary workspace)
    {
        workspace.WizardStepCount = workspace.WizardSteps.Count;
        workspace.ReadyWizardStepCount = workspace.WizardSteps.Count(x => x.Status == "Ready");
        workspace.ReviewWizardStepCount = workspace.WizardSteps.Count(x => x.Status == "Review");
        workspace.BlockedWizardStepCount = workspace.WizardSteps.Count(x => x.Status == "Blocked");
        workspace.ProblemCardCount = workspace.ProblemCards.Count;
        workspace.ReadyProblemCardCount = workspace.ProblemCards.Count(x => x.Status == "Ready");
        workspace.ReviewProblemCardCount = workspace.ProblemCards.Count(x => x.Status == "Review");
        workspace.BlockedProblemCardCount = workspace.ProblemCards.Count(x => x.Status == "Blocked");
        workspace.WorkspaceScore = workspace.WizardStepCount == 0 ? 0 : (int)Math.Round(workspace.WizardSteps.Average(x => x.Score));
        workspace.WorkspaceStatus = workspace.BlockedWizardStepCount > 0 || workspace.BlockedProblemCardCount > 0 ? "Blocked" : workspace.ReviewWizardStepCount > 0 || workspace.ReviewProblemCardCount > 0 ? "Needs Review" : "Ready";
        workspace.PrimaryAction = workspace.WorkspaceStatus == "Ready" ? "Proceed with guided recovery" : workspace.WorkspaceStatus == "Needs Review" ? "Review candidates before recovery" : "Resolve blockers first";
        workspace.Summary = $"RC11.1 Commercial Workspace: {workspace.WorkspaceStatus}. Score {workspace.WorkspaceScore:N0}%, cards {workspace.ProblemCardCount:N0}, ready {workspace.ReadyProblemCardCount:N0}, review {workspace.ReviewProblemCardCount:N0}, blocked {workspace.BlockedProblemCardCount:N0}.";
    }

    private static int AverageCandidateScore(IntelligentAssetRecoveryReport report)
    {
        return report.CandidateMatches.Count == 0 ? 0 : (int)Math.Round(report.CandidateMatches.Average(x => x.MatchScore));
    }

    private static int PlanScore(IntelligentAssetRecoveryReport report)
    {
        return report.ExecutionPlanCount == 0 ? 0 : (int)Math.Round((report.ReadyToRecoverCount * 100.0 + Math.Max(0, report.ExecutionPlanCount - report.ReadyToRecoverCount - report.BlockedByRiskCount) * 55.0) / report.ExecutionPlanCount);
    }

    private static string BuildUserMessage(string missingBlueprint, int confidence, string candidate)
    {
        var name = string.IsNullOrWhiteSpace(missingBlueprint) ? "Missing asset" : missingBlueprint;
        var source = string.IsNullOrWhiteSpace(candidate) ? "no strong local candidate" : candidate;
        return confidence >= 75
            ? $"{name}: strong recovery candidate found ({source})."
            : confidence >= 45
                ? $"{name}: candidate found, but manual confirmation is recommended ({source})."
                : $"{name}: low confidence. Keep this item out of automatic recovery until reviewed.";
    }
}
