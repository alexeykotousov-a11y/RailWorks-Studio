using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class DependencyPathExplorerService
{
    public DependencyPathExplorerSummary Build(DependencyGraphResult graph)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return DependencyPathExplorerSummary.Empty;
        }

        var summary = new DependencyPathExplorerSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            TotalNodes = graph.NodeCount,
            TotalEdges = graph.EdgeCount
        };

        var nodeById = graph.Nodes.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        var outgoing = graph.Edges
            .GroupBy(x => x.FromNodeId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);
        var incoming = graph.Edges
            .GroupBy(x => x.ToNodeId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var missingNode in graph.Nodes
            .Where(x => IsMissing(x.Status))
            .OrderByDescending(x => incoming.TryGetValue(x.Id, out var edges) ? edges.Count : 0)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .Take(80))
        {
            var paths = FindRootPaths(missingNode.Id, nodeById, incoming, 6, 6);
            var bestPath = paths.FirstOrDefault() ?? DescribeNode(missingNode);
            var dependentCount = incoming.TryGetValue(missingNode.Id, out var directIncoming) ? directIncoming.Count : 0;

            summary.BlockedPaths.Add(new DependencyBlockedPathItem
            {
                TargetNode = missingNode.Name,
                Kind = missingNode.Kind.ToString(),
                Provider = missingNode.Provider,
                Product = missingNode.Product,
                Blueprint = missingNode.Blueprint,
                DirectDependentCount = dependentCount,
                Path = bestPath,
                RootCause = BuildRootCause(missingNode),
                RecommendedAction = BuildRecommendedAction(missingNode, dependentCount)
            });
        }

        foreach (var routeOrScenario in graph.Nodes
            .Where(x => x.Kind == DependencyGraphNodeKind.Route || x.Kind == DependencyGraphNodeKind.Scenario || x.Kind == DependencyGraphNodeKind.RouteSection)
            .OrderBy(x => x.Depth)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            var reachable = CountReachable(routeOrScenario.Id, outgoing, nodeById, 500);
            var missingReachable = reachable.Count(x => IsMissing(x.Status));
            var dependencyCount = Math.Max(0, reachable.Count - 1);

            summary.SourceCoverage.Add(new DependencySourceCoverageItem
            {
                SourceName = routeOrScenario.Name,
                SourceKind = routeOrScenario.Kind.ToString(),
                DependencyCount = dependencyCount,
                MissingDependencyCount = missingReachable,
                CoverageScore = dependencyCount == 0 ? 100 : Math.Max(0, 100 - (int)Math.Round((double)missingReachable / dependencyCount * 100)),
                Status = missingReachable == 0 ? "Resolved" : "Blocked"
            });
        }

        foreach (var edgeGroup in graph.Edges.GroupBy(x => x.Kind).OrderByDescending(x => x.Count()).ThenBy(x => x.Key.ToString(), StringComparer.OrdinalIgnoreCase))
        {
            summary.EdgeFlow.Add(new DependencyEdgeFlowItem
            {
                EdgeKind = edgeGroup.Key.ToString(),
                EdgeCount = edgeGroup.Count(),
                SourceNodeCount = edgeGroup.Select(x => x.FromNodeId).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                TargetNodeCount = edgeGroup.Select(x => x.ToNodeId).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                OperatorMeaning = BuildEdgeMeaning(edgeGroup.Key)
            });
        }

        summary.BlockedPathCount = summary.BlockedPaths.Count;
        summary.BlockedSourceCount = summary.SourceCoverage.Count(x => x.Status == "Blocked");
        summary.ResolvedSourceCount = summary.SourceCoverage.Count(x => x.Status == "Resolved");
        summary.AverageCoverageScore = summary.SourceCoverage.Count == 0 ? 100 : (int)Math.Round(summary.SourceCoverage.Average(x => x.CoverageScore));
        summary.CommercialStatus = summary.BlockedPathCount == 0 ? "No blocked dependency paths" : "Blocked dependency paths require review";
        summary.Summary = $"Dependency path explorer prepared: {summary.BlockedPathCount:N0} blocked path(s), {summary.SourceCoverage.Count:N0} source coverage item(s), average coverage {summary.AverageCoverageScore:N0}/100.";
        return summary;
    }

    private static List<string> FindRootPaths(
        string targetId,
        IReadOnlyDictionary<string, DependencyGraphNode> nodeById,
        IReadOnlyDictionary<string, List<DependencyGraphEdge>> incoming,
        int maxDepth,
        int maxPaths)
    {
        var results = new List<string>();
        var stack = new Stack<DependencyGraphNode>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Walk(string currentId, int depth)
        {
            if (results.Count >= maxPaths) return;
            if (!nodeById.TryGetValue(currentId, out var current)) return;
            if (!visited.Add(currentId)) return;

            stack.Push(current);
            var isRoot = current.Kind == DependencyGraphNodeKind.Route || !incoming.ContainsKey(currentId) || depth >= maxDepth;
            if (isRoot)
            {
                results.Add(string.Join("  →  ", stack.Select(DescribeNode)));
            }
            else
            {
                foreach (var edge in incoming[currentId].OrderBy(x => x.Kind.ToString(), StringComparer.OrdinalIgnoreCase).Take(12))
                {
                    Walk(edge.FromNodeId, depth + 1);
                }
            }

            stack.Pop();
            visited.Remove(currentId);
        }

        Walk(targetId, 0);
        return results;
    }

    private static List<DependencyGraphNode> CountReachable(
        string startId,
        IReadOnlyDictionary<string, List<DependencyGraphEdge>> outgoing,
        IReadOnlyDictionary<string, DependencyGraphNode> nodeById,
        int limit)
    {
        var result = new List<DependencyGraphNode>();
        var queue = new Queue<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        queue.Enqueue(startId);
        visited.Add(startId);

        while (queue.Count > 0 && result.Count < limit)
        {
            var currentId = queue.Dequeue();
            if (nodeById.TryGetValue(currentId, out var node)) result.Add(node);
            if (!outgoing.TryGetValue(currentId, out var edges)) continue;

            foreach (var edge in edges)
            {
                if (visited.Add(edge.ToNodeId)) queue.Enqueue(edge.ToNodeId);
            }
        }

        return result;
    }

    private static string BuildRootCause(DependencyGraphNode node)
    {
        if (!string.IsNullOrWhiteSpace(node.Provider) && !string.IsNullOrWhiteSpace(node.Product))
        {
            return $"Missing blueprint reference in {node.Provider}/{node.Product}.";
        }

        if (!string.IsNullOrWhiteSpace(node.Provider)) return $"Provider node requires review: {node.Provider}.";
        return "Dependency graph node is unresolved and needs source review.";
    }

    private static string BuildRecommendedAction(DependencyGraphNode node, int dependentCount)
    {
        var dependencyText = dependentCount == 1 ? "1 direct dependent" : $"{dependentCount:N0} direct dependents";
        if (!string.IsNullOrWhiteSpace(node.Provider) && !string.IsNullOrWhiteSpace(node.Product))
        {
            return $"Install, repair, or remap {node.Provider}/{node.Product}; affected graph links: {dependencyText}.";
        }

        return $"Review dependency source and rerun scan; affected graph links: {dependencyText}.";
    }

    private static string BuildEdgeMeaning(DependencyGraphEdgeKind kind)
    {
        if (kind == DependencyGraphEdgeKind.Contains) return "Hierarchy link between route, scenario, provider, and product nodes.";
        if (kind == DependencyGraphEdgeKind.Requires) return "Package-level requirement from product to blueprint node.";
        if (kind == DependencyGraphEdgeKind.Uses) return "Route or scenario content directly uses a blueprint.";
        return "Reference link discovered by the dependency scanner.";
    }

    private static string DescribeNode(DependencyGraphNode node) => $"{node.Kind}: {node.Name}";

    private static bool IsMissing(string status) => string.Equals(status, "Missing", StringComparison.OrdinalIgnoreCase);
}

