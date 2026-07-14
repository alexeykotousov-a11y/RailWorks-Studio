using System.Text.Json;
using System.Text.RegularExpressions;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetManagerPlatformService
{
    private static readonly Regex ProviderRegex = new("<Provider[^>]*>(?<v>[^<]+)</Provider>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ProductRegex = new("<Product[^>]*>(?<v>[^<]+)</Product>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex BlueprintRegex = new("<BlueprintID[^>]*>(?<v>[^<]+)</BlueprintID>|<BlueprintName[^>]*>(?<v>[^<]+)</BlueprintName>|<iBlueprintLibrary-cAbsoluteBlueprintID[^>]*>.*?<BlueprintSetID[^>]*>.*?<Provider[^>]*>(?<p>[^<]+)</Provider>.*?<Product[^>]*>(?<r>[^<]+)</Product>.*?</BlueprintSetID>.*?<BlueprintID[^>]*>(?<b>[^<]+)</BlueprintID>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    public AssetManagerReport Build(string routePath, string assetsPath, IReadOnlyList<AssetItem> missingAssets, IReadOnlyList<AssetConflictItem> conflicts)
    {
        var index = AssetDatabaseIndex.LoadOrBuild(assetsPath);
        var report = new AssetManagerReport
        {
            RoutePath = routePath,
            AssetsPath = assetsPath,
            CacheMode = index.Summary.LoadedFromCache ? "Smart Cache: loaded unchanged index" : "Smart Cache: rebuilt changed index",
            IndexedBlueprints = index.Summary.IndexedBlueprints,
            ProviderCount = index.Summary.ProviderCount,
            ProductCount = index.Summary.ProductCount
        };

        var uniqueEntries = index.Entries.Values.DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList();
        report.LibraryProviders.AddRange(BuildLibrary(uniqueEntries));
        report.Blueprints.AddRange(BuildBlueprints(uniqueEntries, routePath, index));
        report.Duplicates.AddRange(BuildDuplicates(assetsPath));
        report.EmptyFolders.AddRange(BuildEmptyFolders(assetsPath));
        report.Usage.AddRange(BuildUsage(routePath, uniqueEntries));

        var duplicateBlueprints = report.Duplicates.Count(x => x.ItemType == "Duplicate Blueprint");
        var emptyFolders = report.EmptyFolders.Count;
        var broken = report.Blueprints.Count(x => x.DependencyCount > 0 && x.MissingDependencyCount > 0);
        var unused = report.Usage.Count(x => x.RouteUsageCount == 0);
        var missing = missingAssets.Count;
        var conflictCount = conflicts.Count;

        report.Health = new AssetHealthDashboard
        {
            MissingCount = missing,
            BrokenCount = broken,
            DuplicateCount = duplicateBlueprints,
            UnusedCount = unused,
            EmptyFolderCount = emptyFolders,
            IntegrityIssueCount = missing + broken + duplicateBlueprints + conflictCount,
            IntegrityScore = CalculateIntegrityScore(uniqueEntries.Count, missing, broken, duplicateBlueprints, conflictCount)
        };

        report.Summary = $"RC8.0 Asset Manager Platform ready • Providers: {report.ProviderCount:N0} • Products: {report.ProductCount:N0} • Blueprints: {report.IndexedBlueprints:N0} • Missing: {missing:N0} • Broken: {broken:N0} • Duplicates: {duplicateBlueprints:N0} • Unused candidates: {unused:N0} • {report.CacheMode}";
        return report;
    }

    public void ExportJson(string filePath, AssetManagerReport report)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, options));
    }

    private static List<LibraryProviderNode> BuildLibrary(List<AssetIndexEntry> entries)
    {
        return entries
            .GroupBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Key)
            .Select(provider => new LibraryProviderNode
            {
                Provider = provider.Key,
                BlueprintCount = provider.Count(),
                Products = provider.GroupBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x.Key)
                    .Select(product => new LibraryProductNode
                    {
                        Provider = provider.Key,
                        Product = product.Key,
                        BlueprintCount = product.Count(),
                        Blueprints = product.OrderBy(x => x.Blueprint).Select(ToLibraryBlueprint).ToList()
                    }).ToList()
            }).ToList();
    }

    private static LibraryBlueprintNode ToLibraryBlueprint(AssetIndexEntry entry)
    {
        return new LibraryBlueprintNode
        {
            Provider = entry.Provider,
            Product = entry.Product,
            Blueprint = entry.Blueprint,
            Type = entry.Type,
            Path = entry.Path,
            SizeBytes = entry.Length,
            ModifiedUtc = new DateTime(Math.Max(entry.LastWriteUtcTicks, DateTime.MinValue.Ticks), DateTimeKind.Utc)
        };
    }

    private static List<BlueprintInspectorItem> BuildBlueprints(List<AssetIndexEntry> entries, string routePath, AssetDatabaseIndex index)
    {
        var reverseMap = BuildReverseMap(entries);
        var routeUsage = BuildRouteUsageMap(routePath, entries.Select(x => x.Blueprint).ToHashSet(StringComparer.OrdinalIgnoreCase));
        var result = new List<BlueprintInspectorItem>();

        foreach (var entry in entries.OrderBy(x => x.Provider).ThenBy(x => x.Product).ThenBy(x => x.Blueprint))
        {
            var dependencies = ExtractDependencies(entry.Path, entry.Provider, entry.Product).ToList();
            var missingDependencies = dependencies.Count(d => !index.Contains(d.Provider, d.Product, d.Blueprint));
            reverseMap.TryGetValue(Key(entry.Provider, entry.Product, entry.Blueprint), out var reverse);
            routeUsage.TryGetValue(entry.Blueprint, out var usageFiles);

            result.Add(new BlueprintInspectorItem
            {
                Provider = entry.Provider,
                Product = entry.Product,
                Blueprint = entry.Blueprint,
                Type = entry.Type,
                Path = entry.Path,
                SizeBytes = entry.Length,
                ModifiedUtc = new DateTime(Math.Max(entry.LastWriteUtcTicks, DateTime.MinValue.Ticks), DateTimeKind.Utc),
                DependencyCount = dependencies.Count,
                MissingDependencyCount = missingDependencies,
                ReverseReferenceCount = reverse?.Count ?? 0,
                RouteUsageCount = usageFiles?.Count ?? 0,
                Dependencies = string.Join("; ", dependencies.Take(30).Select(x => x.DisplayName)),
                ReverseReferences = reverse is null ? string.Empty : string.Join("; ", reverse.Take(30)),
                UsedByRoutes = usageFiles is null ? string.Empty : string.Join("; ", usageFiles.Take(20))
            });
        }

        return result;
    }

    private static List<DuplicateCleanerItem> BuildDuplicates(string assetsPath)
    {
        if (string.IsNullOrWhiteSpace(assetsPath) || !Directory.Exists(assetsPath))
        {
            return new List<DuplicateCleanerItem>();
        }

        var files = SafeFiles(assetsPath)
            .Select(file => new { File = file, Relative = Path.GetRelativePath(assetsPath, file).Replace('/', '\\') })
            .Select(x => new { x.File, x.Relative, Parts = x.Relative.Split('\\', StringSplitOptions.RemoveEmptyEntries) })
            .Where(x => x.Parts.Length >= 3)
            .Select(x => new
            {
                x.File,
                Provider = x.Parts[0],
                Product = x.Parts[1],
                Blueprint = string.Join('\\', x.Parts.Skip(2)),
                Length = GetLengthSafe(x.File),
                WriteTicks = GetWriteTicksSafe(x.File)
            })
            .ToList();

        return files
            .GroupBy(x => Key(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => new DuplicateCleanerItem
            {
                ItemType = "Duplicate Blueprint",
                Provider = g.First().Provider,
                Product = g.First().Product,
                Blueprint = g.First().Blueprint,
                Count = g.Count(),
                SizeBytes = g.Sum(x => x.Length),
                PrimaryPath = g.OrderByDescending(x => x.WriteTicks).First().File,
                RelatedPaths = string.Join(" | ", g.Select(x => x.File)),
                Recommendation = "Keep the newest or verified file, move older duplicates to quarantine after backup."
            })
            .ToList();
    }

    private static List<DuplicateCleanerItem> BuildEmptyFolders(string assetsPath)
    {
        var result = new List<DuplicateCleanerItem>();
        if (string.IsNullOrWhiteSpace(assetsPath) || !Directory.Exists(assetsPath)) return result;

        foreach (var dir in SafeDirectories(assetsPath).OrderBy(x => x))
        {
            try
            {
                if (!Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    result.Add(new DuplicateCleanerItem
                    {
                        ItemType = "Empty Folder",
                        Provider = GetRelativePart(assetsPath, dir, 0),
                        Product = GetRelativePart(assetsPath, dir, 1),
                        Blueprint = Path.GetRelativePath(assetsPath, dir),
                        Count = 1,
                        PrimaryPath = dir,
                        Recommendation = "Safe cleanup candidate after confirming no installer is currently using this folder."
                    });
                }
            }
            catch { }
        }

        return result;
    }

    private static List<AssetUsageItem> BuildUsage(string routePath, List<AssetIndexEntry> entries)
    {
        var routeUsage = BuildRouteUsageMap(routePath, entries.Select(x => x.Blueprint).ToHashSet(StringComparer.OrdinalIgnoreCase));
        return entries.Select(entry =>
        {
            routeUsage.TryGetValue(entry.Blueprint, out var files);
            return new AssetUsageItem
            {
                Provider = entry.Provider,
                Product = entry.Product,
                Blueprint = entry.Blueprint,
                Type = entry.Type,
                RouteUsageCount = files?.Count ?? 0,
                RequiredByRoutes = files is null ? string.Empty : string.Join("; ", files.Take(40)),
                Recommendation = files is { Count: > 0 } ? "Required by selected route." : "Unused candidate for this selected route; verify globally before deleting."
            };
        }).OrderByDescending(x => x.RouteUsageCount).ThenBy(x => x.Provider).ThenBy(x => x.Product).ToList();
    }

    private static Dictionary<string, List<string>> BuildReverseMap(List<AssetIndexEntry> entries)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            foreach (var dep in ExtractDependencies(entry.Path, entry.Provider, entry.Product))
            {
                var key = Key(dep.Provider, dep.Product, dep.Blueprint);
                if (!map.TryGetValue(key, out var owners))
                {
                    owners = new List<string>();
                    map[key] = owners;
                }
                owners.Add(entry.Provider + "/" + entry.Product + "/" + entry.Blueprint);
            }
        }
        return map;
    }

    private static Dictionary<string, List<string>> BuildRouteUsageMap(string routePath, HashSet<string> blueprints)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath) || blueprints.Count == 0) return map;

        foreach (var file in SafeFiles(routePath))
        {
            var text = ReadSmallText(file);
            if (string.IsNullOrWhiteSpace(text)) continue;
            foreach (var blueprint in blueprints)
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
        return FileSystemSafety.EnumerateFiles(root, limit: 4000).Where(IsTextLikeRailWorksFile).ToList();
    }

    private static IEnumerable<string> SafeDirectories(string root)
    {
        return FileSystemSafety.EnumerateDirectories(root, limit: 20000).ToList();
    }

    private static bool IsTextLikeRailWorksFile(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bin", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".proxyxml", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".dcsv", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".csv", StringComparison.OrdinalIgnoreCase);
    }

    private static int CalculateIntegrityScore(int total, int missing, int broken, int duplicates, int conflicts)
    {
        if (total <= 0) return 100;
        var penalty = missing * 3 + broken * 2 + duplicates + conflicts;
        return Math.Max(0, Math.Min(100, 100 - (int)Math.Round(penalty * 100.0 / Math.Max(total, 1))));
    }

    private static long GetLengthSafe(string file)
    {
        try { return new FileInfo(file).Length; }
        catch { return 0; }
    }

    private static long GetWriteTicksSafe(string file)
    {
        try { return File.GetLastWriteTimeUtc(file).Ticks; }
        catch { return 0; }
    }

    private static string GetRelativePart(string root, string path, int index)
    {
        try
        {
            var parts = Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return parts.Length > index ? parts[index] : string.Empty;
        }
        catch { return string.Empty; }
    }

    private static string Key(string provider, string product, string blueprint) => string.Join('|', Clean(provider), Clean(product), Clean(blueprint).Replace('/', '\\'));
    private static string Clean(string value) => (value ?? string.Empty).Trim();
}
