using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class DependencyResolutionPlanService
{
    public DependencyResolutionPlanSummary Build(DependencyGraphResult graph, DependencyImpactAnalysisSummary impact, DependencyPathExplorerSummary paths)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return DependencyResolutionPlanSummary.Empty;
        }

        var summary = new DependencyResolutionPlanSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            TotalNodes = graph.NodeCount,
            TotalEdges = graph.EdgeCount,
            MissingNodeCount = graph.MissingNodeCount
        };

        var incoming = graph.Edges
            .GroupBy(x => x.ToNodeId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);

        var outgoing = graph.Edges
            .GroupBy(x => x.FromNodeId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);

        var blockerIndex = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (impact is not null)
        {
            foreach (var blocker in impact.Blockers)
            {
                blockerIndex.Add(BuildIdentity(blocker.Provider, blocker.Product, blocker.Blueprint));
            }
        }

        var blockedPathIndex = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (paths is not null)
        {
            foreach (var path in paths.BlockedPaths)
            {
                blockedPathIndex.Add(BuildIdentity(path.Provider, path.Product, path.Blueprint));
            }
        }

        var planNumber = 1;
        foreach (var node in graph.Nodes
            .Where(x => IsMissing(x.Status))
            .OrderByDescending(x => ScoreNode(x, incoming, outgoing, blockerIndex, blockedPathIndex))
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .Take(150))
        {
            var directDependents = incoming.TryGetValue(node.Id, out var inCount) ? inCount : 0;
            var requiredBy = outgoing.TryGetValue(node.Id, out var outCount) ? outCount : 0;
            var identity = BuildIdentity(node.Provider, node.Product, node.Blueprint);
            var isBlocker = blockerIndex.Contains(identity);
            var hasBlockedPath = blockedPathIndex.Contains(identity);
            var score = ScoreNode(node, incoming, outgoing, blockerIndex, blockedPathIndex);

            summary.PlanItems.Add(new DependencyResolutionPlanItem
            {
                Priority = planNumber++,
                Provider = node.Provider,
                Product = node.Product,
                Blueprint = node.Blueprint,
                Kind = node.Kind.ToString(),
                NodeName = node.Name,
                DirectDependentCount = directDependents,
                RequiredByCount = requiredBy,
                PriorityScore = score,
                PriorityLevel = BuildPriorityLevel(score),
                ResolutionMode = BuildResolutionMode(node, isBlocker, hasBlockedPath),
                OperatorAction = BuildOperatorAction(node, directDependents, isBlocker, hasBlockedPath),
                ValidationStep = BuildValidationStep(node),
                SafeToAutoResolve = IsSafeToAutoResolve(node, directDependents, score)
            });
        }

        foreach (var providerGroup in summary.PlanItems
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider))
            .GroupBy(x => x.Provider)
            .OrderByDescending(x => x.Sum(y => y.PriorityScore))
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Take(80))
        {
            var critical = providerGroup.Count(x => x.PriorityLevel == "Critical");
            var high = providerGroup.Count(x => x.PriorityLevel == "High");
            var packageCount = providerGroup.Select(x => x.Product).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();

            summary.ProviderActions.Add(new DependencyProviderResolutionAction
            {
                Provider = providerGroup.Key,
                ProductCount = packageCount,
                MissingItemCount = providerGroup.Count(),
                CriticalItemCount = critical,
                HighItemCount = high,
                ActionGroup = BuildProviderActionGroup(critical, high, packageCount),
                OperatorNote = BuildProviderOperatorNote(providerGroup.Key, providerGroup.Count(), critical, high)
            });
        }

        foreach (var productGroup in summary.PlanItems
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider) && !string.IsNullOrWhiteSpace(x.Product))
            .GroupBy(x => x.Provider + "|" + x.Product, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Sum(y => y.PriorityScore))
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Take(120))
        {
            var first = productGroup.First();
            summary.ProductActions.Add(new DependencyProductResolutionAction
            {
                Provider = first.Provider,
                Product = first.Product,
                MissingBlueprintCount = productGroup.Count(),
                CriticalBlueprintCount = productGroup.Count(x => x.PriorityLevel == "Critical"),
                HighestPriorityScore = productGroup.Max(x => x.PriorityScore),
                ResolutionHint = BuildProductResolutionHint(first.Provider, first.Product, productGroup.Count())
            });
        }

        summary.CriticalPlanCount = summary.PlanItems.Count(x => x.PriorityLevel == "Critical");
        summary.HighPlanCount = summary.PlanItems.Count(x => x.PriorityLevel == "High");
        summary.AutoResolvableCount = summary.PlanItems.Count(x => x.SafeToAutoResolve);
        summary.ManualReviewCount = summary.PlanItems.Count - summary.AutoResolvableCount;
        summary.ReadinessAfterPlanScore = graph.NodeCount == 0 ? 0 : Math.Max(0, Math.Min(100, 100 - (int)Math.Round((double)summary.ManualReviewCount / graph.NodeCount * 100)));
        summary.CommercialStatus = summary.PlanItems.Count == 0 ? "No dependency resolution required" : "Dependency resolution plan prepared";
        summary.Summary = $"Dependency resolution plan prepared: {summary.PlanItems.Count:N0} item(s), {summary.CriticalPlanCount:N0} critical, {summary.HighPlanCount:N0} high, {summary.AutoResolvableCount:N0} safe auto-resolution candidate(s).";
        return summary;
    }

    private static int ScoreNode(
        DependencyGraphNode node,
        IReadOnlyDictionary<string, int> incoming,
        IReadOnlyDictionary<string, int> outgoing,
        ISet<string> blockerIndex,
        ISet<string> blockedPathIndex)
    {
        var directDependents = incoming.TryGetValue(node.Id, out var inCount) ? inCount : 0;
        var requiredBy = outgoing.TryGetValue(node.Id, out var outCount) ? outCount : 0;
        var score = 25 + Math.Min(40, directDependents * 8) + Math.Min(10, requiredBy * 2);
        var identity = BuildIdentity(node.Provider, node.Product, node.Blueprint);
        if (blockerIndex.Contains(identity)) score += 20;
        if (blockedPathIndex.Contains(identity)) score += 15;
        if (node.Kind == DependencyGraphNodeKind.TrackRule || node.Kind == DependencyGraphNodeKind.Signal) score += 15;
        if (node.Kind == DependencyGraphNodeKind.RollingStock) score += 10;
        if (node.Kind == DependencyGraphNodeKind.Provider || node.Kind == DependencyGraphNodeKind.Product) score += 10;
        return Math.Max(0, Math.Min(100, score));
    }

    private static string BuildPriorityLevel(int score)
    {
        if (score >= 80) return "Critical";
        if (score >= 60) return "High";
        if (score >= 40) return "Medium";
        return "Low";
    }

    private static string BuildResolutionMode(DependencyGraphNode node, bool isBlocker, bool hasBlockedPath)
    {
        if (isBlocker || hasBlockedPath) return "Blocker-first repair";
        if (node.Kind == DependencyGraphNodeKind.Provider) return "Provider installation";
        if (node.Kind == DependencyGraphNodeKind.Product) return "Product package repair";
        if (node.Kind == DependencyGraphNodeKind.TrackRule) return "Track rule recovery";
        if (node.Kind == DependencyGraphNodeKind.Signal) return "Signal package recovery";
        if (node.Kind == DependencyGraphNodeKind.RollingStock) return "Rolling stock package recovery";
        return "Blueprint recovery";
    }

    private static string BuildOperatorAction(DependencyGraphNode node, int directDependents, bool isBlocker, bool hasBlockedPath)
    {
        var affected = directDependents == 1 ? "1 dependent link" : $"{directDependents:N0} dependent links";
        if (isBlocker || hasBlockedPath)
        {
            return $"Resolve this dependency before lower-priority items; it blocks {affected}.";
        }

        if (!string.IsNullOrWhiteSpace(node.Provider) && !string.IsNullOrWhiteSpace(node.Product))
        {
            return $"Install, restore, or remap {node.Provider}/{node.Product}; affected graph links: {affected}.";
        }

        return $"Review unresolved graph node and rerun route scan; affected graph links: {affected}.";
    }

    private static string BuildValidationStep(DependencyGraphNode node)
    {
        if (!string.IsNullOrWhiteSpace(node.Blueprint)) return "Rerun dependency scan and confirm blueprint node changes from Missing to Found.";
        if (node.Kind == DependencyGraphNodeKind.Provider) return "Rerun scan and confirm provider node no longer appears as missing.";
        if (node.Kind == DependencyGraphNodeKind.Product) return "Rerun scan and confirm product node no longer appears as missing.";
        return "Rerun scan and check dependency graph readiness score.";
    }

    private static bool IsSafeToAutoResolve(DependencyGraphNode node, int directDependents, int score)
    {
        if (score >= 80) return false;
        if (directDependents > 3) return false;
        if (node.Kind == DependencyGraphNodeKind.TrackRule || node.Kind == DependencyGraphNodeKind.Signal) return false;
        return !string.IsNullOrWhiteSpace(node.Provider) && !string.IsNullOrWhiteSpace(node.Product) && !string.IsNullOrWhiteSpace(node.Blueprint);
    }

    private static string BuildProviderActionGroup(int critical, int high, int packageCount)
    {
        if (critical > 0) return "Install/repair provider first";
        if (high > 0) return "Resolve high-impact products";
        if (packageCount > 1) return "Batch product review";
        return "Standard provider review";
    }

    private static string BuildProviderOperatorNote(string provider, int total, int critical, int high)
    {
        if (critical > 0) return $"{provider} contains {critical:N0} critical missing dependency item(s); repair before scenario validation.";
        if (high > 0) return $"{provider} contains {high:N0} high-priority missing dependency item(s).";
        return $"{provider} contains {total:N0} missing dependency item(s) suitable for normal review.";
    }

    private static string BuildProductResolutionHint(string provider, string product, int missingCount)
    {
        var text = missingCount == 1 ? "1 missing blueprint" : $"{missingCount:N0} missing blueprints";
        return $"Check package {provider}/{product}; {text} in dependency graph.";
    }

    private static string BuildIdentity(string provider, string product, string blueprint)
    {
        return $"{provider}|{product}|{(blueprint ?? string.Empty).Replace('/', '\\').Trim()}";
    }

    private static bool IsMissing(string status) => string.Equals(status, "Missing", StringComparison.OrdinalIgnoreCase);
}

