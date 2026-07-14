using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class DependencyGraphEngineService
{
    private readonly BlueprintDependencyEngine _blueprintDependencyEngine = new();

    public DependencyGraphResult Build(string routePath, AssetDatabaseIndex index, IReadOnlyCollection<AssetItem>? knownMissingAssets = null)
    {
        var graph = new DependencyGraphResult
        {
            RoutePath = routePath ?? string.Empty,
            BuiltAtUtc = DateTime.UtcNow
        };

        var routeName = string.IsNullOrWhiteSpace(routePath)
            ? "Route"
            : Path.GetFileName(routePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        var routeNode = AddNode(graph, "route", routeName, DependencyGraphNodeKind.Route, routePath ?? string.Empty, "Root", 0);

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            graph.Summary = "Dependency Graph is waiting for a valid route selection.";
            return FinalizeGraph(graph);
        }

        var missingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (knownMissingAssets is not null)
        {
            foreach (var item in knownMissingAssets)
            {
                missingKeys.Add(MakeAssetKey(item.Provider, item.Product, item.Blueprint));
            }
        }

        var scenarioRoot = Path.Combine(routePath, "Scenarios");
        if (Directory.Exists(scenarioRoot))
        {
            foreach (var scenarioPath in FileSystemSafety.EnumerateDirectories(scenarioRoot).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                var scenarioName = Path.GetFileName(scenarioPath);
                var scenarioNode = AddNode(graph, "scenario:" + scenarioName, scenarioName, DependencyGraphNodeKind.Scenario, scenarioPath, "Detected", 1);
                AddEdge(graph, routeNode.Id, scenarioNode.Id, DependencyGraphEdgeKind.Contains, "Route contains scenario");
            }
        }

        var routeGraph = _blueprintDependencyEngine.Build(routePath);
        foreach (var dependency in routeGraph.Dependencies
            .OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase))
        {
            var sourceNode = ResolveSourceNode(graph, routeNode, routePath, dependency.SourceFile);
            var providerNode = AddNode(graph, "provider:" + dependency.Provider, dependency.Provider, DependencyGraphNodeKind.Provider, string.Empty, "Referenced", 1);
            var productNode = AddNode(graph, "product:" + dependency.Provider + "|" + dependency.Product, dependency.Product, DependencyGraphNodeKind.Product, string.Empty, "Referenced", 2, dependency.Provider, dependency.Product);

            AddEdge(graph, sourceNode.Id, providerNode.Id, DependencyGraphEdgeKind.References, ToRelative(routePath, dependency.SourceFile));
            AddEdge(graph, providerNode.Id, productNode.Id, DependencyGraphEdgeKind.Contains, "Provider contains product");

            var resolved = TryResolve(index, dependency, out var resolvedPath);
            var status = resolved ? "Found" : "Missing";
            if (!resolved && !missingKeys.Contains(dependency.Identity))
            {
                status = "Missing";
            }

            var kind = ClassifyNodeKind(dependency.Blueprint);
            var blueprintId = "blueprint:" + dependency.Identity;
            var blueprintNode = AddNode(graph, blueprintId, Path.GetFileNameWithoutExtension(dependency.Blueprint), kind, resolvedPath, status, 3, dependency.Provider, dependency.Product, NormalizePath(dependency.Blueprint));
            AddEdge(graph, productNode.Id, blueprintNode.Id, DependencyGraphEdgeKind.Requires, "Product requires blueprint");
            AddEdge(graph, sourceNode.Id, blueprintNode.Id, DependencyGraphEdgeKind.Uses, ToRelative(routePath, dependency.SourceFile));
        }

        return FinalizeGraph(graph);
    }

    private static DependencyGraphNode ResolveSourceNode(DependencyGraphResult graph, DependencyGraphNode routeNode, string routePath, string sourceFile)
    {
        var relative = ToRelative(routePath, sourceFile);
        if (relative.StartsWith("Scenarios" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || relative.StartsWith("Scenarios" + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            var parts = relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                var scenarioNode = AddNode(graph, "scenario:" + parts[1], parts[1], DependencyGraphNodeKind.Scenario, Path.Combine(routePath, "Scenarios", parts[1]), "Referenced", 1);
                AddEdge(graph, routeNode.Id, scenarioNode.Id, DependencyGraphEdgeKind.Contains, "Route contains scenario");
                return scenarioNode;
            }
        }

        var category = ClassifyRouteSource(relative);
        var sourceNode = AddNode(graph, "route-section:" + category, category, DependencyGraphNodeKind.RouteSection, string.Empty, "Referenced", 1);
        AddEdge(graph, routeNode.Id, sourceNode.Id, DependencyGraphEdgeKind.Contains, "Route contains section");
        return sourceNode;
    }

    private static DependencyGraphResult FinalizeGraph(DependencyGraphResult graph)
    {
        graph.NodeCount = graph.Nodes.Count;
        graph.EdgeCount = graph.Edges.Count;
        graph.MissingNodeCount = graph.Nodes.Count(x => x.Status.Equals("Missing", StringComparison.OrdinalIgnoreCase));
        graph.ProviderCount = graph.Nodes.Count(x => x.Kind == DependencyGraphNodeKind.Provider);
        graph.ProductCount = graph.Nodes.Count(x => x.Kind == DependencyGraphNodeKind.Product);
        graph.ScenarioCount = graph.Nodes.Count(x => x.Kind == DependencyGraphNodeKind.Scenario);
        graph.Summary = $"Dependency Graph built: {graph.NodeCount:N0} node(s), {graph.EdgeCount:N0} edge(s), {graph.ProviderCount:N0} provider(s), {graph.ProductCount:N0} product(s), {graph.MissingNodeCount:N0} missing node(s).";
        return graph;
    }

    private static DependencyGraphNode AddNode(
        DependencyGraphResult graph,
        string id,
        string name,
        DependencyGraphNodeKind kind,
        string sourcePath,
        string status,
        int depth,
        string provider = "",
        string product = "",
        string blueprint = "")
    {
        if (graph.NodeIndex.TryGetValue(id, out var existing))
        {
            if (existing.Status != "Missing" && status == "Missing") existing.Status = status;
            return existing;
        }

        var node = new DependencyGraphNode
        {
            Id = id,
            Name = string.IsNullOrWhiteSpace(name) ? kind.ToString() : name,
            Kind = kind,
            Provider = provider,
            Product = product,
            Blueprint = blueprint,
            SourcePath = sourcePath,
            Status = status,
            Depth = depth
        };
        graph.NodeIndex[id] = node;
        graph.Nodes.Add(node);
        return node;
    }

    private static void AddEdge(DependencyGraphResult graph, string fromId, string toId, DependencyGraphEdgeKind kind, string source)
    {
        if (string.Equals(fromId, toId, StringComparison.OrdinalIgnoreCase)) return;
        var id = fromId + "->" + toId + ":" + kind;
        if (!graph.EdgeIndex.Add(id)) return;
        graph.Edges.Add(new DependencyGraphEdge { FromNodeId = fromId, ToNodeId = toId, Kind = kind, Source = source });
    }

    private static bool TryResolve(AssetDatabaseIndex index, BlueprintDependency dependency, out string resolvedPath)
    {
        resolvedPath = string.Empty;
        if (index.TryGet(dependency.Provider, dependency.Product, dependency.Blueprint, out var entry))
        {
            resolvedPath = entry.Path;
            return true;
        }

        if (!Path.HasExtension(dependency.Blueprint))
        {
            foreach (var extension in new[] { ".bin", ".xml", ".proxyxml" })
            {
                if (index.TryGet(dependency.Provider, dependency.Product, dependency.Blueprint + extension, out entry))
                {
                    resolvedPath = entry.Path;
                    return true;
                }
            }
        }

        return false;
    }

    private static DependencyGraphNodeKind ClassifyNodeKind(string blueprint)
    {
        var lower = (blueprint ?? string.Empty).ToLowerInvariant().Replace('/', '\\');
        if (lower.Contains("railvehicles")) return DependencyGraphNodeKind.RollingStock;
        if (lower.Contains("trackrule")) return DependencyGraphNodeKind.TrackRule;
        if (lower.Contains("railnetwork\\track")) return DependencyGraphNodeKind.TrackRule;
        if (lower.Contains("loft")) return DependencyGraphNodeKind.Loft;
        if (lower.Contains("scenery")) return DependencyGraphNodeKind.Scenery;
        if (lower.Contains("signal")) return DependencyGraphNodeKind.Signal;
        return DependencyGraphNodeKind.Blueprint;
    }

    private static string ClassifyRouteSource(string relativePath)
    {
        var lower = (relativePath ?? string.Empty).ToLowerInvariant().Replace('/', '\\');
        if (lower.Contains("networks")) return "Track Rules";
        if (lower.Contains("loft")) return "Loft";
        if (lower.Contains("scenery")) return "Scenery";
        if (lower.Contains("signal")) return "Signals";
        return "Route Content";
    }

    private static string MakeAssetKey(string provider, string product, string blueprint) => $"{provider}|{product}|{NormalizePath(blueprint)}";

    private static string NormalizePath(string value) => (value ?? string.Empty).Replace('/', '\\').Trim();

    private static string ToRelative(string root, string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(root) && !string.IsNullOrWhiteSpace(path)) return Path.GetRelativePath(root, path);
        }
        catch
        {
        }

        return path ?? string.Empty;
    }
}

