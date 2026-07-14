using System.Text.Json;
using System.Text.RegularExpressions;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetIntelligenceEngineService
{
    private static readonly Regex ProviderRegex = new("<Provider[^>]*>(?<v>[^<]+)</Provider>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ProductRegex = new("<Product[^>]*>(?<v>[^<]+)</Product>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex BlueprintRegex = new("<BlueprintID[^>]*>(?<v>[^<]+)</BlueprintID>|<BlueprintName[^>]*>(?<v>[^<]+)</BlueprintName>|<iBlueprintLibrary-cAbsoluteBlueprintID[^>]*>.*?<BlueprintSetID[^>]*>.*?<Provider[^>]*>(?<p>[^<]+)</Provider>.*?<Product[^>]*>(?<r>[^<]+)</Product>.*?</BlueprintSetID>.*?<BlueprintID[^>]*>(?<b>[^<]+)</BlueprintID>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    public AssetIntelligenceReport Analyze(string routePath, string assetsPath, IReadOnlyList<AssetItem> missingAssets, IReadOnlyList<AssetConflictItem> conflicts)
    {
        var index = AssetDatabaseIndex.LoadOrBuild(assetsPath);
        var entries = index.Entries.Values
            .DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Provider)
            .ThenBy(x => x.Product)
            .ThenBy(x => x.Blueprint)
            .ToList();

        var dependencyMap = BuildDependencyMap(entries);
        var reverseMap = BuildReverseMap(dependencyMap);
        var routeUsage = BuildRouteUsageMap(routePath, entries.Select(x => x.Blueprint).ToHashSet(StringComparer.OrdinalIgnoreCase));

        var graphNodes = BuildGraphNodes(entries, dependencyMap, reverseMap, routeUsage, index);
        var dependencyTree = BuildDependencyTree(graphNodes, dependencyMap, index);
        var brokenChains = BuildBrokenChains(graphNodes, dependencyMap, index);
        var orphanAssets = BuildOrphans(graphNodes, reverseMap, routeUsage);
        var packageIntegrity = BuildPackageIntegrity(entries, dependencyMap, index, conflicts);
        var smartSearch = BuildSmartSearch(entries, graphNodes, brokenChains, orphanAssets);

        var brokenCount = brokenChains.Count;
        var orphanCount = orphanAssets.Count;
        var packageIssueCount = packageIntegrity.Count(x => x.MissingDependencies > 0 || x.ConflictCount > 0 || x.IntegrityScore < 100);
        var reverseLinks = reverseMap.Values.Sum(x => x.Count);

        var report = new AssetIntelligenceReport
        {
            RoutePath = routePath,
            AssetsPath = assetsPath,
            CacheMode = index.Summary.LoadedFromCache ? "Smart Cache: unchanged index reused" : "Smart Cache: changed index rebuilt",
            ProviderCount = index.Summary.ProviderCount,
            ProductCount = index.Summary.ProductCount,
            BlueprintCount = index.Summary.IndexedBlueprints,
            GraphNodeCount = graphNodes.Count,
            GraphEdgeCount = dependencyMap.Values.Sum(x => x.Count),
            ReverseLinkCount = reverseLinks,
            BrokenChainCount = brokenCount,
            OrphanAssetCount = orphanCount,
            PackageIssueCount = packageIssueCount,
            IntelligenceScore = CalculateIntelligenceScore(graphNodes.Count, missingAssets.Count, brokenCount, orphanCount, packageIssueCount, conflicts.Count),
            GraphNodes = graphNodes,
            DependencyTree = dependencyTree,
            BrokenChains = brokenChains,
            OrphanAssets = orphanAssets,
            PackageIntegrity = packageIntegrity,
            SmartSearch = smartSearch
        };

        report.Summary = $"RC8.1 Asset Intelligence ready • Nodes: {report.GraphNodeCount:N0} • Edges: {report.GraphEdgeCount:N0} • Reverse links: {report.ReverseLinkCount:N0} • Broken chains: {report.BrokenChainCount:N0} • Orphans: {report.OrphanAssetCount:N0} • Package issues: {report.PackageIssueCount:N0} • Score: {report.IntelligenceScore:N0}/100 • {report.CacheMode}";
        return report;
    }

    public void ExportJson(string filePath, AssetIntelligenceReport report)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, options));
    }

    private static List<AssetGraphNode> BuildGraphNodes(List<AssetIndexEntry> entries, Dictionary<string, List<BlueprintDependencyItem>> dependencyMap, Dictionary<string, List<string>> reverseMap, Dictionary<string, List<string>> routeUsage, AssetDatabaseIndex index)
    {
        var result = new List<AssetGraphNode>();
        foreach (var entry in entries)
        {
            var key = Key(entry.Provider, entry.Product, entry.Blueprint);
            dependencyMap.TryGetValue(key, out var deps);
            reverseMap.TryGetValue(key, out var reverse);
            routeUsage.TryGetValue(entry.Blueprint, out var routes);
            var missingDeps = deps?.Count(x => !index.Contains(x.Provider, x.Product, x.Blueprint)) ?? 0;

            result.Add(new AssetGraphNode
            {
                Provider = entry.Provider,
                Product = entry.Product,
                Blueprint = entry.Blueprint,
                Type = entry.Type,
                Path = entry.Path,
                DependencyCount = deps?.Count ?? 0,
                ReverseReferenceCount = reverse?.Count ?? 0,
                RouteUsageCount = routes?.Count ?? 0,
                MissingDependencyCount = missingDeps,
                Health = missingDeps > 0 ? "Broken" : (reverse?.Count ?? 0) == 0 && (routes?.Count ?? 0) == 0 ? "Orphan Candidate" : "Healthy",
                DisplayName = entry.Provider + " / " + entry.Product + " / " + entry.Blueprint
            });
        }
        return result;
    }

    private static List<AssetDependencyTreeNode> BuildDependencyTree(List<AssetGraphNode> graphNodes, Dictionary<string, List<BlueprintDependencyItem>> dependencyMap, AssetDatabaseIndex index)
    {
        var result = new List<AssetDependencyTreeNode>();
        foreach (var node in graphNodes.OrderByDescending(x => x.DependencyCount).Take(80))
        {
            var root = new AssetDependencyTreeNode
            {
                Name = node.Blueprint,
                Provider = node.Provider,
                Product = node.Product,
                Blueprint = node.Blueprint,
                Status = node.MissingDependencyCount > 0 ? "Broken" : "Ready",
                Depth = 0
            };
            AddDependencyChildren(root, dependencyMap, index, new HashSet<string>(StringComparer.OrdinalIgnoreCase), 1, 3);
            result.Add(root);
        }
        return result;
    }

    private static void AddDependencyChildren(AssetDependencyTreeNode parent, Dictionary<string, List<BlueprintDependencyItem>> dependencyMap, AssetDatabaseIndex index, HashSet<string> visited, int depth, int maxDepth)
    {
        if (depth > maxDepth) return;
        var key = Key(parent.Provider, parent.Product, parent.Blueprint);
        if (!visited.Add(key)) return;
        if (!dependencyMap.TryGetValue(key, out var deps)) return;

        foreach (var dep in deps.Take(40))
        {
            var child = new AssetDependencyTreeNode
            {
                Name = dep.Blueprint,
                Provider = dep.Provider,
                Product = dep.Product,
                Blueprint = dep.Blueprint,
                Status = index.Contains(dep.Provider, dep.Product, dep.Blueprint) ? "Resolved" : "Missing",
                Depth = depth
            };
            parent.Children.Add(child);
            AddDependencyChildren(child, dependencyMap, index, visited, depth + 1, maxDepth);
        }
    }

    private static List<BrokenChainItem> BuildBrokenChains(List<AssetGraphNode> graphNodes, Dictionary<string, List<BlueprintDependencyItem>> dependencyMap, AssetDatabaseIndex index)
    {
        var result = new List<BrokenChainItem>();
        foreach (var node in graphNodes.Where(x => x.MissingDependencyCount > 0))
        {
            var key = Key(node.Provider, node.Product, node.Blueprint);
            if (!dependencyMap.TryGetValue(key, out var deps)) continue;
            foreach (var dep in deps.Where(x => !index.Contains(x.Provider, x.Product, x.Blueprint)).Take(20))
            {
                result.Add(new BrokenChainItem
                {
                    RootProvider = node.Provider,
                    RootProduct = node.Product,
                    RootBlueprint = node.Blueprint,
                    MissingProvider = dep.Provider,
                    MissingProduct = dep.Product,
                    MissingBlueprint = dep.Blueprint,
                    Severity = GuessSeverity(dep.Blueprint),
                    Chain = node.Provider + "/" + node.Product + "/" + node.Blueprint + " → " + dep.DisplayName,
                    Recommendation = "Install or restore the missing dependency package before using this blueprint."
                });
            }
        }
        return result.OrderBy(x => x.SeverityRank).ThenBy(x => x.RootProvider).ThenBy(x => x.RootProduct).ToList();
    }

    private static List<OrphanAssetItem> BuildOrphans(List<AssetGraphNode> graphNodes, Dictionary<string, List<string>> reverseMap, Dictionary<string, List<string>> routeUsage)
    {
        return graphNodes
            .Where(x => !reverseMap.ContainsKey(Key(x.Provider, x.Product, x.Blueprint)) && !routeUsage.ContainsKey(x.Blueprint))
            .Select(x => new OrphanAssetItem
            {
                Provider = x.Provider,
                Product = x.Product,
                Blueprint = x.Blueprint,
                Type = x.Type,
                Path = x.Path,
                Confidence = x.DependencyCount == 0 ? 70 : 55,
                Recommendation = "Unused candidate in the current route context. Verify globally before deletion."
            })
            .OrderByDescending(x => x.Confidence)
            .ThenBy(x => x.Provider)
            .ThenBy(x => x.Product)
            .Take(1000)
            .ToList();
    }

    private static List<PackageIntegrityItem> BuildPackageIntegrity(List<AssetIndexEntry> entries, Dictionary<string, List<BlueprintDependencyItem>> dependencyMap, AssetDatabaseIndex index, IReadOnlyList<AssetConflictItem> conflicts)
    {
        var conflictLookup = conflicts.GroupBy(x => Key(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);

        return entries
            .GroupBy(x => x.Provider + "|" + x.Product, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var missingDeps = 0;
                var dependencyCount = 0;
                var conflictCount = 0;
                var totalBytes = 0L;
                foreach (var entry in g)
                {
                    totalBytes += entry.Length;
                    var key = Key(entry.Provider, entry.Product, entry.Blueprint);
                    if (dependencyMap.TryGetValue(key, out var deps))
                    {
                        dependencyCount += deps.Count;
                        missingDeps += deps.Count(x => !index.Contains(x.Provider, x.Product, x.Blueprint));
                    }
                    if (conflictLookup.TryGetValue(key, out var c)) conflictCount += c;
                }

                var blueprintCount = g.Count();
                var score = CalculatePackageScore(blueprintCount, missingDeps, conflictCount);
                return new PackageIntegrityItem
                {
                    Provider = g.First().Provider,
                    Product = g.First().Product,
                    BlueprintCount = blueprintCount,
                    DependencyCount = dependencyCount,
                    MissingDependencies = missingDeps,
                    ConflictCount = conflictCount,
                    TotalBytes = totalBytes,
                    IntegrityScore = score,
                    Status = score >= 95 ? "Healthy" : score >= 75 ? "Needs Review" : "Broken",
                    Recommendation = score >= 95 ? "Package looks consistent." : "Review missing dependencies, duplicates and conflicts before distribution."
                };
            })
            .OrderBy(x => x.IntegrityScore)
            .ThenByDescending(x => x.MissingDependencies)
            .ThenBy(x => x.Provider)
            .ThenBy(x => x.Product)
            .ToList();
    }

    private static List<SmartSearchItem> BuildSmartSearch(List<AssetIndexEntry> entries, List<AssetGraphNode> graphNodes, List<BrokenChainItem> broken, List<OrphanAssetItem> orphans)
    {
        var result = new List<SmartSearchItem>();
        foreach (var node in graphNodes.Take(2000))
        {
            result.Add(new SmartSearchItem
            {
                Category = "Blueprint",
                Provider = node.Provider,
                Product = node.Product,
                Name = node.Blueprint,
                Type = node.Type,
                Path = node.Path,
                Health = node.Health,
                SearchText = (node.Provider + " " + node.Product + " " + node.Blueprint + " " + node.Type + " " + node.Path).Trim()
            });
        }
        foreach (var item in broken.Take(500))
        {
            result.Add(new SmartSearchItem
            {
                Category = "Broken Chain",
                Provider = item.RootProvider,
                Product = item.RootProduct,
                Name = item.RootBlueprint,
                Type = "Dependency",
                Path = item.Chain,
                Health = item.Severity,
                SearchText = item.Chain
            });
        }
        foreach (var item in orphans.Take(500))
        {
            result.Add(new SmartSearchItem
            {
                Category = "Orphan Candidate",
                Provider = item.Provider,
                Product = item.Product,
                Name = item.Blueprint,
                Type = item.Type,
                Path = item.Path,
                Health = "Unused Candidate",
                SearchText = item.Provider + " " + item.Product + " " + item.Blueprint + " " + item.Path
            });
        }
        return result.OrderBy(x => x.Category).ThenBy(x => x.Provider).ThenBy(x => x.Product).ToList();
    }

    private static Dictionary<string, List<BlueprintDependencyItem>> BuildDependencyMap(List<AssetIndexEntry> entries)
    {
        var map = new Dictionary<string, List<BlueprintDependencyItem>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var deps = ExtractDependencies(entry.Path, entry.Provider, entry.Product)
                .DistinctBy(x => Key(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase)
                .ToList();
            map[Key(entry.Provider, entry.Product, entry.Blueprint)] = deps;
        }
        return map;
    }

    private static Dictionary<string, List<string>> BuildReverseMap(Dictionary<string, List<BlueprintDependencyItem>> dependencyMap)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var owner in dependencyMap)
        {
            foreach (var dep in owner.Value)
            {
                var key = Key(dep.Provider, dep.Product, dep.Blueprint);
                if (!map.TryGetValue(key, out var owners))
                {
                    owners = new List<string>();
                    map[key] = owners;
                }
                owners.Add(owner.Key.Replace('|', '/'));
            }
        }
        return map;
    }

    private static Dictionary<string, List<string>> BuildRouteUsageMap(string routePath, HashSet<string> blueprints)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath) || blueprints.Count == 0) return map;

        foreach (var file in SafeFiles(routePath).Take(3000))
        {
            var text = ReadSmallText(file);
            if (string.IsNullOrWhiteSpace(text)) continue;
            foreach (var blueprint in blueprints.Take(4000))
            {
                var normalized = blueprint.Replace('\\', '/');
                if (text.Contains(blueprint, StringComparison.OrdinalIgnoreCase) || text.Contains(normalized, StringComparison.OrdinalIgnoreCase))
                {
                    if (!map.TryGetValue(blueprint, out var files))
                    {
                        files = new List<string>();
                        map[blueprint] = files;
                    }
                    files.Add(Path.GetFileName(file));
                }
            }
        }
        return map;
    }

    private static IEnumerable<BlueprintDependencyItem> ExtractDependencies(string file, string fallbackProvider, string fallbackProduct)
    {
        var text = ReadSmallText(file);
        if (string.IsNullOrWhiteSpace(text)) yield break;

        foreach (Match match in BlueprintRegex.Matches(text))
        {
            var provider = Clean(match.Groups["p"].Success ? match.Groups["p"].Value : FirstMatch(ProviderRegex, text, fallbackProvider));
            var product = Clean(match.Groups["r"].Success ? match.Groups["r"].Value : FirstMatch(ProductRegex, text, fallbackProduct));
            var blueprint = Clean(match.Groups["b"].Success ? match.Groups["b"].Value : match.Groups["v"].Value).Replace('/', '\\');
            if (string.IsNullOrWhiteSpace(blueprint) || blueprint.Length < 4) continue;
            yield return new BlueprintDependencyItem { Provider = provider, Product = product, Blueprint = blueprint };
        }
    }

    private static string FirstMatch(Regex regex, string text, string fallback)
    {
        var m = regex.Match(text);
        return m.Success ? m.Groups["v"].Value : fallback;
    }

    private static string ReadSmallText(string file)
    {
        try
        {
            var info = new FileInfo(file);
            if (info.Length > 8 * 1024 * 1024) return string.Empty;
            return File.ReadAllText(file);
        }
        catch { return string.Empty; }
    }

    private static IEnumerable<string> SafeFiles(string root)
    {
        return FileSystemSafety.EnumerateFiles(root).Where(IsRailWorksTextFile).ToList();
    }

    private static bool IsRailWorksTextFile(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bin", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".proxyxml", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".dcsv", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".csv", StringComparison.OrdinalIgnoreCase);
    }

    private static string GuessSeverity(string blueprint)
    {
        if (blueprint.Contains("TrackRule", StringComparison.OrdinalIgnoreCase) || blueprint.Contains("RailNetwork", StringComparison.OrdinalIgnoreCase)) return "Critical";
        if (blueprint.Contains("Engine", StringComparison.OrdinalIgnoreCase) || blueprint.Contains("Simulation", StringComparison.OrdinalIgnoreCase)) return "High";
        if (blueprint.Contains("Texture", StringComparison.OrdinalIgnoreCase) || blueprint.Contains("GeoPcDx", StringComparison.OrdinalIgnoreCase)) return "Medium";
        return "Warning";
    }

    private static int CalculatePackageScore(int total, int missing, int conflicts)
    {
        if (total <= 0) return 100;
        var penalty = missing * 4 + conflicts * 2;
        return Math.Max(0, Math.Min(100, 100 - (int)Math.Round(penalty * 100.0 / Math.Max(total, 1))));
    }

    private static int CalculateIntelligenceScore(int total, int missing, int broken, int orphan, int packageIssues, int conflicts)
    {
        if (total <= 0) return 100;
        var penalty = missing * 3 + broken * 2 + orphan / 10 + packageIssues + conflicts;
        return Math.Max(0, Math.Min(100, 100 - (int)Math.Round(penalty * 100.0 / Math.Max(total, 1))));
    }

    private static string Key(string provider, string product, string blueprint) => string.Join('|', Clean(provider), Clean(product), Clean(blueprint).Replace('/', '\\'));
    private static string Clean(string value) => (value ?? string.Empty).Trim();
}
