using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.1 first layer of the Intelligent Asset Resolution Platform.
/// Builds a commercial missing-asset resolution summary from existing RC21-RC23 scan/dependency results.
/// This service does not rescan routes and does not modify files.
/// </summary>
public sealed class MissingAssetResolutionEngineService
{
    private readonly IntelligentMissingAssetResolver _resolver = new();

    public MissingAssetResolutionSummary Build(
        DependencyGraphResult graph,
        AssetDatabaseIndex index,
        IReadOnlyCollection<AssetItem>? knownMissingAssets = null)
    {
        if (graph is null || graph.Nodes.Count == 0)
        {
            return MissingAssetResolutionSummary.Empty;
        }

        var missingAssets = BuildMissingAssets(graph, knownMissingAssets).ToList();
        var suggestions = _resolver.Resolve(missingAssets, index ?? new AssetDatabaseIndex());
        var suggestionByMissing = suggestions
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(s => s.Confidence).First(), StringComparer.OrdinalIgnoreCase);

        var summary = new MissingAssetResolutionSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = graph.RoutePath,
            TotalGraphNodes = graph.NodeCount,
            TotalGraphEdges = graph.EdgeCount,
            MissingAssetCount = missingAssets.Count,
            CandidateCount = suggestions.Count,
            IndexedBlueprintCount = index?.Summary.IndexedBlueprints ?? 0,
            IndexedProviderCount = index?.Summary.ProviderCount ?? 0,
            IndexedProductCount = index?.Summary.ProductCount ?? 0
        };

        var order = 1;
        foreach (var missing in missingAssets.OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase))
        {
            var key = BuildAssetIdentity(missing.Provider, missing.Product, missing.Blueprint);
            suggestionByMissing.TryGetValue(key, out var suggestion);
            summary.Items.Add(BuildItem(order++, missing, suggestion));
        }

        foreach (var package in BuildPackages(summary.Items))
        {
            summary.Packages.Add(package);
        }

        foreach (var bucket in BuildBuckets(summary.Items))
        {
            summary.Buckets.Add(bucket);
        }

        summary.AutoResolvableCount = summary.Items.Count(x => x.ResolutionMode == "Auto-assisted");
        summary.ManualReviewCount = summary.Items.Count(x => x.ResolutionMode == "Manual review");
        summary.UnresolvedCount = summary.Items.Count(x => x.ResolutionMode == "Unresolved");
        summary.CriticalCount = summary.Items.Count(x => x.Priority == "Critical");
        summary.HighCount = summary.Items.Count(x => x.Priority == "High");
        summary.ReadinessScore = BuildReadinessScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.Summary = BuildExecutiveSummary(summary);

        return summary;
    }

    private static IEnumerable<AssetItem> BuildMissingAssets(DependencyGraphResult graph, IReadOnlyCollection<AssetItem>? knownMissingAssets)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (knownMissingAssets is not null)
        {
            foreach (var item in knownMissingAssets)
            {
                if (item is null) continue;
                var key = BuildAssetIdentity(item.Provider, item.Product, item.Blueprint);
                if (string.IsNullOrWhiteSpace(key) || !seen.Add(key)) continue;
                yield return new AssetItem
                {
                    Name = string.IsNullOrWhiteSpace(item.Name) ? Path.GetFileNameWithoutExtension(item.Blueprint) : item.Name,
                    Provider = item.Provider ?? string.Empty,
                    Product = item.Product ?? string.Empty,
                    Blueprint = NormalizeBlueprint(item.Blueprint),
                    Type = string.IsNullOrWhiteSpace(item.Type) ? "Blueprint" : item.Type,
                    SourceFile = item.SourceFile ?? string.Empty,
                    Status = "Missing"
                };
            }
        }

        foreach (var node in graph.Nodes.Where(x => x.Status.Equals("Missing", StringComparison.OrdinalIgnoreCase)))
        {
            if (string.IsNullOrWhiteSpace(node.Provider) && string.IsNullOrWhiteSpace(node.Product) && string.IsNullOrWhiteSpace(node.Blueprint))
            {
                continue;
            }

            var key = BuildAssetIdentity(node.Provider, node.Product, node.Blueprint);
            if (!seen.Add(key)) continue;

            yield return new AssetItem
            {
                Name = string.IsNullOrWhiteSpace(node.Name) ? Path.GetFileNameWithoutExtension(node.Blueprint) : node.Name,
                Provider = node.Provider,
                Product = node.Product,
                Blueprint = NormalizeBlueprint(node.Blueprint),
                Type = node.Kind.ToString(),
                SourceFile = node.SourcePath,
                Status = "Missing"
            };
        }
    }

    private static MissingAssetResolutionItem BuildItem(int order, AssetItem missing, AssetFixSuggestion? suggestion)
    {
        var confidence = suggestion?.Confidence ?? 0;
        var priority = BuildPriority(missing.Type, confidence);
        var mode = BuildResolutionMode(confidence);

        return new MissingAssetResolutionItem
        {
            Order = order,
            MissingAsset = BuildAssetIdentity(missing.Provider, missing.Product, missing.Blueprint),
            Provider = missing.Provider,
            Product = missing.Product,
            Blueprint = NormalizeBlueprint(missing.Blueprint),
            Kind = string.IsNullOrWhiteSpace(missing.Type) ? "Blueprint" : missing.Type,
            SourceFile = missing.SourceFile,
            SuggestedAsset = suggestion?.SuggestedAsset ?? string.Empty,
            SuggestedProvider = suggestion?.Provider ?? string.Empty,
            SuggestedProduct = suggestion?.Product ?? string.Empty,
            SuggestedBlueprint = suggestion?.Blueprint ?? string.Empty,
            SuggestedPath = suggestion?.Path ?? string.Empty,
            Confidence = confidence,
            Priority = priority,
            ResolutionMode = mode,
            Reason = suggestion?.Reason ?? "No reliable local candidate was found in the asset index.",
            OperatorAction = BuildOperatorAction(mode, priority, suggestion)
        };
    }

    private static IEnumerable<MissingAssetResolutionPackage> BuildPackages(IEnumerable<MissingAssetResolutionItem> items)
    {
        var order = 1;
        foreach (var group in items.GroupBy(x => BuildPackageKey(x.Provider, x.Product), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count(i => i.Priority == "Critical"))
            .ThenByDescending(x => x.Count())
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var first = group.First();
            var list = group.ToList();
            yield return new MissingAssetResolutionPackage
            {
                Order = order++,
                Provider = first.Provider,
                Product = first.Product,
                MissingCount = list.Count,
                AutoResolvableCount = list.Count(x => x.ResolutionMode == "Auto-assisted"),
                ManualReviewCount = list.Count(x => x.ResolutionMode == "Manual review"),
                UnresolvedCount = list.Count(x => x.ResolutionMode == "Unresolved"),
                CriticalCount = list.Count(x => x.Priority == "Critical"),
                BestConfidence = list.Count == 0 ? 0 : list.Max(x => x.Confidence),
                PackageAction = BuildPackageAction(list)
            };
        }
    }

    private static IEnumerable<MissingAssetResolutionBucket> BuildBuckets(IEnumerable<MissingAssetResolutionItem> items)
    {
        foreach (var group in items.GroupBy(x => x.Kind, StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Count()))
        {
            var list = group.ToList();
            yield return new MissingAssetResolutionBucket
            {
                Kind = group.Key,
                MissingCount = list.Count,
                AutoResolvableCount = list.Count(x => x.ResolutionMode == "Auto-assisted"),
                ManualReviewCount = list.Count(x => x.ResolutionMode == "Manual review"),
                UnresolvedCount = list.Count(x => x.ResolutionMode == "Unresolved"),
                HighestPriority = list.Any(x => x.Priority == "Critical") ? "Critical" : list.Any(x => x.Priority == "High") ? "High" : "Normal"
            };
        }
    }

    private static string BuildPriority(string kind, double confidence)
    {
        var normalized = (kind ?? string.Empty).ToLowerInvariant();
        if (normalized.Contains("rollingstock") || normalized.Contains("trackrule") || normalized.Contains("signal")) return "Critical";
        if (normalized.Contains("loft") || normalized.Contains("scenery")) return confidence >= 70 ? "High" : "Normal";
        return confidence >= 80 ? "High" : "Normal";
    }

    private static string BuildResolutionMode(double confidence)
    {
        if (confidence >= 82) return "Auto-assisted";
        if (confidence >= 45) return "Manual review";
        return "Unresolved";
    }

    private static string BuildOperatorAction(string mode, string priority, AssetFixSuggestion? suggestion)
    {
        if (mode == "Auto-assisted") return "Prepare candidate for safe assisted restore after validation gate approval.";
        if (mode == "Manual review") return priority == "Critical"
            ? "Review candidate manually before any restore action; dependency can block route or scenario loading."
            : "Review candidate manually and confirm provider/product compatibility.";
        return "Install or locate the required provider/product package, then rebuild the asset index.";
    }

    private static string BuildPackageAction(IReadOnlyCollection<MissingAssetResolutionItem> items)
    {
        if (items.Any(x => x.Priority == "Critical" && x.ResolutionMode == "Unresolved")) return "Required package: install missing provider/product before recovery.";
        if (items.Any(x => x.ResolutionMode == "Manual review")) return "Review package candidates before assisted recovery.";
        if (items.All(x => x.ResolutionMode == "Auto-assisted")) return "Candidate package is ready for validation gate.";
        return "Keep package in resolution queue.";
    }

    private static int BuildReadinessScore(MissingAssetResolutionSummary summary)
    {
        if (summary.MissingAssetCount == 0) return 100;
        var resolvedWeight = summary.AutoResolvableCount * 100 + summary.ManualReviewCount * 60;
        var raw = resolvedWeight / Math.Max(1, summary.MissingAssetCount);
        var penalty = summary.CriticalCount * 4 + summary.UnresolvedCount * 10;
        return Math.Max(0, Math.Min(100, raw - penalty));
    }

    private static string BuildCommercialStatus(MissingAssetResolutionSummary summary)
    {
        if (summary.MissingAssetCount == 0) return "No missing assets detected";
        if (summary.UnresolvedCount > 0 && summary.CriticalCount > 0) return "Resolution blocked by critical missing assets";
        if (summary.UnresolvedCount > 0) return "Resolution requires package installation";
        if (summary.ManualReviewCount > 0) return "Resolution candidates require review";
        return "Resolution candidates prepared";
    }

    private static string BuildExecutiveSummary(MissingAssetResolutionSummary summary)
    {
        if (summary.MissingAssetCount == 0)
        {
            return "RC24.1 Missing Asset Resolution Engine: no missing assets were detected in the current dependency data.";
        }

        return $"RC24.1 Missing Asset Resolution Engine prepared {summary.CandidateCount:N0} candidate(s) for {summary.MissingAssetCount:N0} missing asset(s). Auto-assisted: {summary.AutoResolvableCount:N0}, manual review: {summary.ManualReviewCount:N0}, unresolved: {summary.UnresolvedCount:N0}.";
    }

    private static string BuildPackageKey(string? provider, string? product) => (provider ?? string.Empty).Trim() + "|" + (product ?? string.Empty).Trim();

    private static string BuildAssetIdentity(string? provider, string? product, string? blueprint)
    {
        var parts = new[]
        {
            provider?.Trim() ?? string.Empty,
            product?.Trim() ?? string.Empty,
            NormalizeBlueprint(blueprint)
        }.Where(x => !string.IsNullOrWhiteSpace(x));

        return string.Join("|", parts);
    }

    private static string NormalizeBlueprint(string? value) => (value ?? string.Empty).Replace('/', '\\').Trim();
}

