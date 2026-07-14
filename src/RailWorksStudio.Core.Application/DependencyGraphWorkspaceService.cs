using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class DependencyGraphWorkspaceService
{
    public DependencyGraphWorkspaceSummary Build(DependencyGraphResult graph)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return DependencyGraphWorkspaceSummary.Empty;
        }

        var summary = new DependencyGraphWorkspaceSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            TotalNodes = graph.NodeCount,
            TotalEdges = graph.EdgeCount,
            MissingNodes = graph.MissingNodeCount,
            ProviderCount = graph.ProviderCount,
            ProductCount = graph.ProductCount,
            ScenarioCount = graph.ScenarioCount
        };

        foreach (var group in graph.Nodes.GroupBy(x => x.Kind).OrderByDescending(x => x.Count()).ThenBy(x => x.Key.ToString(), StringComparer.OrdinalIgnoreCase))
        {
            var missing = group.Count(x => IsMissing(x.Status));
            summary.KindSummary.Add(new DependencyGraphKindSummaryItem
            {
                Kind = group.Key.ToString(),
                NodeCount = group.Count(),
                MissingCount = missing,
                FoundCount = group.Count() - missing,
                CommercialStatus = missing > 0 ? "Needs review" : "Ready"
            });
        }

        foreach (var group in graph.Nodes.Where(x => !string.IsNullOrWhiteSpace(x.Provider)).GroupBy(x => x.Provider).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Take(60))
        {
            var products = group.Select(x => x.Product).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var missing = group.Count(x => IsMissing(x.Status));
            summary.ProviderSummary.Add(new DependencyGraphProviderSummaryItem
            {
                Provider = group.Key,
                NodeCount = group.Count(),
                ProductCount = products,
                MissingCount = missing,
                Status = missing > 0 ? "Incomplete" : "Resolved"
            });
        }

        var incoming = graph.Edges.GroupBy(x => x.ToNodeId).ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);
        var outgoing = graph.Edges.GroupBy(x => x.FromNodeId).ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);

        foreach (var node in graph.Nodes.OrderByDescending(x => GetDegree(x.Id, incoming, outgoing)).ThenBy(x => x.Depth).Take(80))
        {
            summary.VisualizationNodes.Add(new DependencyGraphVisualizationNode
            {
                Id = node.Id,
                Name = node.Name,
                Kind = node.Kind.ToString(),
                Status = node.Status,
                Depth = node.Depth,
                IncomingEdges = incoming.TryGetValue(node.Id, out var inCount) ? inCount : 0,
                OutgoingEdges = outgoing.TryGetValue(node.Id, out var outCount) ? outCount : 0,
                Provider = node.Provider,
                Product = node.Product,
                Blueprint = node.Blueprint
            });
        }

        foreach (var node in graph.Nodes.Where(x => IsMissing(x.Status)).OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase).Take(120))
        {
            summary.MissingDependencyReview.Add(new DependencyGraphMissingReviewItem
            {
                Provider = node.Provider,
                Product = node.Product,
                Blueprint = node.Blueprint,
                Kind = node.Kind.ToString(),
                NodeName = node.Name,
                RecommendedAction = BuildRecommendedAction(node)
            });
        }

        var missingRatio = graph.NodeCount == 0 ? 0 : (double)graph.MissingNodeCount / graph.NodeCount;
        summary.ReadinessScore = Math.Max(0, Math.Min(100, 100 - (int)Math.Round(missingRatio * 100)));
        summary.CommercialStatus = summary.MissingNodes == 0 ? "Dependency graph resolved" : "Dependency graph requires operator review";
        summary.Summary = $"Dependency workspace prepared: {summary.TotalNodes:N0} nodes, {summary.TotalEdges:N0} links, {summary.ReadinessScore:N0}/100 readiness.";
        return summary;
    }

    private static int GetDegree(string id, Dictionary<string, int> incoming, Dictionary<string, int> outgoing)
    {
        var degree = 0;
        if (incoming.TryGetValue(id, out var inCount)) degree += inCount;
        if (outgoing.TryGetValue(id, out var outCount)) degree += outCount;
        return degree;
    }

    private static bool IsMissing(string status) => string.Equals(status, "Missing", StringComparison.OrdinalIgnoreCase);

    private static string BuildRecommendedAction(DependencyGraphNode node)
    {
        if (node.Kind == DependencyGraphNodeKind.Provider) return "Install or enable missing provider package.";
        if (node.Kind == DependencyGraphNodeKind.Product) return "Check product folder inside provider.";
        if (!string.IsNullOrWhiteSpace(node.Provider) && !string.IsNullOrWhiteSpace(node.Product)) return "Resolve blueprint from indexed Assets library or recovery suggestions.";
        return "Review route dependency source and rerun scan.";
    }
}

public sealed class DependencyGraphWorkspaceSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public int TotalNodes { get; set; }
    public int TotalEdges { get; set; }
    public int ProviderCount { get; set; }
    public int ProductCount { get; set; }
    public int ScenarioCount { get; set; }
    public int MissingNodes { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Dependency workspace is not prepared.";
    public List<DependencyGraphKindSummaryItem> KindSummary { get; } = new();
    public List<DependencyGraphProviderSummaryItem> ProviderSummary { get; } = new();
    public List<DependencyGraphVisualizationNode> VisualizationNodes { get; } = new();
    public List<DependencyGraphMissingReviewItem> MissingDependencyReview { get; } = new();

    public static DependencyGraphWorkspaceSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for route scan",
        Summary = "Run route scan to prepare Dependency Intelligence workspace."
    };
}

public sealed class DependencyGraphKindSummaryItem
{
    public string Kind { get; set; } = string.Empty;
    public int NodeCount { get; set; }
    public int FoundCount { get; set; }
    public int MissingCount { get; set; }
    public string CommercialStatus { get; set; } = string.Empty;
}

public sealed class DependencyGraphProviderSummaryItem
{
    public string Provider { get; set; } = string.Empty;
    public int NodeCount { get; set; }
    public int ProductCount { get; set; }
    public int MissingCount { get; set; }
    public string Status { get; set; } = string.Empty;
}

public sealed class DependencyGraphVisualizationNode
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Depth { get; set; }
    public int IncomingEdges { get; set; }
    public int OutgoingEdges { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string DisplayName => $"{Kind} • {Name}";
    public string EdgeSummary => $"In: {IncomingEdges:N0} / Out: {OutgoingEdges:N0}";
}

public sealed class DependencyGraphMissingReviewItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string NodeName { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
}
