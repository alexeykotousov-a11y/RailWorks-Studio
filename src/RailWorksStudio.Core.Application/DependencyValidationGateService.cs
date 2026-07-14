using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class DependencyValidationGateService
{
    public DependencyValidationGateSummary Build(
        DependencyGraphResult graph,
        DependencyGraphWorkspaceSummary workspace,
        DependencyImpactAnalysisSummary impact,
        DependencyPathExplorerSummary paths,
        DependencyResolutionPlanSummary resolutionPlan)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return DependencyValidationGateSummary.Empty;
        }

        var summary = new DependencyValidationGateSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            TotalNodes = graph.NodeCount,
            TotalEdges = graph.EdgeCount,
            MissingNodeCount = graph.MissingNodeCount,
            GraphReadinessScore = workspace?.ReadinessScore ?? 0,
            ImpactReadinessScore = impact?.ReadinessScore ?? 0,
            ResolutionReadinessScore = resolutionPlan?.ReadinessAfterPlanScore ?? 0,
            BlockerCount = impact?.BlockerCount ?? 0,
            BlockedPathCount = paths?.BlockedPathCount ?? 0,
            ManualReviewCount = resolutionPlan?.ManualReviewCount ?? 0,
            AutoResolvableCount = resolutionPlan?.AutoResolvableCount ?? 0
        };

        AddGate(summary, "Graph integrity", EvaluateGraphIntegrity(graph), "Graph must contain a route node, dependency nodes, and valid links before operator review.");
        AddGate(summary, "Missing dependency control", EvaluateMissingDependencyControl(graph, resolutionPlan), "All missing nodes must either be resolved or appear in the resolution plan.");
        AddGate(summary, "Critical blocker control", EvaluateCriticalBlockers(impact, resolutionPlan), "Critical blockers must be visible in the plan before scenario validation.");
        AddGate(summary, "Path coverage control", EvaluatePathCoverage(paths), "Blocked route/scenario source paths must be identified for operator review.");
        AddGate(summary, "Provider repair readiness", EvaluateProviderReadiness(resolutionPlan), "Provider and product repair actions should be grouped before manual repair begins.");
        AddGate(summary, "Commercial handoff readiness", EvaluateCommercialHandoff(summary), "Workspace should be clear enough for a non-developer operator to understand the next repair step.");

        foreach (var planItem in (resolutionPlan?.PlanItems ?? Enumerable.Empty<DependencyResolutionPlanItem>())
            .OrderBy(x => x.Priority)
            .Take(80))
        {
            summary.ValidationQueue.Add(new DependencyValidationQueueItem
            {
                Order = planItem.Priority,
                Provider = planItem.Provider,
                Product = planItem.Product,
                Blueprint = planItem.Blueprint,
                PriorityLevel = planItem.PriorityLevel,
                ValidationFocus = BuildValidationFocus(planItem),
                ExpectedResult = planItem.ValidationStep,
                RequiresManualApproval = !planItem.SafeToAutoResolve || planItem.PriorityLevel == "Critical"
            });
        }

        foreach (var provider in (resolutionPlan?.ProviderActions ?? Enumerable.Empty<DependencyProviderResolutionAction>())
            .OrderByDescending(x => x.CriticalItemCount)
            .ThenByDescending(x => x.HighItemCount)
            .ThenByDescending(x => x.MissingItemCount)
            .Take(60))
        {
            summary.ProviderGateItems.Add(new DependencyProviderValidationGateItem
            {
                Provider = provider.Provider,
                ProductCount = provider.ProductCount,
                MissingItemCount = provider.MissingItemCount,
                GateStatus = BuildProviderGateStatus(provider),
                ValidationNote = provider.OperatorNote
            });
        }

        summary.PassedGateCount = summary.Gates.Count(x => x.Status == "Passed");
        summary.WarningGateCount = summary.Gates.Count(x => x.Status == "Warning");
        summary.BlockedGateCount = summary.Gates.Count(x => x.Status == "Blocked");
        summary.OverallScore = BuildOverallScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.Summary = $"Dependency validation gate prepared: {summary.PassedGateCount:N0} passed, {summary.WarningGateCount:N0} warning(s), {summary.BlockedGateCount:N0} blocked, {summary.OverallScore:N0}/100 readiness.";

        return summary;
    }

    private static DependencyGateEvaluation EvaluateGraphIntegrity(DependencyGraphResult graph)
    {
        if (graph.NodeCount <= 0) return new("Blocked", 0, "Graph has no nodes.");
        if (!graph.Nodes.Any(x => x.Kind == DependencyGraphNodeKind.Route)) return new("Blocked", 20, "Route root node is missing.");
        if (graph.EdgeCount <= 0 && graph.NodeCount > 1) return new("Warning", 55, "Graph has nodes but no dependency links.");
        return new("Passed", 100, "Graph structure is valid.");
    }

    private static DependencyGateEvaluation EvaluateMissingDependencyControl(DependencyGraphResult graph, DependencyResolutionPlanSummary? plan)
    {
        if (graph.MissingNodeCount == 0) return new("Passed", 100, "No missing dependency nodes detected.");
        if (plan is null || plan.PlanItems.Count == 0) return new("Blocked", 15, "Missing dependency nodes exist but no resolution plan is available.");
        var planned = plan.PlanItems.Count;
        if (planned >= graph.MissingNodeCount) return new("Passed", 90, "Missing dependencies are covered by the resolution plan.");
        return new("Warning", 65, $"Resolution plan covers {planned:N0} of {graph.MissingNodeCount:N0} missing nodes.");
    }

    private static DependencyGateEvaluation EvaluateCriticalBlockers(DependencyImpactAnalysisSummary? impact, DependencyResolutionPlanSummary? plan)
    {
        var blockers = impact?.BlockerCount ?? 0;
        if (blockers == 0) return new("Passed", 100, "No dependency blockers detected.");
        var criticalPlan = plan?.CriticalPlanCount ?? 0;
        if (criticalPlan == 0) return new("Blocked", 20, "Blockers exist but critical plan items were not prepared.");
        if (criticalPlan >= blockers) return new("Passed", 85, "Critical blockers are represented in the resolution plan.");
        return new("Warning", 60, "Some blockers need additional operator review.");
    }

    private static DependencyGateEvaluation EvaluatePathCoverage(DependencyPathExplorerSummary? paths)
    {
        if (paths is null) return new("Warning", 50, "Path explorer summary is not available.");
        if (paths.BlockedPathCount == 0) return new("Passed", 100, "No blocked dependency paths detected.");
        if (paths.SourceCoverage.Count > 0) return new("Warning", 70, "Blocked paths are detected and source coverage is available.");
        return new("Blocked", 30, "Blocked paths are detected without source coverage context.");
    }

    private static DependencyGateEvaluation EvaluateProviderReadiness(DependencyResolutionPlanSummary? plan)
    {
        if (plan is null || plan.PlanItems.Count == 0) return new("Passed", 100, "No provider repair actions required.");
        if (plan.ProviderActions.Count == 0 && plan.ProductActions.Count == 0) return new("Warning", 55, "Plan items exist but provider/product groups are empty.");
        return new("Passed", 90, "Provider and product repair actions are grouped.");
    }

    private static DependencyGateEvaluation EvaluateCommercialHandoff(DependencyValidationGateSummary summary)
    {
        if (summary.BlockerCount > 0 && summary.ManualReviewCount == 0) return new("Warning", 60, "Blockers exist but manual review count is zero.");
        if (summary.ManualReviewCount > 0 && summary.AutoResolvableCount == 0) return new("Warning", 70, "Manual-only resolution flow; operator approval required.");
        return new("Passed", 90, "Commercial handoff is prepared.");
    }

    private static void AddGate(DependencyValidationGateSummary summary, string name, DependencyGateEvaluation evaluation, string rule)
    {
        summary.Gates.Add(new DependencyValidationGateItem
        {
            Name = name,
            Status = evaluation.Status,
            Score = evaluation.Score,
            Rule = rule,
            Details = evaluation.Details
        });
    }

    private static string BuildValidationFocus(DependencyResolutionPlanItem item)
    {
        if (item.PriorityLevel == "Critical") return "Confirm blocker repair first, then rerun route scan.";
        if (item.SafeToAutoResolve) return "Candidate for assisted validation after package restore.";
        if (item.Kind == nameof(DependencyGraphNodeKind.TrackRule)) return "Check track rule package and route loading safety.";
        if (item.Kind == nameof(DependencyGraphNodeKind.Signal)) return "Check signal script/package and scenario loading safety.";
        return "Validate dependency state after repair action.";
    }

    private static string BuildProviderGateStatus(DependencyProviderResolutionAction provider)
    {
        if (provider.CriticalItemCount > 0) return "Blocked until provider repair";
        if (provider.HighItemCount > 0) return "High priority review";
        return "Ready for standard validation";
    }

    private static int BuildOverallScore(DependencyValidationGateSummary summary)
    {
        if (summary.Gates.Count == 0) return 0;
        var gateScore = (int)Math.Round(summary.Gates.Average(x => x.Score));
        var penalty = summary.BlockedGateCount * 15 + summary.WarningGateCount * 5;
        return Math.Max(0, Math.Min(100, gateScore - penalty));
    }

    private static string BuildCommercialStatus(DependencyValidationGateSummary summary)
    {
        if (summary.BlockedGateCount > 0) return "Dependency validation blocked";
        if (summary.WarningGateCount > 0) return "Dependency validation requires review";
        return "Dependency validation passed";
    }

    private sealed record DependencyGateEvaluation(string Status, int Score, string Details);
}

