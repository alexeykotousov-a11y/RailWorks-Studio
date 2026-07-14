using System.Security.Cryptography;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetLibraryManagementPlatformService
{
    public AssetLibraryManagementReport Build(string assetsPath, string routePath, AssetManagerReport managerReport, AssetIntelligenceReport intelligenceReport, AssetPackageBuilderReport packageBuilderReport)
    {
        var index = AssetDatabaseIndex.LoadOrBuild(assetsPath);
        var entries = index.Entries.Values.DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList();
        var packages = entries
            .GroupBy(x => Key(x.Provider, x.Product), StringComparer.OrdinalIgnoreCase)
            .Select(g => new LibraryPackageRegistryItem
            {
                Provider = g.First().Provider,
                Product = g.First().Product,
                BlueprintCount = g.Count(x => x.Type.Contains("Blueprint", StringComparison.OrdinalIgnoreCase) || x.Path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) || x.Path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)),
                FileCount = g.Count(),
                TotalBytes = g.Sum(x => x.Length),
                LastModifiedUtc = new DateTime(Math.Max(g.Max(x => x.LastWriteUtcTicks), DateTime.MinValue.Ticks), DateTimeKind.Utc),
                RegistryStatus = g.Count() >= 3 ? "Registered" : "Small / verify",
                Recommendation = g.Count() >= 3 ? "Keep in managed library registry." : "Verify package identity before commercial deployment."
            })
            .OrderBy(x => x.Provider).ThenBy(x => x.Product).ToList();

        var installed = packages.Select(p => new InstalledPackageDetectorItem
        {
            Provider = p.Provider,
            Product = p.Product,
            BlueprintCount = p.BlueprintCount,
            CompletenessScore = CalculateCompleteness(p),
            Status = p.FileCount > 0 ? "Installed" : "Unknown",
            Evidence = $"{p.FileCount:N0} files, {p.BlueprintCount:N0} blueprint-like files, {p.SizeMegabytes:N2} MB"
        }).OrderByDescending(x => x.CompletenessScore).ToList();

        var backups = BuildBackupPlan(assetsPath, packages);
        var restore = BuildRestorePlan(backups, packages);
        var duplicateGroups = BuildDuplicateGroups(assetsPath, entries);
        var usageResult = BuildAssetUsage(routePath, entries);
        var cleanupPlan = BuildCleanupPlan(usageResult.Usage, usageResult.Unused, duplicateGroups);
        var browser = BuildVisualLibraryBrowser(entries);
        var browserProducts = browser.SelectMany(x => x.Products).OrderBy(x => x.Provider).ThenBy(x => x.Product).ToList();
        var browserBlueprints = browserProducts.SelectMany(x => x.Blueprints).OrderBy(x => x.Provider).ThenBy(x => x.Product).ThenBy(x => x.Blueprint).Take(5000).ToList();
        var statisticsItems = BuildStatisticsItems(entries, packages, duplicateGroups, usageResult, cleanupPlan, browser);
        var largestPackages = BuildLargestPackages(packages, entries.Sum(x => x.Length));
        var issues = BuildIntegrityIssues(packages, managerReport, intelligenceReport, packageBuilderReport, duplicateGroups);

        var score = Math.Clamp(100 - issues.Count(x => x.Severity == "Critical") * 12 - issues.Count(x => x.Severity == "Warning") * 5, 0, 100);
        var report = new AssetLibraryManagementReport
        {
            AssetsPath = assetsPath,
            RegistryPath = System.IO.Path.Combine(assetsPath, "_RailWorksStudio", "PackageRegistry.json"),
            ProviderCount = packages.Select(x => x.Provider).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            PackageCount = packages.Count,
            InstalledPackageCount = installed.Count(x => x.Status == "Installed"),
            BackupCount = backups.Count,
            RestorePointCount = restore.Count,
            IntegrityIssueCount = issues.Count,
            DuplicateGroupCount = duplicateGroups.Count,
            DuplicateFileCount = duplicateGroups.Sum(x => x.Count),
            DuplicateWastedBytes = duplicateGroups.Sum(x => x.WastedBytes),
            UsedAssetCount = usageResult.Usage.Count(x => x.RouteUsageCount > 0),
            UnusedAssetCount = usageResult.Unused.Count,
            RouteReferenceCount = usageResult.RouteReferences,
            RouteFileScanCount = usageResult.RouteFiles.Count,
            UnusedCandidateBytes = usageResult.Unused.Sum(x => x.SizeBytes),
            CleanupProtectedCount = cleanupPlan.Count(x => x.SafetyStatus == "Protected"),
            CleanupReviewCount = cleanupPlan.Count(x => x.SafetyStatus == "Review"),
            CleanupReadyCount = cleanupPlan.Count(x => x.SafetyStatus == "Ready for backup move"),
            CleanupPotentialBytes = cleanupPlan.Where(x => x.SafetyStatus != "Protected").Sum(x => x.SizeBytes),
            BrowserProviderCount = browser.Count,
            BrowserProductCount = browserProducts.Count,
            BrowserBlueprintCount = browserBlueprints.Count,
            BrowserFileCount = entries.Count,
            StatisticsTotalFileCount = entries.Count,
            StatisticsTotalBytes = entries.Sum(x => x.Length),
            StatisticsBlueprintLikeCount = entries.Count(IsBlueprintLike),
            StatisticsModelCount = entries.Count(x => IsExtension(x.Path, ".geopcdx")),
            StatisticsTextureCount = entries.Count(x => IsExtension(x.Path, ".tgpcdx") || IsExtension(x.Path, ".dds")),
            StatisticsAudioCount = entries.Count(x => IsExtension(x.Path, ".dav") || IsExtension(x.Path, ".wav")),
            StatisticsScenarioFileCount = entries.Count(x => x.Path.Contains("Scenario", StringComparison.OrdinalIgnoreCase)),
            StatisticsLargestPackageCount = largestPackages.Count,
            CommercialScore = score,
            PackageRegistry = packages,
            InstalledPackages = installed,
            Backups = backups,
            RestorePoints = restore,
            IntegrityIssues = issues,
            DuplicateGroups = duplicateGroups,
            AssetUsage = usageResult.Usage,
            UnusedAssetCandidates = usageResult.Unused,
            RouteUsageFiles = usageResult.RouteFiles,
            CleanupPlan = cleanupPlan,
            BrowserProviders = browser,
            BrowserProducts = browserProducts,
            BrowserBlueprints = browserBlueprints,
            StatisticsItems = statisticsItems,
            LargestPackages = largestPackages
        };

        report.CommercialMetrics.AddRange(new[]
        {
            new CommercialDashboardMetric { Metric = "Managed packages", Value = report.PackageCount.ToString("N0"), Status = report.PackageCount > 0 ? "OK" : "Empty", BusinessMeaning = "How many provider/product packages can be managed as a commercial library." },
            new CommercialDashboardMetric { Metric = "Installed packages", Value = report.InstalledPackageCount.ToString("N0"), Status = "OK", BusinessMeaning = "Packages detected in the current RailWorks Assets folder." },
            new CommercialDashboardMetric { Metric = "Backup plans", Value = report.BackupCount.ToString("N0"), Status = report.BackupCount > 0 ? "OK" : "Review", BusinessMeaning = "Backup scopes prepared before repair, cleanup or optimization actions." },
            new CommercialDashboardMetric { Metric = "Restore points", Value = report.RestorePointCount.ToString("N0"), Status = report.RestorePointCount > 0 ? "OK" : "Review", BusinessMeaning = "Restore entries available for safe rollback planning." },
            new CommercialDashboardMetric { Metric = "Integrity issues", Value = report.IntegrityIssueCount.ToString("N0"), Status = report.IntegrityIssueCount == 0 ? "Clean" : "Attention", BusinessMeaning = "Commercial support risk before selling a managed library workflow." },
            new CommercialDashboardMetric { Metric = "Duplicate groups", Value = report.DuplicateGroupCount.ToString("N0"), Status = report.DuplicateGroupCount == 0 ? "Clean" : "Optimize", BusinessMeaning = "Identical files detected by SHA-256 across the Assets library." },
            new CommercialDashboardMetric { Metric = "Recoverable duplicate size", Value = Math.Round(report.DuplicateWastedBytes / 1024.0 / 1024.0, 2).ToString("N2") + " MB", Status = report.DuplicateWastedBytes == 0 ? "Clean" : "Savings", BusinessMeaning = "Estimated storage savings if duplicated copies are reviewed and cleaned safely." },
            new CommercialDashboardMetric { Metric = "Used assets", Value = report.UsedAssetCount.ToString("N0"), Status = report.UsedAssetCount > 0 ? "Mapped" : "Route needed", BusinessMeaning = "Assets detected as used by the selected route files." },
            new CommercialDashboardMetric { Metric = "Unused candidates", Value = report.UnusedAssetCount.ToString("N0"), Status = report.UnusedAssetCount == 0 ? "Clean" : "Review", BusinessMeaning = "Assets not referenced by the selected route context. They are review candidates, not auto-delete targets." },
            new CommercialDashboardMetric { Metric = "Unused candidate size", Value = Math.Round(report.UnusedCandidateBytes / 1024.0 / 1024.0, 2).ToString("N2") + " MB", Status = report.UnusedCandidateBytes == 0 ? "Clean" : "Potential", BusinessMeaning = "Estimated size of route-unused candidates for safe cleanup review." },
            new CommercialDashboardMetric { Metric = "Cleanup protected", Value = report.CleanupProtectedCount.ToString("N0"), Status = "Safe", BusinessMeaning = "Items blocked from cleanup because the selected route references them or the file type is high-risk." },
            new CommercialDashboardMetric { Metric = "Cleanup review", Value = report.CleanupReviewCount.ToString("N0"), Status = report.CleanupReviewCount == 0 ? "Clean" : "Review", BusinessMeaning = "Items that require manual verification and backup before moving out of Assets." },
            new CommercialDashboardMetric { Metric = "Cleanup ready candidates", Value = report.CleanupReadyCount.ToString("N0"), Status = report.CleanupReadyCount == 0 ? "Clean" : "Preview", BusinessMeaning = "Low-risk preview candidates for backup-move cleanup. RC9.1.4 never deletes automatically." },
            new CommercialDashboardMetric { Metric = "Cleanup potential size", Value = Math.Round(report.CleanupPotentialBytes / 1024.0 / 1024.0, 2).ToString("N2") + " MB", Status = report.CleanupPotentialBytes == 0 ? "Clean" : "Potential", BusinessMeaning = "Estimated size that could be moved to backup after manual confirmation." },
            new CommercialDashboardMetric { Metric = "Visual browser nodes", Value = $"{report.BrowserProviderCount:N0} providers / {report.BrowserProductCount:N0} products", Status = report.BrowserProviderCount > 0 ? "Ready" : "Empty", BusinessMeaning = "Provider → Product → Blueprint navigation tree prepared for the commercial library browser." },
            new CommercialDashboardMetric { Metric = "Browser blueprint rows", Value = report.BrowserBlueprintCount.ToString("N0"), Status = report.BrowserBlueprintCount > 0 ? "Indexed" : "Empty", BusinessMeaning = "Blueprint-level rows available for search and visual library inspection." },
            new CommercialDashboardMetric { Metric = "Commercial readiness", Value = report.CommercialScore + "%", Status = report.CommercialScore >= 85 ? "Ready" : report.CommercialScore >= 65 ? "Pilot" : "Needs work", BusinessMeaning = "Overall readiness of the asset library for customer-facing management features." }
        });

        report.Summary = $"RC9.1.6 Statistics Dashboard ready • Providers: {report.ProviderCount:N0} • Packages: {report.PackageCount:N0} • Files: {report.StatisticsTotalFileCount:N0} • Size: {Math.Round(report.StatisticsTotalBytes / 1024.0 / 1024.0, 2):N2} MB • Models: {report.StatisticsModelCount:N0} • Textures: {report.StatisticsTextureCount:N0} • Cleanup potential: {Math.Round(report.CleanupPotentialBytes / 1024.0 / 1024.0, 2):N2} MB • Commercial readiness: {report.CommercialScore}%";
        return report;
    }

    public void ExportJson(string filePath, AssetLibraryManagementReport report)
    {
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    public void ExportRegistry(string filePath, AssetLibraryManagementReport report)
    {
        var registry = new { report.CreatedAtUtc, report.AssetsPath, report.ProviderCount, report.PackageCount, Packages = report.PackageRegistry };
        File.WriteAllText(filePath, JsonSerializer.Serialize(registry, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static List<LibraryBackupItem> BuildBackupPlan(string assetsPath, IReadOnlyList<LibraryPackageRegistryItem> packages)
    {
        var root = System.IO.Path.Combine(assetsPath, "_RailWorksStudio", "Backups");
        return packages.OrderByDescending(x => x.TotalBytes).Take(30).Select(p => new LibraryBackupItem
        {
            BackupName = $"Backup_{SafeName(p.Provider)}_{SafeName(p.Product)}",
            Scope = p.PackageName,
            PackageCount = 1,
            EstimatedBytes = p.TotalBytes,
            TargetPath = System.IO.Path.Combine(root, SafeName(p.Provider), SafeName(p.Product)),
            Recommendation = "Create backup before cleanup, repair or package replacement."
        }).ToList();
    }

    private static List<LibraryRestorePointItem> BuildRestorePlan(IReadOnlyList<LibraryBackupItem> backups, IReadOnlyList<LibraryPackageRegistryItem> packages)
    {
        return backups.Take(30).Select((b, i) => new LibraryRestorePointItem
        {
            RestorePoint = $"RP-{i + 1:000}",
            PackageName = b.Scope,
            SourcePath = b.TargetPath,
            SafetyNote = "Restore plan only. No files are changed automatically in RC9.0."
        }).ToList();
    }


    private static List<LibraryStatisticsItem> BuildStatisticsItems(IReadOnlyList<AssetIndexEntry> entries, IReadOnlyList<LibraryPackageRegistryItem> packages, IReadOnlyList<LibraryDuplicateGroupItem> duplicateGroups, LibraryUsageBuildResult usageResult, IReadOnlyList<LibraryCleanupPlanItem> cleanupPlan, IReadOnlyList<LibraryProviderNode> browser)
    {
        var totalBytes = entries.Sum(x => x.Length);
        var totalFiles = entries.Count;
        var blueprintLike = entries.Count(IsBlueprintLike);
        var models = entries.Count(x => IsExtension(x.Path, ".geopcdx"));
        var textures = entries.Count(x => IsExtension(x.Path, ".tgpcdx") || IsExtension(x.Path, ".dds"));
        var audio = entries.Count(x => IsExtension(x.Path, ".dav") || IsExtension(x.Path, ".wav"));
        var configs = entries.Count(x => IsExtension(x.Path, ".bin") || IsExtension(x.Path, ".xml"));
        var totalMb = Math.Round(totalBytes / 1024.0 / 1024.0, 2);
        var duplicateMb = Math.Round(duplicateGroups.Sum(x => x.WastedBytes) / 1024.0 / 1024.0, 2);
        var cleanupMb = Math.Round(cleanupPlan.Where(x => x.SafetyStatus != "Protected").Sum(x => x.SizeBytes) / 1024.0 / 1024.0, 2);

        return new List<LibraryStatisticsItem>
        {
            Stat("Library Size", "Indexed files", totalFiles.ToString("N0"), totalFiles > 0 ? "Ready" : "Empty", "Run Library Manager against a real Assets folder."),
            Stat("Library Size", "Total size", totalMb.ToString("N2") + " MB", totalBytes > 0 ? "Measured" : "Empty", "Use this number for backup, cleanup and support planning."),
            Stat("Structure", "Providers", browser.Count.ToString("N0"), browser.Count > 0 ? "Ready" : "Empty", "Provider tree is ready for Visual Library Browser."),
            Stat("Structure", "Packages", packages.Count.ToString("N0"), packages.Count > 0 ? "Ready" : "Empty", "Provider/Product registry is populated."),
            Stat("File Types", "Blueprint/config files", blueprintLike.ToString("N0"), blueprintLike > 0 ? "Indexed" : "Review", "Core files for dependencies, scenarios and route references."),
            Stat("File Types", "3D models GeoPcDx", models.ToString("N0"), models > 0 ? "Indexed" : "Review", "Heavy visual models that often affect disk size and loading."),
            Stat("File Types", "Textures", textures.ToString("N0"), textures > 0 ? "Indexed" : "Review", "Texture files are important for package size analysis."),
            Stat("File Types", "Audio", audio.ToString("N0"), audio > 0 ? "Indexed" : "Optional", "Audio files can be large but are usually lower cleanup priority."),
            Stat("File Types", "BIN/XML", configs.ToString("N0"), configs > 0 ? "Indexed" : "Review", "Configuration files are high-risk and should not be cleaned blindly."),
            Stat("Optimization", "Duplicate groups", duplicateGroups.Count.ToString("N0"), duplicateGroups.Count == 0 ? "Clean" : "Optimize", "Review duplicated files before any backup-move cleanup."),
            Stat("Optimization", "Duplicate recoverable size", duplicateMb.ToString("N2") + " MB", duplicateMb <= 0 ? "Clean" : "Savings", "Potential duplicate savings after manual review."),
            Stat("Usage", "Used assets", usageResult.Usage.Count(x => x.RouteUsageCount > 0).ToString("N0"), usageResult.RouteReferences > 0 ? "Mapped" : "Route needed", "Assets referenced by selected route files."),
            Stat("Usage", "Unused candidates", usageResult.Unused.Count.ToString("N0"), usageResult.Unused.Count == 0 ? "Clean" : "Review", "Route-unused candidates must be verified before cleanup."),
            Stat("Cleanup", "Protected items", cleanupPlan.Count(x => x.SafetyStatus == "Protected").ToString("N0"), "Safe", "These items are blocked from cleanup by the safety rules."),
            Stat("Cleanup", "Potential cleanup size", cleanupMb.ToString("N2") + " MB", cleanupMb <= 0 ? "Clean" : "Preview", "Preview-only size for backup-move candidates. No automatic deletion."),
        };
    }

    private static List<LibraryPackageSizeItem> BuildLargestPackages(IReadOnlyList<LibraryPackageRegistryItem> packages, long totalBytes)
    {
        return packages
            .OrderByDescending(x => x.TotalBytes)
            .Take(100)
            .Select(x => new LibraryPackageSizeItem
            {
                Provider = x.Provider,
                Product = x.Product,
                PackageName = x.PackageName,
                FileCount = x.FileCount,
                BlueprintCount = x.BlueprintCount,
                TotalBytes = x.TotalBytes,
                ShareOfLibrary = totalBytes <= 0 ? "0%" : Math.Round(x.TotalBytes * 100.0 / totalBytes, 2).ToString("N2") + "%",
                Recommendation = x.TotalBytes > 1024L * 1024L * 1024L ? "Large package. Prioritize for backup and integrity review." : "Normal package size."
            })
            .ToList();
    }

    private static LibraryStatisticsItem Stat(string category, string metric, string value, string status, string recommendation)
    {
        return new LibraryStatisticsItem
        {
            Category = category,
            Metric = metric,
            Value = value,
            Status = status,
            Recommendation = recommendation
        };
    }

    private static bool IsBlueprintLike(AssetIndexEntry entry)
    {
        return entry.Type.Contains("Blueprint", StringComparison.OrdinalIgnoreCase) ||
               IsExtension(entry.Path, ".bin") ||
               IsExtension(entry.Path, ".xml");
    }

    private static bool IsExtension(string path, string extension)
    {
        return path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
    }

    private static List<LibraryProviderNode> BuildVisualLibraryBrowser(IReadOnlyList<AssetIndexEntry> entries)
    {
        return entries
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider))
            .GroupBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key)
            .Select(providerGroup => new LibraryProviderNode
            {
                Provider = providerGroup.Key,
                BlueprintCount = providerGroup.Count(),
                Products = providerGroup
                    .GroupBy(x => string.IsNullOrWhiteSpace(x.Product) ? "_UnknownProduct" : x.Product, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g.Key)
                    .Select(productGroup => new LibraryProductNode
                    {
                        Provider = providerGroup.Key,
                        Product = productGroup.Key,
                        BlueprintCount = productGroup.Count(),
                        Blueprints = productGroup
                            .OrderBy(x => x.Type)
                            .ThenBy(x => x.Blueprint)
                            .Take(1000)
                            .Select(x => new LibraryBlueprintNode
                            {
                                Provider = x.Provider,
                                Product = string.IsNullOrWhiteSpace(x.Product) ? "_UnknownProduct" : x.Product,
                                Blueprint = string.IsNullOrWhiteSpace(x.Blueprint) ? x.Path : x.Blueprint,
                                Type = string.IsNullOrWhiteSpace(x.Type) ? "File" : x.Type,
                                Path = x.Path,
                                SizeBytes = x.Length,
                                ModifiedUtc = new DateTime(Math.Max(x.LastWriteUtcTicks, DateTime.MinValue.Ticks), DateTimeKind.Utc)
                            })
                            .ToList()
                    })
                    .ToList()
            })
            .ToList();
    }

    private sealed class LibraryUsageBuildResult
    {
        public List<LibraryAssetUsageItem> Usage { get; init; } = new();
        public List<LibraryUnusedAssetCandidate> Unused { get; init; } = new();
        public List<LibraryRouteUsageFileItem> RouteFiles { get; init; } = new();
        public int RouteReferences { get; init; }
    }

    private static LibraryUsageBuildResult BuildAssetUsage(string routePath, IReadOnlyList<AssetIndexEntry> entries)
    {
        var usageMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var routeFiles = new List<LibraryRouteUsageFileItem>();
        var candidates = entries
            .Where(x => !string.IsNullOrWhiteSpace(x.Blueprint))
            .Select(x => new
            {
                Key = Key(x.Provider, x.Product, x.Blueprint),
                Blueprint = x.Blueprint,
                SlashBlueprint = x.Blueprint.Replace('\\', '/'),
                FileName = Path.GetFileName(x.Blueprint)
            })
            .Where(x => x.Blueprint.Length >= 4)
            .GroupBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderByDescending(x => x.Blueprint.Length)
            .Take(10000)
            .ToList();

        if (!string.IsNullOrWhiteSpace(routePath) && Directory.Exists(routePath) && candidates.Count > 0)
        {
            foreach (var file in SafeRouteFiles(routePath).Take(6000))
            {
                var text = ReadSmallText(file);
                if (string.IsNullOrWhiteSpace(text)) continue;

                var relativeFile = Path.GetRelativePath(routePath, file).Replace('/', '\\');
                var found = new List<string>();
                foreach (var candidate in candidates)
                {
                    if (text.Contains(candidate.Blueprint, StringComparison.OrdinalIgnoreCase) ||
                        text.Contains(candidate.SlashBlueprint, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!usageMap.TryGetValue(candidate.Blueprint, out var files))
                        {
                            files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            usageMap[candidate.Blueprint] = files;
                        }
                        files.Add(relativeFile);
                        found.Add(candidate.Blueprint);
                    }
                }

                routeFiles.Add(new LibraryRouteUsageFileItem
                {
                    RouteFile = relativeFile,
                    ReferenceCount = found.Count,
                    DetectedBlueprints = string.Join("; ", found.Take(25)),
                    Status = found.Count > 0 ? "References found" : "No indexed assets found"
                });
            }
        }

        var usage = entries.Select(entry =>
        {
            usageMap.TryGetValue(entry.Blueprint, out var files);
            var count = files?.Count ?? 0;
            return new LibraryAssetUsageItem
            {
                Provider = entry.Provider,
                Product = entry.Product,
                Blueprint = entry.Blueprint,
                Type = entry.Type,
                Path = entry.Path,
                SizeBytes = entry.Length,
                RouteUsageCount = count,
                UsedByRouteFiles = files is null ? string.Empty : string.Join("; ", files.Take(40)),
                UsageStatus = count > 0 ? "Used by selected route" : "Unused candidate",
                Recommendation = count > 0 ? "Keep. This asset is referenced by the selected route context." : "Review only. Not referenced by selected route scan; verify globally before cleanup."
            };
        }).OrderByDescending(x => x.RouteUsageCount).ThenByDescending(x => x.SizeBytes).ThenBy(x => x.Provider).ThenBy(x => x.Product).ToList();

        var unused = usage
            .Where(x => x.RouteUsageCount == 0)
            .OrderByDescending(x => x.SizeBytes)
            .Take(2000)
            .Select(x => new LibraryUnusedAssetCandidate
            {
                Provider = x.Provider,
                Product = x.Product,
                Blueprint = x.Blueprint,
                Type = x.Type,
                Path = x.Path,
                SizeBytes = x.SizeBytes,
                Confidence = GuessUnusedConfidence(x),
                Reason = "No reference was found in the selected route files during RC9.1.3 analysis.",
                Recommendation = "Move only after backup and after checking other routes. RC9.1.3 never deletes files automatically."
            })
            .ToList();

        return new LibraryUsageBuildResult
        {
            Usage = usage,
            Unused = unused,
            RouteFiles = routeFiles.OrderByDescending(x => x.ReferenceCount).ThenBy(x => x.RouteFile).Take(2000).ToList(),
            RouteReferences = usageMap.Values.Sum(x => x.Count)
        };
    }


    private static List<LibraryCleanupPlanItem> BuildCleanupPlan(IReadOnlyList<LibraryAssetUsageItem> usage, IReadOnlyList<LibraryUnusedAssetCandidate> unused, IReadOnlyList<LibraryDuplicateGroupItem> duplicateGroups)
    {
        var plan = new List<LibraryCleanupPlanItem>();

        foreach (var item in usage.Where(x => x.RouteUsageCount > 0).OrderByDescending(x => x.SizeBytes).Take(1000))
        {
            plan.Add(new LibraryCleanupPlanItem
            {
                SafetyStatus = "Protected",
                PackageName = item.PackageName,
                Path = item.Path,
                Type = item.Type,
                SizeBytes = item.SizeBytes,
                Confidence = 100,
                PlannedAction = "Block cleanup",
                BlockingReason = $"Referenced by selected route files ({item.RouteUsageCount:N0}).",
                BackupRequired = "Not applicable",
                RestorePlan = "Keep original file in Assets.",
                Recommendation = "Do not move or delete. Route depends on this asset."
            });
        }

        foreach (var item in unused.OrderByDescending(x => x.SizeBytes).Take(1500))
        {
            var risky = IsHighRiskCleanupType(item.Type, item.Blueprint, item.Path);
            var ready = item.Confidence >= 65 && !risky;
            plan.Add(new LibraryCleanupPlanItem
            {
                SafetyStatus = ready ? "Ready for backup move" : "Review",
                PackageName = item.PackageName,
                Path = item.Path,
                Type = item.Type,
                SizeBytes = item.SizeBytes,
                Confidence = item.Confidence,
                PlannedAction = ready ? "Preview backup-move" : "Manual review only",
                BlockingReason = risky ? "High-risk asset class: track, signal, scenario, preload or route-critical file." : item.Reason,
                BackupRequired = "Yes",
                RestorePlan = "Move to _RailWorksStudio/CleanupBackup first; restore by copying back to the original relative path.",
                Recommendation = ready ? "Can be prepared for backup-move preview. Do not delete permanently." : "Check other routes and create backup before any cleanup action."
            });
        }

        foreach (var group in duplicateGroups.OrderByDescending(x => x.WastedBytes).Take(300))
        {
            plan.Add(new LibraryCleanupPlanItem
            {
                SafetyStatus = "Review",
                PackageName = "Duplicate group",
                Path = group.PrimaryPath,
                Type = group.Extension,
                SizeBytes = group.WastedBytes,
                Confidence = 70,
                PlannedAction = "Duplicate cleanup preview",
                BlockingReason = "Identical SHA-256 group detected; choose primary copy manually.",
                BackupRequired = "Yes",
                RestorePlan = "Keep duplicate copies in cleanup backup until route tests pass.",
                Recommendation = "Review duplicate paths. RC9.1.4 only reports potential cleanup actions."
            });
        }

        return plan
            .OrderBy(x => x.SafetyStatus == "Protected" ? 0 : x.SafetyStatus == "Review" ? 1 : 2)
            .ThenByDescending(x => x.SizeBytes)
            .Take(3000)
            .ToList();
    }

    private static bool IsHighRiskCleanupType(string type, string blueprint, string path)
    {
        var text = (type + " " + blueprint + " " + path).ToLowerInvariant();
        return text.Contains("trackrule") || text.Contains("track") || text.Contains("signal") || text.Contains("scenario") || text.Contains("preload") || text.Contains("consist") || text.Contains("routeproperties");
    }

    private static int GuessUnusedConfidence(LibraryAssetUsageItem item)
    {
        var name = (item.Blueprint + " " + item.Type).ToLowerInvariant();
        if (name.Contains("scenario") || name.Contains("preload") || name.Contains("consist")) return 45;
        if (name.Contains("trackrule") || name.Contains("signal") || name.Contains("track")) return 50;
        if (item.SizeBytes > 50L * 1024L * 1024L) return 65;
        return 60;
    }

    private static List<LibraryDuplicateGroupItem> BuildDuplicateGroups(string assetsPath, IReadOnlyList<AssetIndexEntry> entries)
    {
        var duplicateGroups = new List<LibraryDuplicateGroupItem>();
        var candidateGroups = entries
            .Where(x => x.Length > 0 && x.Length <= 256L * 1024L * 1024L)
            .GroupBy(x => x.Length)
            .Where(g => g.Count() > 1)
            .OrderByDescending(g => g.Key)
            .Take(500);

        foreach (var sizeGroup in candidateGroups)
        {
            var hashed = new List<(AssetIndexEntry Entry, string Hash)>();
            foreach (var entry in sizeGroup)
            {
                var fullPath = System.IO.Path.Combine(assetsPath, entry.Path);
                if (!File.Exists(fullPath)) continue;
                try
                {
                    using var stream = File.OpenRead(fullPath);
                    var hash = Convert.ToHexString(SHA256.HashData(stream));
                    hashed.Add((entry, hash));
                }
                catch
                {
                    // Locked or unreadable files are ignored in RC9.1.2; Integrity Monitor handles safety separately.
                }
            }

            foreach (var group in hashed.GroupBy(x => x.Hash).Where(g => g.Count() > 1))
            {
                var ordered = group.Select(x => x.Entry).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList();
                var primary = ordered[0];
                var duplicatePaths = ordered.Skip(1).Select(x => x.Path).Take(20).ToList();
                duplicateGroups.Add(new LibraryDuplicateGroupItem
                {
                    Hash = group.Key,
                    FileName = System.IO.Path.GetFileName(primary.Path),
                    Extension = System.IO.Path.GetExtension(primary.Path),
                    Count = ordered.Count,
                    FileBytes = primary.Length,
                    WastedBytes = primary.Length * (ordered.Count - 1),
                    PrimaryPath = primary.Path,
                    DuplicatePaths = string.Join(Environment.NewLine, duplicatePaths),
                    Recommendation = "Review before cleanup. RC9.1.2 detects identical files only; it does not delete or replace anything automatically."
                });
            }
        }

        return duplicateGroups.OrderByDescending(x => x.WastedBytes).ThenBy(x => x.FileName).Take(250).ToList();
    }

    private static List<LibraryIntegrityMonitorItem> BuildIntegrityIssues(IReadOnlyList<LibraryPackageRegistryItem> packages, AssetManagerReport managerReport, AssetIntelligenceReport intelligenceReport, AssetPackageBuilderReport packageBuilderReport, IReadOnlyList<LibraryDuplicateGroupItem> duplicateGroups)
    {
        var issues = new List<LibraryIntegrityMonitorItem>();
        foreach (var p in packages.Where(x => x.FileCount < 3).Take(50))
        {
            issues.Add(new LibraryIntegrityMonitorItem { Severity = "Info", Area = "Package Registry", PackageName = p.PackageName, Issue = "Very small package footprint.", Recommendation = "Verify that provider/product is a real installable package, not a leftover folder." });
        }
        foreach (var p in packages.Where(x => x.BlueprintCount == 0).Take(50))
        {
            issues.Add(new LibraryIntegrityMonitorItem { Severity = "Warning", Area = "Installed Package Detector", PackageName = p.PackageName, Issue = "No blueprint-like files detected.", Recommendation = "Check package structure before relying on it for missing asset repair." });
        }
        if (managerReport.Health.MissingCount > 0)
        {
            issues.Add(new LibraryIntegrityMonitorItem { Severity = "Warning", Area = "Library Manager", PackageName = "Selected route", Issue = $"Missing assets detected: {managerReport.Health.MissingCount:N0}.", Recommendation = "Use Package Registry and Installed Package Detector to map missing providers/products." });
        }
        if (intelligenceReport.BrokenChainCount > 0)
        {
            issues.Add(new LibraryIntegrityMonitorItem { Severity = "Critical", Area = "Integrity Monitor", PackageName = "Asset Intelligence", Issue = $"Broken dependency chains: {intelligenceReport.BrokenChainCount:N0}.", Recommendation = "Run Auto Repair AI and prepare backups before attempting repairs." });
        }
        if (packageBuilderReport.MissingFileCount > 0)
        {
            issues.Add(new LibraryIntegrityMonitorItem { Severity = "Warning", Area = "Package Builder", PackageName = packageBuilderReport.PackageName, Issue = $"Package builder has missing source files: {packageBuilderReport.MissingFileCount:N0}.", Recommendation = "Resolve missing files before exporting customer package." });
        }
        if (duplicateGroups.Count > 0)
        {
            issues.Add(new LibraryIntegrityMonitorItem { Severity = "Info", Area = "Duplicate Asset Detector", PackageName = "Assets library", Issue = $"Duplicate groups detected: {duplicateGroups.Count:N0}.", Recommendation = "Open Duplicate Detector tab and review largest groups before any cleanup." });
        }
        return issues.OrderBy(x => x.SeverityRank).ThenBy(x => x.Area).ToList();
    }

    private static int CalculateCompleteness(LibraryPackageRegistryItem p)
    {
        var score = 50;
        if (p.FileCount >= 3) score += 15;
        if (p.FileCount >= 20) score += 15;
        if (p.BlueprintCount > 0) score += 15;
        if (p.TotalBytes > 1024 * 1024) score += 5;
        return Math.Clamp(score, 0, 100);
    }

    private static string Key(string provider, string product) => Clean(provider) + "|" + Clean(product);
    private static string Key(string provider, string product, string blueprint) => string.Join('|', Clean(provider), Clean(product), Clean(blueprint).Replace('/', '\\'));
    private static string Clean(string? value) => (value ?? string.Empty).Trim();
    private static IEnumerable<string> SafeRouteFiles(string root)
    {
        return FileSystemSafety.EnumerateFiles(root).Where(IsRouteTextFile).ToList();
    }

    private static bool IsRouteTextFile(string file)
    {
        var ext = Path.GetExtension(file);
        return ext.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bin", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".scenarioproperties", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".dcsv", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".txt", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadSmallText(string file)
    {
        try
        {
            var info = new FileInfo(file);
            if (info.Length <= 0 || info.Length > 10L * 1024L * 1024L) return string.Empty;
            return File.ReadAllText(file);
        }
        catch { return string.Empty; }
    }

    private static string SafeName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Unknown";
        foreach (var c in System.IO.Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        return value.Trim();
    }
}
