using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RouteOptimizerService
{
    public RouteOptimizerReport Analyze(string routePath, string assetsPath, AssetIntelligenceReport intelligence, IReadOnlyList<AssetItem> missingAssets)
    {
        var report = new RouteOptimizerReport
        {
            RoutePath = routePath ?? string.Empty,
            AssetsPath = assetsPath ?? string.Empty,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            report.Summary = "Select a valid route folder before building RC8.3 Route Optimizer analysis.";
            return report;
        }

        if (string.IsNullOrWhiteSpace(assetsPath) || !Directory.Exists(assetsPath))
        {
            report.Summary = "Select a valid Assets folder before building RC8.3 Route Optimizer analysis.";
            return report;
        }

        var routeFiles = EnumerateRouteFiles(routePath).ToList();
        var routeReferences = ExtractAssetReferences(routeFiles).ToList();
        var directKeys = new HashSet<string>(routeReferences.Select(x => BuildKey(x.Provider, x.Product, x.Blueprint)), StringComparer.OrdinalIgnoreCase);

        var intelligenceNodes = intelligence.GraphNodes ?? new List<AssetGraphNode>();
        var transitiveKeys = new HashSet<string>(directKeys, StringComparer.OrdinalIgnoreCase);
        foreach (var node in intelligenceNodes.Where(x => x.RouteUsageCount > 0 || directKeys.Contains(BuildKey(x.Provider, x.Product, x.Blueprint))))
        {
            transitiveKeys.Add(BuildKey(node.Provider, node.Product, node.Blueprint));
        }

        BuildRouteUsage(report, routeReferences, routeFiles.Count);
        BuildOptimizationCandidates(report, assetsPath, intelligenceNodes, transitiveKeys);
        BuildMissingImpact(report, missingAssets);
        BuildPackagePlan(report, intelligence.PackageIntegrity, transitiveKeys);
        BuildSafetyPlan(report);

        report.RouteFileCount = routeFiles.Count;
        report.DirectReferenceCount = directKeys.Count;
        report.RequiredAssetCount = transitiveKeys.Count;
        report.UnusedCandidateCount = report.Candidates.Count(x => x.Category.Equals("Unused Candidate", StringComparison.OrdinalIgnoreCase));
        report.HeavyAssetCount = report.Candidates.Count(x => x.Category.Equals("Heavy Asset", StringComparison.OrdinalIgnoreCase));
        report.CleanupCandidateCount = report.Candidates.Count(x => x.Category.Contains("Cleanup", StringComparison.OrdinalIgnoreCase));
        report.EstimatedRecoverableBytes = report.Candidates.Where(x => x.SafeAction.Contains("Archive", StringComparison.OrdinalIgnoreCase) || x.SafeAction.Contains("Review", StringComparison.OrdinalIgnoreCase)).Sum(x => x.SizeBytes);
        report.EstimatedRecoverableMegabytes = Math.Round(report.EstimatedRecoverableBytes / 1024.0 / 1024.0, 2);
        report.OptimizationScore = CalculateScore(report);
        report.Summary = $"RC8.3 Route Optimizer ready • Route files: {report.RouteFileCount:N0} • Direct refs: {report.DirectReferenceCount:N0} • Required assets: {report.RequiredAssetCount:N0} • Candidates: {report.Candidates.Count:N0} • Recoverable review size: {report.EstimatedRecoverableMegabytes:N2} MB • Score: {report.OptimizationScore:N0}/100.";
        return report;
    }

    public void ExportJson(string filePath, RouteOptimizerReport report)
    {
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
    }

    public void ExportCsv(string filePath, RouteOptimizerReport report)
    {
        var lines = new List<string> { "Category,Provider,Product,Blueprint,Type,SizeMB,RouteUsage,Confidence,SafeAction,Risk,Reason" };
        foreach (var item in report.Candidates)
        {
            lines.Add(string.Join(',', Escape(item.Category), Escape(item.Provider), Escape(item.Product), Escape(item.Blueprint), Escape(item.Type), item.SizeMegabytes.ToString("0.##"), item.RouteUsageCount.ToString(), item.Confidence.ToString(), Escape(item.SafeAction), Escape(item.Risk), Escape(item.Reason)));
        }

        File.WriteAllLines(filePath, lines, Encoding.UTF8);
    }

    private static void BuildRouteUsage(RouteOptimizerReport report, IReadOnlyList<RouteAssetReference> refs, int routeFileCount)
    {
        foreach (var group in refs.GroupBy(x => BuildKey(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase))
        {
            var first = group.First();
            var files = group.Select(x => x.RouteFile).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
            report.RouteUsage.Add(new RouteOptimizerUsageItem
            {
                Provider = first.Provider,
                Product = first.Product,
                Blueprint = first.Blueprint,
                Type = AssetDatabaseIndex.GuessType(first.Blueprint),
                UsageCount = group.Count(),
                RouteFileCount = files.Count,
                RouteFiles = string.Join("; ", files.Select(Path.GetFileName)),
                Importance = files.Count > Math.Max(1, routeFileCount / 20) ? "High" : files.Count > 2 ? "Medium" : "Low"
            });
        }

        report.RouteUsage = report.RouteUsage
            .OrderByDescending(x => x.RouteFileCount)
            .ThenByDescending(x => x.UsageCount)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .Take(1000)
            .ToList();
    }

    private static void BuildOptimizationCandidates(RouteOptimizerReport report, string assetsPath, IReadOnlyList<AssetGraphNode> nodes, HashSet<string> requiredKeys)
    {
        var uniqueNodes = nodes
            .Where(x => !string.IsNullOrWhiteSpace(x.Path))
            .GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .ToList();

        foreach (var node in uniqueNodes)
        {
            var key = BuildKey(node.Provider, node.Product, node.Blueprint);
            var size = GetLengthSafe(node.Path);
            if (!requiredKeys.Contains(key) && node.ReverseReferenceCount == 0 && node.RouteUsageCount == 0)
            {
                report.Candidates.Add(new RouteOptimizerCandidate
                {
                    Category = "Unused Candidate",
                    Provider = node.Provider,
                    Product = node.Product,
                    Blueprint = node.Blueprint,
                    Type = node.Type,
                    Path = node.Path,
                    SizeBytes = size,
                    RouteUsageCount = 0,
                    Confidence = 74,
                    SafeAction = "Archive after backup review",
                    Risk = "Medium",
                    Reason = "Asset is not referenced by the selected route analysis and has no reverse references in the current graph."
                });
            }
            else if (size > 5 * 1024 * 1024 && requiredKeys.Contains(key))
            {
                report.Candidates.Add(new RouteOptimizerCandidate
                {
                    Category = "Heavy Asset",
                    Provider = node.Provider,
                    Product = node.Product,
                    Blueprint = node.Blueprint,
                    Type = node.Type,
                    Path = node.Path,
                    SizeBytes = size,
                    RouteUsageCount = Math.Max(1, node.RouteUsageCount),
                    Confidence = 60,
                    SafeAction = "Keep, optimize later",
                    Risk = "Low",
                    Reason = "Large required asset. Do not delete; candidate for future geometry/texture optimization workflow."
                });
            }
        }

        foreach (var dir in EnumerateEmptyFolders(assetsPath).Take(500))
        {
            report.Candidates.Add(new RouteOptimizerCandidate
            {
                Category = "Empty Folder Cleanup",
                Provider = GetProvider(assetsPath, dir),
                Product = GetProduct(assetsPath, dir),
                Blueprint = Path.GetRelativePath(assetsPath, dir).Replace('/', '\\'),
                Type = "Folder",
                Path = dir,
                SizeBytes = 0,
                RouteUsageCount = 0,
                Confidence = 95,
                SafeAction = "Delete empty folder",
                Risk = "Low",
                Reason = "Folder contains no files and can be cleaned after confirming no installer is currently using it."
            });
        }

        report.Candidates = report.Candidates
            .OrderBy(x => x.RiskRank)
            .ThenByDescending(x => x.SizeBytes)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .Take(1500)
            .ToList();
    }

    private static void BuildMissingImpact(RouteOptimizerReport report, IReadOnlyList<AssetItem> missingAssets)
    {
        foreach (var item in missingAssets.Take(1000))
        {
            report.Impact.Add(new RouteOptimizerImpactItem
            {
                Severity = string.IsNullOrWhiteSpace(item.Provider) ? "High" : "Medium",
                Provider = item.Provider,
                Product = item.Product,
                Blueprint = item.Blueprint,
                Area = item.Type,
                Impact = "Route may show invisible objects, broken consists, missing track/loft assets or scenario loading warnings.",
                Recommendation = string.IsNullOrWhiteSpace(item.Provider) ? "Inspect original reference manually." : "Install or repair Provider/Product package before optimization cleanup."
            });
        }
    }

    private static void BuildPackagePlan(RouteOptimizerReport report, IReadOnlyList<PackageIntegrityItem> packages, HashSet<string> requiredKeys)
    {
        foreach (var pkg in packages.Take(1000))
        {
            var requiredCount = requiredKeys.Count(x => x.StartsWith(pkg.Provider + "|" + pkg.Product + "|", StringComparison.OrdinalIgnoreCase));
            if (requiredCount == 0 && pkg.BlueprintCount > 0)
            {
                report.PackagePlan.Add(new RouteOptimizerPackagePlanItem
                {
                    Provider = pkg.Provider,
                    Product = pkg.Product,
                    RequiredBlueprints = 0,
                    TotalBlueprints = pkg.BlueprintCount,
                    IntegrityScore = pkg.IntegrityScore,
                    Recommendation = "Not required by selected route graph. Keep installed, or archive only after checking other routes.",
                    Priority = 3
                });
            }
            else if (requiredCount > 0)
            {
                report.PackagePlan.Add(new RouteOptimizerPackagePlanItem
                {
                    Provider = pkg.Provider,
                    Product = pkg.Product,
                    RequiredBlueprints = requiredCount,
                    TotalBlueprints = pkg.BlueprintCount,
                    IntegrityScore = pkg.IntegrityScore,
                    Recommendation = pkg.IntegrityScore < 90 ? "Required package has integrity issues. Repair before optimizing." : "Required package. Keep installed.",
                    Priority = pkg.IntegrityScore < 90 ? 0 : 1
                });
            }
        }

        report.PackagePlan = report.PackagePlan.OrderBy(x => x.Priority).ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void BuildSafetyPlan(RouteOptimizerReport report)
    {
        report.SafetyPlan.Add(new RouteOptimizerSafetyStep { Step = 1, Action = "Create backup", Detail = "Copy the selected route folder and any candidate asset folders before cleanup." });
        report.SafetyPlan.Add(new RouteOptimizerSafetyStep { Step = 2, Action = "Repair first", Detail = "Resolve missing/broken dependencies before deleting or archiving anything." });
        report.SafetyPlan.Add(new RouteOptimizerSafetyStep { Step = 3, Action = "Archive, do not delete", Detail = "Move medium-risk candidates to a quarantine folder before permanent deletion." });
        report.SafetyPlan.Add(new RouteOptimizerSafetyStep { Step = 4, Action = "Test route", Detail = "Load route and scenarios in Train Simulator Classic after every cleanup batch." });
    }

    private static int CalculateScore(RouteOptimizerReport report)
    {
        var penalty = Math.Min(60, report.Impact.Count * 2 + report.Candidates.Count(x => x.Risk.Equals("Medium", StringComparison.OrdinalIgnoreCase)) / 10);
        return Math.Max(40, 100 - penalty);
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

    private static IEnumerable<string> EnumerateEmptyFolders(string root)
    {
        foreach (var dir in FileSystemSafety.EnumerateDirectories(root))
        {
            bool hasAny;
            try { hasAny = Directory.EnumerateFileSystemEntries(dir).Any(); } catch { hasAny = true; }
            if (!hasAny) yield return dir;
        }
    }

    private static IEnumerable<RouteAssetReference> ExtractAssetReferences(IEnumerable<string> files)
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

    private static IEnumerable<RouteAssetReference> ExtractReferencesFromText(string text)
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
                yield return new RouteAssetReference { Provider = provider, Product = product, Blueprint = tail };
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
    private static string GetProvider(string root, string path) => Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).FirstOrDefault() ?? string.Empty;
    private static string GetProduct(string root, string path)
    {
        var parts = Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Length > 1 ? parts[1] : string.Empty;
    }
    private static string Escape(string value) => string.IsNullOrEmpty(value) ? string.Empty : '"' + value.Replace("\"", "\"\"") + '"';

    private sealed class RouteAssetReference
    {
        public string Provider { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
        public string Blueprint { get; set; } = string.Empty;
        public string RouteFile { get; set; } = string.Empty;
    }
}
