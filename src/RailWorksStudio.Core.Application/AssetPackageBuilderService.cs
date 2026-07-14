using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetPackageBuilderService
{
    public AssetPackageBuilderReport Build(string? routePath, string? assetsPath, RouteOptimizerReport optimizer, AssetIntelligenceReport intelligence)
    {
        var report = new AssetPackageBuilderReport
        {
            RoutePath = routePath ?? string.Empty,
            AssetsPath = assetsPath ?? string.Empty,
            CreatedAtUtc = DateTime.UtcNow,
            PackageName = BuildPackageName(routePath)
        };

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            report.Summary = "Select a valid route folder before building RC8.4 Asset Package Builder.";
            return report;
        }

        if (string.IsNullOrWhiteSpace(assetsPath) || !Directory.Exists(assetsPath))
        {
            report.Summary = "Select a valid Assets folder before building RC8.4 Asset Package Builder.";
            return report;
        }

        var safeRoutePath = routePath ?? string.Empty;
        var safeAssetsPath = assetsPath ?? string.Empty;

        var routeFiles = EnumerateRouteFiles(safeRoutePath).ToList();
        var references = ExtractAssetReferences(routeFiles).ToList();
        var requiredKeys = new HashSet<string>(references.Select(x => BuildKey(x.Provider, x.Product, x.Blueprint)), StringComparer.OrdinalIgnoreCase);

        foreach (var usage in optimizer.RouteUsage)
        {
            requiredKeys.Add(BuildKey(usage.Provider, usage.Product, usage.Blueprint));
        }

        foreach (var node in intelligence.GraphNodes.Where(x => x.RouteUsageCount > 0))
        {
            requiredKeys.Add(BuildKey(node.Provider, node.Product, node.Blueprint));
        }

        BuildPackageFiles(report, safeAssetsPath, requiredKeys, intelligence.GraphNodes);
        BuildMissingFiles(report, requiredKeys, intelligence.GraphNodes);
        BuildManifest(report, routeFiles, references);
        BuildPackageGroups(report);
        BuildCopyPlan(report);

        report.RouteFileCount = routeFiles.Count;
        report.RequiredBlueprintCount = requiredKeys.Count;
        report.PackageFileCount = report.Files.Count;
        report.MissingFileCount = report.MissingFiles.Count;
        report.TotalBytes = report.Files.Sum(x => x.SizeBytes);
        report.TotalMegabytes = Math.Round(report.TotalBytes / 1024.0 / 1024.0, 2);
        report.PackageScore = CalculateScore(report);
        report.Summary = $"RC8.4 Asset Package Builder ready • Required blueprints: {report.RequiredBlueprintCount:N0} • Package files: {report.PackageFileCount:N0} • Missing: {report.MissingFileCount:N0} • Size: {report.TotalMegabytes:N2} MB • Score: {report.PackageScore:N0}/100.";
        return report;
    }

    public void ExportJson(string filePath, AssetPackageBuilderReport report)
    {
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
    }

    public void ExportCsv(string filePath, AssetPackageBuilderReport report)
    {
        var lines = new List<string> { "Provider,Product,Blueprint,Type,SourcePath,TargetPath,SizeMB,Status,Reason" };
        foreach (var item in report.Files)
        {
            lines.Add(string.Join(',', Escape(item.Provider), Escape(item.Product), Escape(item.Blueprint), Escape(item.Type), Escape(item.SourcePath), Escape(item.TargetPath), item.SizeMegabytes.ToString("0.##"), Escape(item.Status), Escape(item.Reason)));
        }
        File.WriteAllLines(filePath, lines, Encoding.UTF8);
    }

    private static void BuildPackageFiles(AssetPackageBuilderReport report, string assetsPath, HashSet<string> requiredKeys, IReadOnlyList<AssetGraphNode> graphNodes)
    {
        var nodeMap = graphNodes
            .Where(x => !string.IsNullOrWhiteSpace(x.Path))
            .GroupBy(x => BuildKey(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var key in requiredKeys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            var parts = key.Split('|');
            var provider = parts.Length > 0 ? parts[0] : string.Empty;
            var product = parts.Length > 1 ? parts[1] : string.Empty;
            var blueprint = parts.Length > 2 ? parts[2] : string.Empty;
            var source = nodeMap.TryGetValue(key, out var node) ? node.Path : Path.Combine(assetsPath, provider, product, blueprint);

            if (!File.Exists(source))
            {
                report.MissingFiles.Add(new AssetPackageMissingFile
                {
                    Provider = provider,
                    Product = product,
                    Blueprint = blueprint,
                    ExpectedPath = source,
                    Reason = "Required blueprint was referenced by route analysis but was not found in the selected Assets folder."
                });
                continue;
            }

            var target = Path.Combine("Assets", provider, product, blueprint).Replace('/', '\\');
            report.Files.Add(new AssetPackageFileItem
            {
                Provider = provider,
                Product = product,
                Blueprint = blueprint,
                Type = AssetDatabaseIndex.GuessType(blueprint),
                SourcePath = source,
                TargetPath = target,
                SizeBytes = GetLengthSafe(source),
                Status = "Ready",
                Reason = "Required by selected route or dependency graph."
            });
        }

        report.Files = report.Files
            .GroupBy(x => x.SourcePath, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void BuildMissingFiles(AssetPackageBuilderReport report, HashSet<string> requiredKeys, IReadOnlyList<AssetGraphNode> graphNodes)
    {
        var known = new HashSet<string>(graphNodes.Select(x => BuildKey(x.Provider, x.Product, x.Blueprint)), StringComparer.OrdinalIgnoreCase);
        var ready = new HashSet<string>(report.Files.Select(x => BuildKey(x.Provider, x.Product, x.Blueprint)), StringComparer.OrdinalIgnoreCase);
        foreach (var key in requiredKeys.Where(x => !known.Contains(x) && !ready.Contains(x)).Take(1000))
        {
            if (report.MissingFiles.Any(x => BuildKey(x.Provider, x.Product, x.Blueprint).Equals(key, StringComparison.OrdinalIgnoreCase))) continue;
            var parts = key.Split('|');
            report.MissingFiles.Add(new AssetPackageMissingFile
            {
                Provider = parts.Length > 0 ? parts[0] : string.Empty,
                Product = parts.Length > 1 ? parts[1] : string.Empty,
                Blueprint = parts.Length > 2 ? parts[2] : string.Empty,
                ExpectedPath = string.Empty,
                Reason = "Required item is not present in the current intelligence graph. Rebuild Asset Intelligence or install the package."
            });
        }
    }

    private static void BuildManifest(AssetPackageBuilderReport report, IReadOnlyList<string> routeFiles, IReadOnlyList<PackageRouteReference> references)
    {
        report.Manifest.Add(new AssetPackageManifestItem { Key = "Package", Value = report.PackageName });
        report.Manifest.Add(new AssetPackageManifestItem { Key = "RoutePath", Value = report.RoutePath });
        report.Manifest.Add(new AssetPackageManifestItem { Key = "AssetsPath", Value = report.AssetsPath });
        report.Manifest.Add(new AssetPackageManifestItem { Key = "CreatedUtc", Value = report.CreatedAtUtc.ToString("u") });
        report.Manifest.Add(new AssetPackageManifestItem { Key = "RouteFiles", Value = routeFiles.Count.ToString("N0") });
        report.Manifest.Add(new AssetPackageManifestItem { Key = "RouteReferences", Value = references.Count.ToString("N0") });
    }

    private static void BuildPackageGroups(AssetPackageBuilderReport report)
    {
        report.Groups = report.Files
            .GroupBy(x => x.PackageName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AssetPackageGroupItem
            {
                PackageName = g.Key,
                Provider = g.First().Provider,
                Product = g.First().Product,
                FileCount = g.Count(),
                TotalBytes = g.Sum(x => x.SizeBytes),
                Recommendation = "Include in minimal route asset package."
            })
            .OrderByDescending(x => x.TotalBytes)
            .ThenBy(x => x.PackageName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void BuildCopyPlan(AssetPackageBuilderReport report)
    {
        report.CopyPlan.Add(new AssetPackageCopyStep { Step = 1, Action = "Create package folder", Detail = "Create an empty export folder outside Train Simulator Classic." });
        report.CopyPlan.Add(new AssetPackageCopyStep { Step = 2, Action = "Copy files", Detail = "Copy every Ready file using SourcePath → TargetPath while preserving Assets\\Provider\\Product structure." });
        report.CopyPlan.Add(new AssetPackageCopyStep { Step = 3, Action = "Write manifest", Detail = "Save JSON/CSV manifest with package name, route path, file count, size and missing items." });
        report.CopyPlan.Add(new AssetPackageCopyStep { Step = 4, Action = "Validate", Detail = "Test the route on a clean backup installation before distributing the package." });
    }

    private static int CalculateScore(AssetPackageBuilderReport report)
    {
        var penalty = Math.Min(80, report.MissingFiles.Count * 4 + (report.Files.Count == 0 ? 30 : 0));
        return Math.Max(20, 100 - penalty);
    }

    private static string BuildPackageName(string? routePath)
    {
        var name = string.IsNullOrWhiteSpace(routePath) ? "RouteAssetPackage" : new DirectoryInfo(routePath).Name;
        foreach (var ch in Path.GetInvalidFileNameChars()) name = name.Replace(ch, '_');
        return name + "_AssetPackage_RC8_4";
    }

    private static IEnumerable<string> EnumerateRouteFiles(string routePath)
    {
        var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".bin", ".xml", ".lua", ".dcsv", ".csv", ".txt" };
        return EnumerateFilesSafe(routePath).Where(x => extensions.Contains(Path.GetExtension(x)));
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root)
    {
        return FileSystemSafety.EnumerateFiles(root);
    }

    private static IEnumerable<PackageRouteReference> ExtractAssetReferences(IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            string text;
            try { text = File.ReadAllText(file); } catch { continue; }
            foreach (var reference in ExtractReferencesFromText(text))
            {
                reference.RouteFile = file;
                yield return reference;
            }
        }
    }

    private static IEnumerable<PackageRouteReference> ExtractReferencesFromText(string text)
    {
        var normalized = text.Replace('/', '\\');
        var tokens = normalized.Split(new[] { '<', '>', '"', '\'', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in tokens)
        {
            var token = raw.Trim();
            if (token.Length < 8 || !token.Contains('\\')) continue;
            var parts = token.Split('\\', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i <= parts.Length - 3; i++)
            {
                var provider = Clean(parts[i]);
                var product = Clean(parts[i + 1]);
                var tail = string.Join('\\', parts.Skip(i + 2)).Trim();
                if (!LooksLikeProviderProduct(provider, product) || !LooksLikeBlueprint(tail)) continue;
                yield return new PackageRouteReference { Provider = provider, Product = product, Blueprint = tail };
                break;
            }
        }
    }

    private static bool LooksLikeProviderProduct(string provider, string product)
    {
        return !string.IsNullOrWhiteSpace(provider) && !string.IsNullOrWhiteSpace(product)
            && provider.Length < 120 && product.Length < 120
            && provider.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && product.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    private static bool LooksLikeBlueprint(string value)
    {
        var lower = value.ToLowerInvariant();
        return lower.EndsWith(".bin") || lower.EndsWith(".xml") || lower.EndsWith(".proxyxml") || lower.Contains("scenery\\") || lower.Contains("railvehicles\\") || lower.Contains("railnetwork\\") || lower.Contains("audio\\");
    }

    private static string Clean(string value) => value.Trim().Trim('\0').Trim();
    private static string BuildKey(string provider, string product, string blueprint) => string.Join('|', provider.Trim(), product.Trim(), (blueprint ?? string.Empty).Replace('/', '\\').Trim().TrimStart('\\'));
    private static long GetLengthSafe(string path) { try { return new FileInfo(path).Length; } catch { return 0; } }
    private static string Escape(string value) => string.IsNullOrEmpty(value) ? string.Empty : '"' + value.Replace("\"", "\"\"") + '"';

    private sealed class PackageRouteReference
    {
        public string Provider { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
        public string Blueprint { get; set; } = string.Empty;
        public string RouteFile { get; set; } = string.Empty;
    }
}