public sealed class DependencyValidationGateSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public int TotalNodes { get; set; }
    public int TotalEdges { get; set; }
    public int MissingNodeCount { get; set; }
    public int GraphReadinessScore { get; set; }
    public int ImpactReadinessScore { get; set; }
    public int ResolutionReadinessScore { get; set; }
    public int BlockerCount { get; set; }
    public int BlockedPathCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int AutoResolvableCount { get; set; }
    public int PassedGateCount { get; set; }
    public int WarningGateCount { get; set; }
    public int BlockedGateCount { get; set; }
    public int OverallScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Dependency validation gate is not prepared.";
    public List<DependencyValidationGateItem> Gates { get; } = new();
    public List<DependencyValidationQueueItem> ValidationQueue { get; } = new();
    public List<DependencyProviderValidationGateItem> ProviderGateItems { get; } = new();

    public static DependencyValidationGateSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for Dependency Graph",
        Summary = "Run route scan to prepare Dependency Validation Gate."
    };
}

public sealed class DependencyValidationGateItem
{
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Score { get; set; }
    public string Rule { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string DisplayTitle => $"{Status} • {Name} • {Score:N0}/100";
}

public sealed class DependencyValidationQueueItem
{
    public int Order { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string PriorityLevel { get; set; } = string.Empty;
    public string ValidationFocus { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
    public bool RequiresManualApproval { get; set; }
    public string DisplayTitle => $"#{Order} {PriorityLevel} • {Provider}/{Product}";
}

public sealed class DependencyProviderValidationGateItem
{
    public string Provider { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int MissingItemCount { get; set; }
    public string GateStatus { get; set; } = string.Empty;
    public string ValidationNote { get; set; } = string.Empty;
}
