using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class DependencyOperatorBriefingService
{
    public DependencyOperatorBriefingSummary Build(
        DependencyGraphResult graph,
        DependencyGraphWorkspaceSummary workspace,
        DependencyImpactAnalysisSummary impact,
        DependencyPathExplorerSummary paths,
        DependencyResolutionPlanSummary resolutionPlan,
        DependencyValidationGateSummary validationGate)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return DependencyOperatorBriefingSummary.Empty;
        }

        var summary = new DependencyOperatorBriefingSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = graph.RoutePath,
            TotalNodes = graph.NodeCount,
            TotalEdges = graph.EdgeCount,
            MissingNodeCount = graph.MissingNodeCount,
            ReadinessScore = BuildReadinessScore(workspace, impact, resolutionPlan, validationGate),
            BlockerCount = impact?.BlockerCount ?? 0,
            BlockedPathCount = paths?.BlockedPathCount ?? 0,
            PlannedActionCount = resolutionPlan?.PlanItems.Count ?? 0,
            ValidationBlockedGateCount = validationGate?.BlockedGateCount ?? 0
        };

        summary.BriefingItems.Add(new DependencyOperatorBriefingItem
        {
            Order = 1,
            Area = "Graph state",
            Status = workspace?.CommercialStatus ?? "Waiting for graph",
            Priority = BuildPriority(summary.MissingNodeCount, summary.BlockerCount),
            Message = graph.Summary,
            OperatorNextStep = summary.MissingNodeCount == 0
                ? "Keep graph snapshot for route documentation and proceed to scenario validation."
                : "Review missing dependency nodes before running route validation."
        });

        summary.BriefingItems.Add(new DependencyOperatorBriefingItem
        {
            Order = 2,
            Area = "Impact state",
            Status = impact?.CommercialStatus ?? "Not prepared",
            Priority = summary.BlockerCount > 0 ? "Critical" : "Normal",
            Message = impact?.Summary ?? "Impact analysis is not available.",
            OperatorNextStep = summary.BlockerCount > 0
                ? "Resolve blocker dependencies first; they can prevent route or scenario loading."
                : "Use impact ranking to prioritize remaining provider and product repairs."
        });

        summary.BriefingItems.Add(new DependencyOperatorBriefingItem
        {
            Order = 3,
            Area = "Path state",
            Status = paths?.CommercialStatus ?? "Not prepared",
            Priority = summary.BlockedPathCount > 0 ? "High" : "Normal",
            Message = paths?.Summary ?? "Dependency path explorer is not available.",
            OperatorNextStep = summary.BlockedPathCount > 0
                ? "Open blocked paths and identify the earliest missing node in each chain."
                : "Path coverage is ready for documentation."
        });

        summary.BriefingItems.Add(new DependencyOperatorBriefingItem
        {
            Order = 4,
            Area = "Resolution state",
            Status = resolutionPlan?.CommercialStatus ?? "Not prepared",
            Priority = (resolutionPlan?.CriticalPlanCount ?? 0) > 0 ? "Critical" : "Normal",
            Message = resolutionPlan?.Summary ?? "Resolution plan is not available.",
            OperatorNextStep = summary.PlannedActionCount > 0
                ? "Execute plan items in priority order and rerun dependency scan after each provider repair group."
                : "No active repair plan is required for the current graph."
        });

        summary.BriefingItems.Add(new DependencyOperatorBriefingItem
        {
            Order = 5,
            Area = "Validation state",
            Status = validationGate?.CommercialStatus ?? "Not prepared",
            Priority = summary.ValidationBlockedGateCount > 0 ? "Critical" : "Normal",
            Message = validationGate?.Summary ?? "Validation gate is not available.",
            OperatorNextStep = summary.ValidationBlockedGateCount > 0
                ? "Do not mark route as ready until blocked validation gates are cleared."
                : "Validation gate can be used as the operator handoff checklist."
        });

        foreach (var provider in BuildProviderBriefing(graph, impact, resolutionPlan))
        {
            summary.ProviderBriefing.Add(provider);
        }

        foreach (var handoff in BuildHandoffChecklist(summary, validationGate))
        {
            summary.HandoffChecklist.Add(handoff);
        }

        summary.CriticalBriefingCount = summary.BriefingItems.Count(x => x.Priority == "Critical")
            + summary.ProviderBriefing.Count(x => x.Priority == "Critical")
            + summary.HandoffChecklist.Count(x => x.Status == "Blocked");
        summary.HighBriefingCount = summary.BriefingItems.Count(x => x.Priority == "High")
            + summary.ProviderBriefing.Count(x => x.Priority == "High")
            + summary.HandoffChecklist.Count(x => x.Status == "Warning");
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.Summary = $"Dependency operator briefing prepared: {summary.ReadinessScore:N0}/100 readiness, {summary.CriticalBriefingCount:N0} critical item(s), {summary.HighBriefingCount:N0} high-warning item(s).";

        return summary;
    }

    private static int BuildReadinessScore(
        DependencyGraphWorkspaceSummary? workspace,
        DependencyImpactAnalysisSummary? impact,
        DependencyResolutionPlanSummary? resolutionPlan,
        DependencyValidationGateSummary? validationGate)
    {
        var scores = new List<int>();
        if (workspace is not null) scores.Add(workspace.ReadinessScore);
        if (impact is not null) scores.Add(impact.ReadinessScore);
        if (resolutionPlan is not null) scores.Add(resolutionPlan.ReadinessAfterPlanScore);
        if (validationGate is not null) scores.Add(validationGate.OverallScore);
        if (scores.Count == 0) return 0;
        return Math.Max(0, Math.Min(100, (int)Math.Round(scores.Average())));
    }

    private static string BuildPriority(int missingNodeCount, int blockerCount)
    {
        if (blockerCount > 0) return "Critical";
        if (missingNodeCount > 0) return "High";
        return "Normal";
    }

    private static IEnumerable<DependencyProviderOperatorBriefingItem> BuildProviderBriefing(
        DependencyGraphResult graph,
        DependencyImpactAnalysisSummary? impact,
        DependencyResolutionPlanSummary? resolutionPlan)
    {
        var impactMap = (impact?.ProviderImpact ?? Enumerable.Empty<DependencyProviderImpactItem>())
            .GroupBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        var planMap = (resolutionPlan?.ProviderActions ?? Enumerable.Empty<DependencyProviderResolutionAction>())
            .GroupBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        var providers = graph.Nodes
            .Where(x => x.Kind == DependencyGraphNodeKind.Provider)
            .Select(x => x.Name)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Take(80);

        var order = 1;
        foreach (var provider in providers)
        {
            impactMap.TryGetValue(provider, out var impactItem);
            planMap.TryGetValue(provider, out var planItem);
            var missing = graph.Nodes.Count(x => x.Kind != DependencyGraphNodeKind.Provider
                && x.Status.Equals("Missing", StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.Provider, provider, StringComparison.OrdinalIgnoreCase));
            var critical = planItem?.CriticalItemCount ?? 0;
            var high = planItem?.HighItemCount ?? 0;

            if (missing == 0 && critical == 0 && high == 0 && (impactItem?.RiskScore ?? 0) < 50)
            {
                continue;
            }

            yield return new DependencyProviderOperatorBriefingItem
            {
                Order = order++,
                Provider = provider,
                MissingItemCount = missing,
                ImpactScore = impactItem?.RiskScore ?? 0,
                PlannedActionCount = planItem?.MissingItemCount ?? 0,
                Priority = critical > 0 ? "Critical" : high > 0 || missing > 0 ? "High" : "Normal",
                OperatorNote = BuildProviderNote(provider, missing, impactItem, planItem)
            };
        }
    }

    private static string BuildProviderNote(
        string provider,
        int missing,
        DependencyProviderImpactItem? impactItem,
        DependencyProviderResolutionAction? planItem)
    {
        if (planItem is not null) return planItem.OperatorNote;
        if (missing > 0) return $"Provider {provider} has {missing:N0} missing dependency node(s); create a provider-level repair task.";
        if (impactItem is not null) return $"Provider {provider} has impact score {impactItem.RiskScore:N0}; keep it in review list.";
        return $"Provider {provider} is ready for standard validation.";
    }

    private static IEnumerable<DependencyOperatorHandoffChecklistItem> BuildHandoffChecklist(
        DependencyOperatorBriefingSummary summary,
        DependencyValidationGateSummary? validationGate)
    {
        yield return new DependencyOperatorHandoffChecklistItem
        {
            Order = 1,
            Name = "Route graph snapshot",
            Status = summary.TotalNodes > 0 ? "Ready" : "Blocked",
            Evidence = $"{summary.TotalNodes:N0} node(s), {summary.TotalEdges:N0} edge(s)",
            RequiredAction = summary.TotalNodes > 0 ? "Attach graph summary to operator report." : "Build dependency graph first."
        };

        yield return new DependencyOperatorHandoffChecklistItem
        {
            Order = 2,
            Name = "Missing dependency review",
            Status = summary.MissingNodeCount == 0 ? "Ready" : "Warning",
            Evidence = $"{summary.MissingNodeCount:N0} missing node(s)",
            RequiredAction = summary.MissingNodeCount == 0 ? "No missing dependency review required." : "Confirm every missing node has a repair or manual review decision."
        };

        yield return new DependencyOperatorHandoffChecklistItem
        {
            Order = 3,
            Name = "Validation gate clearance",
            Status = summary.ValidationBlockedGateCount == 0 ? "Ready" : "Blocked",
            Evidence = validationGate?.CommercialStatus ?? "Validation gate not prepared",
            RequiredAction = summary.ValidationBlockedGateCount == 0 ? "Use gate result as final dependency checkpoint." : "Clear blocked validation gates before release handoff."
        };
    }

    private static string BuildCommercialStatus(DependencyOperatorBriefingSummary summary)
    {
        if (summary.CriticalBriefingCount > 0) return "Operator briefing blocked by critical dependency items";
        if (summary.HighBriefingCount > 0) return "Operator briefing requires dependency review";
        return "Operator briefing ready for commercial handoff";
    }
}

