using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class DependencyImpactAnalysisService
{
    public DependencyImpactAnalysisSummary Build(DependencyGraphResult graph)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return DependencyImpactAnalysisSummary.Empty;
        }

        var summary = new DependencyImpactAnalysisSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            TotalNodes = graph.NodeCount,
            TotalEdges = graph.EdgeCount
        };

        var incoming = graph.Edges.GroupBy(x => x.ToNodeId).ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);
        var outgoing = graph.Edges.GroupBy(x => x.FromNodeId).ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);
        var nodeById = graph.Nodes.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        var missingIds = graph.Nodes.Where(x => IsMissing(x.Status)).Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var provider in graph.Nodes.Where(x => x.Kind == DependencyGraphNodeKind.Provider).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            var productIds = graph.Edges
                .Where(x => x.FromNodeId.Equals(provider.Id, StringComparison.OrdinalIgnoreCase) && x.Kind == DependencyGraphEdgeKind.Contains)
                .Select(x => x.ToNodeId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var blueprintIds = graph.Edges
                .Where(x => productIds.Contains(x.FromNodeId, StringComparer.OrdinalIgnoreCase))
                .Select(x => x.ToNodeId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var missing = blueprintIds.Count(x => missingIds.Contains(x));
            var riskScore = CalculateProviderRisk(productIds.Count, blueprintIds.Count, missing);
            summary.ProviderImpact.Add(new DependencyProviderImpactItem
            {
                Provider = provider.Name,
                ProductCount = productIds.Count,
                BlueprintCount = blueprintIds.Count,
                MissingBlueprintCount = missing,
                RiskScore = riskScore,
                RiskLevel = ToRiskLevel(riskScore),
                OperatorNote = BuildProviderNote(provider.Name, productIds.Count, blueprintIds.Count, missing)
            });
        }

        foreach (var node in graph.Nodes.Where(x => x.Kind != DependencyGraphNodeKind.Route).OrderByDescending(x => GetDegree(x.Id, incoming, outgoing)).ThenBy(x => x.Depth).Take(120))
        {
            var inCount = incoming.TryGetValue(node.Id, out var i) ? i : 0;
            var outCount = outgoing.TryGetValue(node.Id, out var o) ? o : 0;
            var riskScore = CalculateNodeRisk(node, inCount, outCount);
            summary.CriticalNodes.Add(new DependencyCriticalNodeItem
            {
                NodeName = node.Name,
                Kind = node.Kind.ToString(),
                Provider = node.Provider,
                Product = node.Product,
                Blueprint = node.Blueprint,
                Status = node.Status,
                IncomingEdges = inCount,
                OutgoingEdges = outCount,
                RiskScore = riskScore,
                RiskLevel = ToRiskLevel(riskScore),
                Reason = BuildNodeReason(node, inCount, outCount)
            });
        }

        foreach (var missingNode in graph.Nodes.Where(x => IsMissing(x.Status)).OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase).Take(150))
        {
            var directDependents = graph.Edges.Count(x => x.ToNodeId.Equals(missingNode.Id, StringComparison.OrdinalIgnoreCase));
            summary.Blockers.Add(new DependencyBlockerItem
            {
                Provider = missingNode.Provider,
                Product = missingNode.Product,
                Blueprint = missingNode.Blueprint,
                Kind = missingNode.Kind.ToString(),
                DirectDependentCount = directDependents,
                ImpactLevel = directDependents >= 3 ? "High" : directDependents >= 1 ? "Medium" : "Low",
                RecommendedAction = BuildBlockerAction(missingNode, directDependents)
            });
        }

        summary.HighRiskProviderCount = summary.ProviderImpact.Count(x => x.RiskLevel == "High" || x.RiskLevel == "Critical");
        summary.HighRiskNodeCount = summary.CriticalNodes.Count(x => x.RiskLevel == "High" || x.RiskLevel == "Critical");
        summary.BlockerCount = summary.Blockers.Count;
        summary.AverageProviderRisk = summary.ProviderImpact.Count == 0 ? 0 : (int)Math.Round(summary.ProviderImpact.Average(x => x.RiskScore));
        summary.ReadinessScore = Math.Max(0, Math.Min(100, 100 - summary.AverageProviderRisk - Math.Min(35, summary.BlockerCount * 2)));
        summary.CommercialStatus = summary.BlockerCount == 0 ? "No dependency blockers detected" : "Dependency impact review required";
        summary.Summary = $"Dependency impact analysis prepared: {summary.ProviderImpact.Count:N0} provider(s), {summary.CriticalNodes.Count:N0} critical node(s), {summary.BlockerCount:N0} blocker(s), readiness {summary.ReadinessScore:N0}/100.";
        return summary;
    }

    private static int CalculateProviderRisk(int products, int blueprints, int missing)
    {
        if (blueprints <= 0) return products > 0 ? 10 : 0;
        var missingPercent = (int)Math.Round((double)missing / blueprints * 100);
        var sizePenalty = blueprints >= 100 ? 10 : blueprints >= 40 ? 6 : blueprints >= 15 ? 3 : 0;
        return Math.Max(0, Math.Min(100, missingPercent + sizePenalty));
    }

    private static int CalculateNodeRisk(DependencyGraphNode node, int incoming, int outgoing)
    {
        var score = incoming * 8 + outgoing * 4 + node.Depth;
        if (IsMissing(node.Status)) score += 45;
        if (node.Kind == DependencyGraphNodeKind.Provider || node.Kind == DependencyGraphNodeKind.Product) score += 10;
        return Math.Max(0, Math.Min(100, score));
    }

    private static int GetDegree(string id, Dictionary<string, int> incoming, Dictionary<string, int> outgoing)
    {
        var degree = 0;
        if (incoming.TryGetValue(id, out var inCount)) degree += inCount;
        if (outgoing.TryGetValue(id, out var outCount)) degree += outCount;
        return degree;
    }

    private static string ToRiskLevel(int score)
    {
        if (score >= 80) return "Critical";
        if (score >= 55) return "High";
        if (score >= 25) return "Medium";
        return "Low";
    }

    private static string BuildProviderNote(string provider, int products, int blueprints, int missing)
    {
        if (missing > 0) return $"{provider}: resolve {missing:N0} missing blueprint(s) across {products:N0} product(s).";
        if (blueprints > 0) return $"{provider}: dependency coverage looks resolved for {blueprints:N0} blueprint reference(s).";
        return $"{provider}: provider detected without resolved blueprint references.";
    }

    private static string BuildNodeReason(DependencyGraphNode node, int incoming, int outgoing)
    {
        if (IsMissing(node.Status)) return "Missing dependency blocks one or more graph paths.";
        if (incoming + outgoing >= 8) return "High-connectivity dependency; changes can affect multiple route or scenario references.";
        if (node.Kind == DependencyGraphNodeKind.Provider || node.Kind == DependencyGraphNodeKind.Product) return "Provider/product aggregation node used by multiple blueprint references.";
        return "Dependency is included for operator visibility and future graph visualization.";
    }

    private static string BuildBlockerAction(DependencyGraphNode node, int directDependents)
    {
        if (!string.IsNullOrWhiteSpace(node.Provider) && !string.IsNullOrWhiteSpace(node.Product))
        {
            return $"Install or repair {node.Provider}/{node.Product}; direct dependent references: {directDependents:N0}.";
        }

        return "Review missing graph node and rerun route scan after recovery.";
    }

    private static bool IsMissing(string status) => string.Equals(status, "Missing", StringComparison.OrdinalIgnoreCase);
}

public sealed class DependencyImpactAnalysisSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public int TotalNodes { get; set; }
    public int TotalEdges { get; set; }
    public int HighRiskProviderCount { get; set; }
    public int HighRiskNodeCount { get; set; }
    public int BlockerCount { get; set; }
    public int AverageProviderRisk { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Dependency impact analysis is not prepared.";
    public List<DependencyProviderImpactItem> ProviderImpact { get; } = new();
    public List<DependencyCriticalNodeItem> CriticalNodes { get; } = new();
    public List<DependencyBlockerItem> Blockers { get; } = new();

    public static DependencyImpactAnalysisSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for Dependency Graph",
        Summary = "Run route scan to prepare Dependency Impact Analysis."
    };
}

public sealed class DependencyProviderImpactItem
{
    public string Provider { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int BlueprintCount { get; set; }
    public int MissingBlueprintCount { get; set; }
    public int RiskScore { get; set; }
    public string RiskLevel { get; set; } = string.Empty;
    public string OperatorNote { get; set; } = string.Empty;
}

public sealed class DependencyCriticalNodeItem
{
    public string NodeName { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int IncomingEdges { get; set; }
    public int OutgoingEdges { get; set; }
    public int RiskScore { get; set; }
    public string RiskLevel { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class DependencyBlockerItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public int DirectDependentCount { get; set; }
    public string ImpactLevel { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
}