public sealed class DependencyResolutionPlanSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public int TotalNodes { get; set; }
    public int TotalEdges { get; set; }
    public int MissingNodeCount { get; set; }
    public int CriticalPlanCount { get; set; }
    public int HighPlanCount { get; set; }
    public int AutoResolvableCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int ReadinessAfterPlanScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Dependency resolution plan is not prepared.";
    public List<DependencyResolutionPlanItem> PlanItems { get; } = new();
    public List<DependencyProviderResolutionAction> ProviderActions { get; } = new();
    public List<DependencyProductResolutionAction> ProductActions { get; } = new();

    public static DependencyResolutionPlanSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for Dependency Graph",
        Summary = "Run route scan to prepare Dependency Resolution Plan."
    };
}

public sealed class DependencyResolutionPlanItem
{
    public int Priority { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string NodeName { get; set; } = string.Empty;
    public int DirectDependentCount { get; set; }
    public int RequiredByCount { get; set; }
    public int PriorityScore { get; set; }
    public string PriorityLevel { get; set; } = string.Empty;
    public string ResolutionMode { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public string ValidationStep { get; set; } = string.Empty;
    public bool SafeToAutoResolve { get; set; }
    public string DisplayTitle => $"#{Priority} {PriorityLevel} • {Kind} • {NodeName}";
}

public sealed class DependencyProviderResolutionAction
{
    public string Provider { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int MissingItemCount { get; set; }
    public int CriticalItemCount { get; set; }
    public int HighItemCount { get; set; }
    public string ActionGroup { get; set; } = string.Empty;
    public string OperatorNote { get; set; } = string.Empty;
}

public sealed class DependencyProductResolutionAction
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int MissingBlueprintCount { get; set; }
    public int CriticalBlueprintCount { get; set; }
    public int HighestPriorityScore { get; set; }
    public string ResolutionHint { get; set; } = string.Empty;
}