public sealed class DependencyOperatorBriefingSummary
{
    public DateTime GeneratedAtUtc { get; set; }
    public string RoutePath { get; set; } = string.Empty;
    public int TotalNodes { get; set; }
    public int TotalEdges { get; set; }
    public int MissingNodeCount { get; set; }
    public int ReadinessScore { get; set; }
    public int BlockerCount { get; set; }
    public int BlockedPathCount { get; set; }
    public int PlannedActionCount { get; set; }
    public int ValidationBlockedGateCount { get; set; }
    public int CriticalBriefingCount { get; set; }
    public int HighBriefingCount { get; set; }
    public string CommercialStatus { get; set; } = "Waiting for Dependency Graph";
    public string Summary { get; set; } = "Not prepared";
    public List<DependencyOperatorBriefingItem> BriefingItems { get; } = new();
    public List<DependencyProviderOperatorBriefingItem> ProviderBriefing { get; } = new();
    public List<DependencyOperatorHandoffChecklistItem> HandoffChecklist { get; } = new();

    public static DependencyOperatorBriefingSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for Dependency Graph",
        Summary = "Dependency operator briefing is not prepared."
    };
}

public sealed class DependencyOperatorBriefingItem
{
    public int Order { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string OperatorNextStep { get; set; } = string.Empty;
}

public sealed class DependencyProviderOperatorBriefingItem
{
    public int Order { get; set; }
    public string Provider { get; set; } = string.Empty;
    public int MissingItemCount { get; set; }
    public int ImpactScore { get; set; }
    public int PlannedActionCount { get; set; }
    public string Priority { get; set; } = string.Empty;
    public string OperatorNote { get; set; } = string.Empty;
}

public sealed class DependencyOperatorHandoffChecklistItem
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}
