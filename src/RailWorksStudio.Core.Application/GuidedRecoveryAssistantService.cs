using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class GuidedRecoveryAssistantService
{
    public GuidedRecoveryAssistantSummary Build(CommercialRecoveryWorkspaceSummary workspace, IntelligentAssetRecoveryReport report)
    {
        workspace ??= CommercialRecoveryWorkspaceSummary.Empty;
        report ??= IntelligentAssetRecoveryReport.Empty;

        var assistant = new GuidedRecoveryAssistantSummary();

        AddAction(assistant, "High", workspace.WorkspaceStatus == "Ready" ? "Ready" : "Review",
            "Open Commercial Workspace and follow the wizard from top to bottom.",
            $"Workspace status is {workspace.WorkspaceStatus}; score {workspace.WorkspaceScore:N0}%.",
            "The user sees one clear recovery flow instead of switching between technical RC10 tabs.");

        if (workspace.BlockedProblemCardCount > 0 || report.BlockedByRiskCount > 0)
        {
            AddAction(assistant, "High", "Blocked",
                "Exclude blocked assets from automatic recovery.",
                $"Blocked cards {workspace.BlockedProblemCardCount:N0}; blocked recovery actions {report.BlockedByRiskCount:N0}.",
                "Only safe items remain in the recovery queue.");
        }

        if (workspace.ReviewProblemCardCount > 0)
        {
            AddAction(assistant, "High", "Review",
                "Manually confirm all Needs Review cards before recovery.",
                $"Review cards {workspace.ReviewProblemCardCount:N0}.",
                "False matches are reduced before any file operation is planned.");
        }

        if (workspace.ReadyProblemCardCount > 0)
        {
            AddAction(assistant, "Normal", "Ready",
                "Prepare Ready cards for guided recovery.",
                $"Ready cards {workspace.ReadyProblemCardCount:N0}.",
                "The user can focus first on assets with strong evidence.");
        }

        if (report.RollbackReport.RollbackReadinessScore < 75)
        {
            AddAction(assistant, "High", "Review",
                "Refresh backup and rollback points before applying write operations.",
                $"Rollback readiness {report.RollbackReport.RollbackReadinessScore:N0}%.",
                "Recovery can be reversed if a package is copied incorrectly.");
        }
        else
        {
            AddAction(assistant, "Normal", "Ready",
                "Keep rollback enabled for every automatic operation.",
                $"Rollback readiness {report.RollbackReport.RollbackReadinessScore:N0}%.",
                "The application remains safe for commercial use.");
        }

        foreach (var step in workspace.WizardSteps.OrderBy(x => x.Order))
        {
            assistant.DecisionItems.Add(new GuidedRecoveryDecisionItem
            {
                Order = assistant.DecisionItems.Count + 1,
                Decision = step.Step,
                Recommendation = step.Status == "Ready" ? "Proceed" : step.Status == "Review" ? "Review before continuing" : "Stop and resolve blocker",
                Evidence = step.Evidence,
                Confidence = step.Score
            });
        }

        foreach (var card in workspace.ProblemCards.OrderByDescending(x => x.Confidence).ThenBy(x => x.Order).Take(80))
        {
            assistant.DecisionItems.Add(new GuidedRecoveryDecisionItem
            {
                Order = assistant.DecisionItems.Count + 1,
                Decision = card.MissingBlueprint,
                Recommendation = card.RecommendedAction,
                Evidence = string.IsNullOrWhiteSpace(card.BestCandidate) ? card.UserMessage : card.BestCandidate,
                Confidence = card.Confidence
            });
        }

        AddHint(assistant, "Priority", "Start with Ready cards, then Review cards, and leave Blocked cards out of automatic recovery.", "Reduces risk and makes recovery understandable for non-technical users.");
        AddHint(assistant, "Safety", "Never run write operations without rollback points and transaction log enabled.", "Keeps the route recoverable if a wrong asset candidate is selected.");
        AddHint(assistant, "Commercial UX", "Use Assistant guidance text as the main customer-facing instruction layer.", "The tool feels like a guided product, not only a developer diagnostic panel.");

        Finish(assistant, workspace);
        return assistant;
    }

    public void ExportJson(string filePath, GuidedRecoveryAssistantSummary assistant)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(assistant, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddAction(GuidedRecoveryAssistantSummary assistant, string priority, string status, string action, string why, string expectedResult)
    {
        assistant.NextActions.Add(new GuidedRecoveryNextAction
        {
            Order = assistant.NextActions.Count + 1,
            Priority = priority,
            Status = status,
            Action = action,
            Why = why,
            ExpectedResult = expectedResult
        });
    }

    private static void AddHint(GuidedRecoveryAssistantSummary assistant, string area, string hint, string benefit)
    {
        assistant.UserHints.Add(new GuidedRecoveryHint
        {
            Order = assistant.UserHints.Count + 1,
            Area = area,
            Hint = hint,
            UserBenefit = benefit
        });
    }

    private static void Finish(GuidedRecoveryAssistantSummary assistant, CommercialRecoveryWorkspaceSummary workspace)
    {
        assistant.NextActionCount = assistant.NextActions.Count;
        assistant.HighPriorityActionCount = assistant.NextActions.Count(x => x.Priority == "High");
        assistant.SafeActionCount = assistant.NextActions.Count(x => x.Status == "Ready");
        assistant.ManualReviewCount = assistant.NextActions.Count(x => x.Status == "Review" || x.Status == "Blocked");
        assistant.AssistantScore = Math.Max(0, Math.Min(100, workspace.WorkspaceScore - assistant.ManualReviewCount * 3));
        assistant.AssistantStatus = assistant.NextActions.Any(x => x.Status == "Blocked") ? "Blocked" : assistant.ManualReviewCount > 0 ? "Needs Review" : "Ready";
        assistant.PrimaryGuidance = assistant.AssistantStatus == "Ready" ? "Proceed with guided recovery." : assistant.AssistantStatus == "Needs Review" ? "Review highlighted decisions before recovery." : "Resolve blockers before recovery.";
        assistant.Summary = $"RC11.1 Guided Recovery Assistant: {assistant.AssistantStatus}. Score {assistant.AssistantScore:N0}%, next actions {assistant.NextActionCount:N0}, high priority {assistant.HighPriorityActionCount:N0}, manual review {assistant.ManualReviewCount:N0}.";
    }
}