public sealed class MissingAssetResolutionSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int TotalGraphNodes { get; set; }
    public int TotalGraphEdges { get; set; }
    public int MissingAssetCount { get; set; }
    public int CandidateCount { get; set; }
    public int AutoResolvableCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int UnresolvedCount { get; set; }
    public int CriticalCount { get; set; }
    public int HighCount { get; set; }
    public int IndexedBlueprintCount { get; set; }
    public int IndexedProviderCount { get; set; }
    public int IndexedProductCount { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Missing asset resolution is not prepared.";
    public List<MissingAssetResolutionItem> Items { get; } = new();
    public List<MissingAssetResolutionPackage> Packages { get; } = new();
    public List<MissingAssetResolutionBucket> Buckets { get; } = new();

    public static MissingAssetResolutionSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for dependency graph",
        Summary = "Select a route and build dependency intelligence before running missing asset resolution."
    };
}

public sealed class MissingAssetResolutionItem
{
    public int Order { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Kind { get; set; } = "Blueprint";
    public string SourceFile { get; set; } = string.Empty;
    public string SuggestedAsset { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public string SuggestedPath { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string Priority { get; set; } = "Normal";
    public string ResolutionMode { get; set; } = "Unresolved";
    public string Reason { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
}

public sealed class MissingAssetResolutionPackage
{
    public int Order { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int AutoResolvableCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int UnresolvedCount { get; set; }
    public int CriticalCount { get; set; }
    public double BestConfidence { get; set; }
    public string PackageAction { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class MissingAssetResolutionBucket
{
    public string Kind { get; set; } = "Blueprint";
    public int MissingCount { get; set; }
    public int AutoResolvableCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int UnresolvedCount { get; set; }
    public string HighestPriority { get; set; } = "Normal";
}
