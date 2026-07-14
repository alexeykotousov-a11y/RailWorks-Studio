using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC23.8 final readiness layer for the Dependency Intelligence Platform.
/// It does not rescan route content and uses only already prepared RC23 graph/workspace/impact/path/plan/gate/briefing summaries.
/// </summary>
public sealed class DependencyIntelligenceFreezeService
{
    public DependencyIntelligenceFreezeSummary Build(
        DependencyGraphResult graph,
        DependencyGraphWorkspaceSummary workspace,
        DependencyImpactAnalysisSummary impact,
        DependencyPathExplorerSummary paths,
        DependencyResolutionPlanSummary resolutionPlan,
        DependencyValidationGateSummary validationGate,
        DependencyOperatorBriefingSummary briefing)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return DependencyIntelligenceFreezeSummary.Empty;
        }

        var summary = new DependencyIntelligenceFreezeSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = graph.RoutePath,
            TotalNodes = graph.NodeCount,
            TotalEdges = graph.EdgeCount,
            MissingNodeCount = graph.MissingNodeCount,
            ProviderCount = graph.ProviderCount,
            ProductCount = graph.ProductCount,
            ScenarioCount = graph.ScenarioCount,
            BlockerCount = impact?.BlockerCount ?? 0,
            BlockedPathCount = paths?.BlockedPathCount ?? 0,
            PlannedActionCount = resolutionPlan?.PlanItems.Count ?? 0,
            ValidationBlockedGateCount = validationGate?.BlockedGateCount ?? 0,
            OperatorCriticalCount = briefing?.CriticalBriefingCount ?? 0,
            OperatorHighCount = briefing?.HighBriefingCount ?? 0
        };

        AddModule(summary, "Dependency Graph Engine", workspace?.ReadinessScore ?? 0, workspace?.CommercialStatus ?? "Not prepared", graph.Summary);
        AddModule(summary, "Impact Analysis Engine", impact?.ReadinessScore ?? 0, impact?.CommercialStatus ?? "Not prepared", impact?.Summary ?? "Impact analysis is not prepared.");
        AddModule(summary, "Path Explorer", paths?.AverageCoverageScore ?? 0, paths?.CommercialStatus ?? "Not prepared", paths?.Summary ?? "Path explorer is not prepared.");
        AddModule(summary, "Resolution Plan Engine", resolutionPlan?.ReadinessAfterPlanScore ?? 0, resolutionPlan?.CommercialStatus ?? "Not prepared", resolutionPlan?.Summary ?? "Resolution plan is not prepared.");
        AddModule(summary, "Validation Gate", validationGate?.OverallScore ?? 0, validationGate?.CommercialStatus ?? "Not prepared", validationGate?.Summary ?? "Validation gate is not prepared.");
        AddModule(summary, "Operator Briefing", briefing?.ReadinessScore ?? 0, briefing?.CommercialStatus ?? "Not prepared", briefing?.Summary ?? "Operator briefing is not prepared.");

        foreach (var item in BuildReleaseChecklist(summary, graph, impact, paths, resolutionPlan, validationGate, briefing))
        {
            summary.ReleaseChecklist.Add(item);
        }

        foreach (var item in BuildFreezeRisks(graph, impact, resolutionPlan, validationGate, briefing))
        {
            summary.FreezeRisks.Add(item);
        }

        foreach (var item in BuildHandoffPackage(summary, graph, workspace, impact, paths, resolutionPlan, validationGate, briefing))
        {
            summary.HandoffPackage.Add(item);
        }

        summary.ModuleAverageScore = summary.ModuleReadiness.Count == 0
            ? 0
            : (int)Math.Round(summary.ModuleReadiness.Average(x => x.Score));
        summary.ReleaseReadyItemCount = summary.ReleaseChecklist.Count(x => x.Status == "Ready");
        summary.ReleaseWarningItemCount = summary.ReleaseChecklist.Count(x => x.Status == "Warning");
        summary.ReleaseBlockedItemCount = summary.ReleaseChecklist.Count(x => x.Status == "Blocked");
        summary.CriticalRiskCount = summary.FreezeRisks.Count(x => x.Severity == "Critical");
        summary.HighRiskCount = summary.FreezeRisks.Count(x => x.Severity == "High");
        summary.CommercialFreezeScore = BuildCommercialFreezeScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.ExecutiveSummary = BuildExecutiveSummary(summary);

        return summary;
    }

    private static void AddModule(DependencyIntelligenceFreezeSummary summary, string name, int score, string status, string evidence)
    {
        summary.ModuleReadiness.Add(new DependencyIntelligenceModuleReadinessItem
        {
            Module = name,
            Score = Math.Max(0, Math.Min(100, score)),
            Status = string.IsNullOrWhiteSpace(status) ? "Not prepared" : status,
            Evidence = string.IsNullOrWhiteSpace(evidence) ? "No evidence prepared." : evidence
        });
    }

    private static IEnumerable<DependencyIntelligenceReleaseChecklistItem> BuildReleaseChecklist(
        DependencyIntelligenceFreezeSummary summary,
        DependencyGraphResult graph,
        DependencyImpactAnalysisSummary? impact,
        DependencyPathExplorerSummary? paths,
        DependencyResolutionPlanSummary? resolutionPlan,
        DependencyValidationGateSummary? validationGate,
        DependencyOperatorBriefingSummary? briefing)
    {
        yield return Checklist(1, "Graph model", graph.NodeCount > 0 && graph.Edges.Count > 0 || graph.NodeCount == 1,
            graph.NodeCount > 0,
            $"{graph.NodeCount:N0} node(s), {graph.EdgeCount:N0} edge(s).");

        yield return Checklist(2, "Missing dependency control", graph.MissingNodeCount == 0 || (resolutionPlan?.PlanItems.Count ?? 0) > 0,
            graph.MissingNodeCount >= 0,
            graph.MissingNodeCount == 0
                ? "No missing dependency nodes detected."
                : $"{graph.MissingNodeCount:N0} missing node(s), {(resolutionPlan?.PlanItems.Count ?? 0):N0} planned repair action(s).");

        yield return Checklist(3, "Impact visibility", impact is not null && impact.ProviderImpact.Count > 0 || graph.ProviderCount == 0,
            impact is not null,
            impact?.Summary ?? "Impact analysis was not prepared.");

        yield return Checklist(4, "Path diagnostics", paths is not null && paths.EdgeFlow.Count > 0 || graph.EdgeCount == 0,
            paths is not null,
            paths?.Summary ?? "Path explorer was not prepared.");

        yield return Checklist(5, "Resolution plan", graph.MissingNodeCount == 0 || (resolutionPlan?.PlanItems.Count ?? 0) > 0,
            resolutionPlan is not null,
            resolutionPlan?.Summary ?? "Resolution plan was not prepared.");

        yield return Checklist(6, "Validation gate", (validationGate?.BlockedGateCount ?? 0) == 0,
            validationGate is not null,
            validationGate?.Summary ?? "Validation gate was not prepared.");

        yield return Checklist(7, "Operator handoff", briefing is not null && briefing.HandoffChecklist.Count > 0,
            briefing is not null,
            briefing?.Summary ?? "Operator briefing was not prepared.");

        yield return Checklist(8, "Commercial freeze package", summary.TotalNodes > 0 && summary.ProviderCount >= 0 && summary.ProductCount >= 0,
            summary.TotalNodes > 0,
            "RC23 Dependency Intelligence Platform summary can be handed to the next release stage.");
    }

    private static DependencyIntelligenceReleaseChecklistItem Checklist(int order, string name, bool ready, bool hasEvidence, string evidence)
    {
        return new DependencyIntelligenceReleaseChecklistItem
        {
            Order = order,
            Name = name,
            Status = ready ? "Ready" : hasEvidence ? "Warning" : "Blocked",
            Evidence = evidence,
            OperatorAction = ready
                ? "Keep as release evidence."
                : hasEvidence
                    ? "Review before final route handoff."
                    : "Rebuild dependency intelligence data before release."
        };
    }

    private static IEnumerable<DependencyIntelligenceFreezeRiskItem> BuildFreezeRisks(
        DependencyGraphResult graph,
        DependencyImpactAnalysisSummary? impact,
        DependencyResolutionPlanSummary? resolutionPlan,
        DependencyValidationGateSummary? validationGate,
        DependencyOperatorBriefingSummary? briefing)
    {
        if (graph.MissingNodeCount > 0 && (resolutionPlan?.PlanItems.Count ?? 0) == 0)
        {
            yield return Risk(1, "Critical", "Missing dependencies without plan", "A route can remain unloadable if missing graph nodes are not planned for repair.");
        }

        if ((impact?.BlockerCount ?? 0) > 0)
        {
            yield return Risk(2, "Critical", "Dependency blockers detected", $"{impact!.BlockerCount:N0} blocker(s) can prevent route or scenario loading.");
        }

        if ((validationGate?.BlockedGateCount ?? 0) > 0)
        {
            yield return Risk(3, "Critical", "Validation gate blocked", $"{validationGate!.BlockedGateCount:N0} validation gate(s) remain blocked.");
        }

        if ((briefing?.CriticalBriefingCount ?? 0) > 0)
        {
            yield return Risk(4, "High", "Operator briefing contains critical items", $"{briefing!.CriticalBriefingCount:N0} critical briefing item(s) require operator attention.");
        }

        if (graph.EdgeCount == 0 && graph.NodeCount > 1)
        {
            yield return Risk(5, "High", "Graph has isolated nodes", "Dependency graph contains multiple nodes without dependency edges.");
        }

        if ((resolutionPlan?.ManualReviewCount ?? 0) > 0 && (resolutionPlan?.AutoResolvableCount ?? 0) == 0)
        {
            yield return Risk(6, "Medium", "Manual-only repair flow", "All resolution items require operator review; automatic assistance should remain disabled.");
        }
    }

    private static DependencyIntelligenceFreezeRiskItem Risk(int order, string severity, string title, string mitigation)
    {
        return new DependencyIntelligenceFreezeRiskItem
        {
            Order = order,
            Severity = severity,
            Title = title,
            Mitigation = mitigation
        };
    }

    private static IEnumerable<DependencyIntelligenceHandoffPackageItem> BuildHandoffPackage(
        DependencyIntelligenceFreezeSummary summary,
        DependencyGraphResult graph,
        DependencyGraphWorkspaceSummary? workspace,
        DependencyImpactAnalysisSummary? impact,
        DependencyPathExplorerSummary? paths,
        DependencyResolutionPlanSummary? resolutionPlan,
        DependencyValidationGateSummary? validationGate,
        DependencyOperatorBriefingSummary? briefing)
    {
        yield return Package(1, "Route dependency snapshot", graph.Summary, "Use as the primary RC23 graph evidence.");
        yield return Package(2, "Workspace readiness", workspace?.Summary ?? "Workspace summary is not prepared.", "Use for UI dashboard and KPI display.");
        yield return Package(3, "Impact analysis", impact?.Summary ?? "Impact summary is not prepared.", "Use to explain why a dependency is risky.");
        yield return Package(4, "Path explorer", paths?.Summary ?? "Path summary is not prepared.", "Use to explain dependency chains from source to missing node.");
        yield return Package(5, "Resolution plan", resolutionPlan?.Summary ?? "Resolution summary is not prepared.", "Use as operator repair queue.");
        yield return Package(6, "Validation gate", validationGate?.Summary ?? "Validation summary is not prepared.", "Use as release approval checkpoint.");
        yield return Package(7, "Operator briefing", briefing?.Summary ?? "Briefing summary is not prepared.", "Use as non-developer handoff summary.");
        yield return Package(8, "RC23 freeze status", summary.ExecutiveSummary, "Use as final RC23.8 Dependency Intelligence Platform note.");
    }

    private static DependencyIntelligenceHandoffPackageItem Package(int order, string name, string content, string usage)
    {
        return new DependencyIntelligenceHandoffPackageItem
        {
            Order = order,
            Name = name,
            Content = content,
            Usage = usage
        };
    }

    private static int BuildCommercialFreezeScore(DependencyIntelligenceFreezeSummary summary)
    {
        var score = summary.ModuleAverageScore;
        score -= summary.ReleaseBlockedItemCount * 12;
        score -= summary.ReleaseWarningItemCount * 4;
        score -= summary.CriticalRiskCount * 15;
        score -= summary.HighRiskCount * 7;
        score -= Math.Min(20, summary.MissingNodeCount / 5);
        return Math.Max(0, Math.Min(100, score));
    }

    private static string BuildCommercialStatus(DependencyIntelligenceFreezeSummary summary)
    {
        if (summary.ReleaseBlockedItemCount > 0 || summary.CriticalRiskCount > 0) return "Dependency intelligence freeze blocked";
        if (summary.ReleaseWarningItemCount > 0 || summary.HighRiskCount > 0) return "Dependency intelligence freeze requires review";
        if (summary.CommercialFreezeScore >= 85) return "Dependency intelligence freeze ready";
        return "Dependency intelligence freeze prepared";
    }

    private static string BuildExecutiveSummary(DependencyIntelligenceFreezeSummary summary)
    {
        return $"RC23.8 Dependency Intelligence Freeze prepared: {summary.CommercialFreezeScore:N0}/100 score, {summary.TotalNodes:N0} node(s), {summary.TotalEdges:N0} edge(s), {summary.MissingNodeCount:N0} missing node(s), {summary.CriticalRiskCount:N0} critical risk(s), {summary.ReleaseBlockedItemCount:N0} blocked checklist item(s).";
    }
}

public sealed class DependencyIntelligenceFreezeSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int TotalNodes { get; set; }
    public int TotalEdges { get; set; }
    public int MissingNodeCount { get; set; }
    public int ProviderCount { get; set; }
    public int ProductCount { get; set; }
    public int ScenarioCount { get; set; }
    public int BlockerCount { get; set; }
    public int BlockedPathCount { get; set; }
    public int PlannedActionCount { get; set; }
    public int ValidationBlockedGateCount { get; set; }
    public int OperatorCriticalCount { get; set; }
    public int OperatorHighCount { get; set; }
    public int ModuleAverageScore { get; set; }
    public int ReleaseReadyItemCount { get; set; }
    public int ReleaseWarningItemCount { get; set; }
    public int ReleaseBlockedItemCount { get; set; }
    public int CriticalRiskCount { get; set; }
    public int HighRiskCount { get; set; }
    public int CommercialFreezeScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string ExecutiveSummary { get; set; } = "Dependency Intelligence Freeze is not prepared.";
    public List<DependencyIntelligenceModuleReadinessItem> ModuleReadiness { get; } = new();
    public List<DependencyIntelligenceReleaseChecklistItem> ReleaseChecklist { get; } = new();
    public List<DependencyIntelligenceFreezeRiskItem> FreezeRisks { get; } = new();
    public List<DependencyIntelligenceHandoffPackageItem> HandoffPackage { get; } = new();

    public static DependencyIntelligenceFreezeSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for Dependency Graph",
        ExecutiveSummary = "Run route scan to prepare RC23.8 Dependency Intelligence Freeze."
    };
}

public sealed class DependencyIntelligenceModuleReadinessItem
{
    public string Module { get; set; } = string.Empty;
    public int Score { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string DisplayTitle => $"{Module} • {Score:N0}/100 • {Status}";
}

public sealed class DependencyIntelligenceReleaseChecklistItem
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public string DisplayTitle => $"{Order:N0}. {Status} • {Name}";
}

public sealed class DependencyIntelligenceFreezeRiskItem
{
    public int Order { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Mitigation { get; set; } = string.Empty;
    public string DisplayTitle => $"{Severity} • {Title}";
}

public sealed class DependencyIntelligenceHandoffPackageItem
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Usage { get; set; } = string.Empty;
    public string DisplayTitle => $"{Order:N0}. {Name}";
}