public sealed class DependencyGraphResult
{
    internal Dictionary<string, DependencyGraphNode> NodeIndex { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal HashSet<string> EdgeIndex { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string RoutePath { get; set; } = string.Empty;
    public DateTime BuiltAtUtc { get; set; } = DateTime.UtcNow;
    public List<DependencyGraphNode> Nodes { get; } = new();
    public List<DependencyGraphEdge> Edges { get; } = new();
    public int NodeCount { get; set; }
    public int EdgeCount { get; set; }
    public int ProviderCount { get; set; }
    public int ProductCount { get; set; }
    public int ScenarioCount { get; set; }
    public int MissingNodeCount { get; set; }
    public string Summary { get; set; } = "Dependency Graph is not built.";

    public static DependencyGraphResult Empty { get; } = new() { Summary = "Select a route and run scan to build Dependency Graph." };
}

public sealed class DependencyGraphNode
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DependencyGraphNodeKind Kind { get; set; } = DependencyGraphNodeKind.Blueprint;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string Status { get; set; } = "Unknown";
    public int Depth { get; set; }
    public string DisplayKind => Kind.ToString();
    public string DisplayName => $"[{Status}] {DisplayKind} • {Name}";
}

public sealed class DependencyGraphEdge
{
    public string FromNodeId { get; set; } = string.Empty;
    public string ToNodeId { get; set; } = string.Empty;
    public DependencyGraphEdgeKind Kind { get; set; } = DependencyGraphEdgeKind.References;
    public string Source { get; set; } = string.Empty;
    public string DisplayKind => Kind.ToString();
}

public enum DependencyGraphNodeKind
{
    Route,
    Scenario,
    Provider,
    Product,
    Blueprint,
    Asset,
    RollingStock,
    TrackRule,
    Loft,
    Scenery,
    Signal,
    RouteSection
}

public enum DependencyGraphEdgeKind
{
    Contains,
    References,
    Requires,
    Uses
}