public sealed class DependencyPathExplorerSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public int TotalNodes { get; set; }
    public int TotalEdges { get; set; }
    public int BlockedPathCount { get; set; }
    public int BlockedSourceCount { get; set; }
    public int ResolvedSourceCount { get; set; }
    public int AverageCoverageScore { get; set; } = 100;
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Dependency path explorer is not prepared.";
    public List<DependencyBlockedPathItem> BlockedPaths { get; } = new();
    public List<DependencySourceCoverageItem> SourceCoverage { get; } = new();
    public List<DependencyEdgeFlowItem> EdgeFlow { get; } = new();

    public static DependencyPathExplorerSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for Dependency Graph",
        Summary = "Run route scan to prepare Dependency Path Explorer."
    };
}

public sealed class DependencyBlockedPathItem
{
    public string TargetNode { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public int DirectDependentCount { get; set; }
    public string Path { get; set; } = string.Empty;
    public string RootCause { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
}

public sealed class DependencySourceCoverageItem
{
    public string SourceName { get; set; } = string.Empty;
    public string SourceKind { get; set; } = string.Empty;
    public int DependencyCount { get; set; }
    public int MissingDependencyCount { get; set; }
    public int CoverageScore { get; set; }
    public string Status { get; set; } = string.Empty;
}

public sealed class DependencyEdgeFlowItem
{
    public string EdgeKind { get; set; } = string.Empty;
    public int EdgeCount { get; set; }
    public int SourceNodeCount { get; set; }
    public int TargetNodeCount { get; set; }
    public string OperatorMeaning { get; set; } = string.Empty;
}
