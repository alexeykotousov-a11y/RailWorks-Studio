using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class IntelligentAssetRecoveryPlatformService
{
    private readonly AutomaticRecoveryEngineService _automaticRecoveryEngine = new();
    private readonly RecoveryValidationReportService _recoveryValidationReport = new();

    public IntelligentAssetRecoveryReport Build(string routePath, string assetsPath, IEnumerable<AssetItem> missingAssets, AssetLibraryManagementReport libraryReport)
    {
        var index = AssetDatabaseIndex.LoadOrBuild(assetsPath);
        var missing = missingAssets?.ToList() ?? new List<AssetItem>();
        if (missing.Count == 0)
        {
            missing = DiscoverMissingFromRoute(routePath, assetsPath, index);
        }

        var cards = missing
            .GroupBy(x => Key(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase)
            .Select(g => BuildCard(g.First(), index, libraryReport))
            .OrderByDescending(x => x.ConfidenceScore)
            .ThenBy(x => x.Provider)
            .ThenBy(x => x.Product)
            .ThenBy(x => x.Blueprint)
            .ToList();

        var candidateMatches = BuildCandidateMatches(missing, index, libraryReport);

        var packagePlans = cards
            .GroupBy(x => PackageKey(x.Provider, x.Product), StringComparer.OrdinalIgnoreCase)
            .Select(g => new RecoveryPackagePlanItem
            {
                Provider = g.First().Provider,
                Product = g.First().Product,
                MissingCount = g.Count(),
                HighConfidenceCount = g.Count(x => x.ConfidenceScore >= 80),
                MediumConfidenceCount = g.Count(x => x.ConfidenceScore >= 55 && x.ConfidenceScore < 80),
                LowConfidenceCount = g.Count(x => x.ConfidenceScore < 55),
                AverageConfidence = Math.Round(g.Average(x => x.ConfidenceScore), 1),
                RecommendedAction = ChoosePackageAction(g.ToList()),
                Evidence = string.Join("; ", g.Select(x => x.Evidence).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().Take(3))
            })
            .OrderByDescending(x => x.AverageConfidence)
            .ThenByDescending(x => x.MissingCount)
            .ToList();

        var steps = new List<RecoveryActionStep>();
        var order = 1;
        foreach (var plan in packagePlans)
        {
            steps.Add(new RecoveryActionStep
            {
                Step = order++,
                Stage = plan.AverageConfidence >= 80 ? "Install / Restore" : plan.AverageConfidence >= 55 ? "Verify" : "Manual search",
                PackageName = plan.PackageName,
                Action = plan.RecommendedAction,
                Safety = plan.AverageConfidence >= 80 ? "Safe with backup" : "Manual review required",
                Details = plan.Evidence
            });
        }

        var executionPlan = BuildExecutionPlan(packagePlans, candidateMatches, assetsPath);
        var risks = BuildRisks(packagePlans, candidateMatches);

        var confidence = cards.Count == 0 ? 0 : (int)Math.Round(cards.Average(x => x.ConfidenceScore));
        var report = new IntelligentAssetRecoveryReport
        {
            RoutePath = routePath,
            AssetsPath = assetsPath,
            MissingCount = cards.Count,
            PackagePlanCount = packagePlans.Count,
            HighConfidenceCount = cards.Count(x => x.ConfidenceScore >= 80),
            MediumConfidenceCount = cards.Count(x => x.ConfidenceScore >= 55 && x.ConfidenceScore < 80),
            LowConfidenceCount = cards.Count(x => x.ConfidenceScore < 55),
            OverallConfidence = confidence,
            RecoveryCards = cards,
            PackagePlans = packagePlans,
            ActionSteps = steps,
            CandidateMatches = candidateMatches,
            ExecutionPlan = executionPlan,
            Risks = risks,
            ExecutionPlanCount = executionPlan.Count,
            ReadyToRecoverCount = executionPlan.Count(x => x.Readiness == "Ready"),
            BlockedByRiskCount = risks.Count(x => x.BlocksAutomaticRecovery),
            Summary = cards.Count == 0
                ? "RC10.8 Recovery Audit & Integrity Guard: no missing assets were detected for recovery planning."
                : $"RC10.8 Recovery Audit & Integrity Guard: {cards.Count:N0} missing assets mapped into {packagePlans.Count:N0} recovery package plans with {candidateMatches.Count:N0} ranked local candidates, {executionPlan.Count:N0} execution steps and {confidence:N0}% average confidence."
        };

        report.AutomaticRecovery = _automaticRecoveryEngine.BuildDryRunPlan(report);
        report.AutomaticRecoveryOperationCount = report.AutomaticRecovery.PlannedOperationCount;
        report.AutomaticRecoveryReadyCount = report.AutomaticRecovery.ReadyOperationCount;
        report.AutomaticRecoveryBlockedCount = report.AutomaticRecovery.BlockedOperationCount;
        report.ValidationReport = _recoveryValidationReport.Build(report);
        if (cards.Count > 0)
        {
            report.Summary += $" Automatic dry-run: {report.AutomaticRecoveryReadyCount:N0} ready, {report.AutomaticRecoveryBlockedCount:N0} blocked. Validation: {report.ValidationReport.ReleaseStatus}, score {report.ValidationReport.ReleaseScore:N0}%. Session checkpoint created. No files changed.";
        }

        return report;
    }

    public void ExportJson(string filePath, IntelligentAssetRecoveryReport report)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static RecoveryAssetCard BuildCard(AssetItem missing, AssetDatabaseIndex index, AssetLibraryManagementReport libraryReport)
    {
        var provider = Clean(missing.Provider);
        var product = Clean(missing.Product);
        var blueprint = Clean(missing.Blueprint);
        var candidates = index.Entries.Values
            .Where(x => Similar(x.Provider, provider) || Similar(x.Product, product) || SimilarBlueprint(x.Blueprint, blueprint))
            .Take(100)
            .ToList();

        var exactPackageInstalled = libraryReport.InstalledPackages.Any(x => Similar(x.Provider, provider) && Similar(x.Product, product));
        var sameProvider = index.Entries.Values.Count(x => Similar(x.Provider, provider));
        var sameProduct = index.Entries.Values.Count(x => Similar(x.Product, product));
        var sameBlueprint = index.Entries.Values.FirstOrDefault(x => SimilarBlueprint(x.Blueprint, blueprint));

        var score = 20;
        if (!string.IsNullOrWhiteSpace(provider) && sameProvider > 0) score += 20;
        if (!string.IsNullOrWhiteSpace(product) && sameProduct > 0) score += 20;
        if (sameBlueprint != null) score += 30;
        if (exactPackageInstalled) score += 15;
        if (candidates.Count > 0) score += 10;
        score = Math.Clamp(score, 5, 100);

        var best = sameBlueprint ?? candidates.OrderByDescending(x => ScoreCandidate(x, provider, product, blueprint)).FirstOrDefault();
        var packageStatus = exactPackageInstalled ? "Package installed / incomplete" : candidates.Count > 0 ? "Related package found" : "Package not found";
        return new RecoveryAssetCard
        {
            Provider = provider,
            Product = product,
            Blueprint = blueprint,
            Type = string.IsNullOrWhiteSpace(missing.Type) ? "Unknown" : missing.Type,
            SourceFile = missing.SourceFile,
            CandidatePath = best?.Path ?? string.Empty,
            PackageStatus = packageStatus,
            ConfidenceScore = score,
            Evidence = BuildEvidence(sameProvider, sameProduct, sameBlueprint, exactPackageInstalled, candidates.Count),
            RecommendedAction = score >= 85 ? "Restore exact blueprint from installed package or backup, then rescan route." : score >= 65 ? "Install or repair the matching provider/product package, then validate dependencies." : score >= 45 ? "Verify provider/product manually before installing." : "Search external source or original route requirements manually.",
            SafetyStatus = score >= 80 ? "Backup required before restore" : "No automatic write action",
            RecoveryKey = PackageKey(provider, product)
        };
    }

    private static List<RecoveryCandidateMatch> BuildCandidateMatches(IEnumerable<AssetItem> missingAssets, AssetDatabaseIndex index, AssetLibraryManagementReport libraryReport)
    {
        var result = new List<RecoveryCandidateMatch>();
        foreach (var missing in missingAssets.Take(300))
        {
            var provider = Clean(missing.Provider);
            var product = Clean(missing.Product);
            var blueprint = Clean(missing.Blueprint);
            var blueprintFile = Path.GetFileName(blueprint);
            var blueprintStem = Path.GetFileNameWithoutExtension(blueprintFile);

            var candidates = index.Entries.Values
                .Where(x => IsCandidateForMissing(x, provider, product, blueprint, blueprintFile, blueprintStem))
                .GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Select(x => new { Entry = x, Score = ScoreCandidateAdvanced(x, provider, product, blueprint, blueprintFile, blueprintStem, libraryReport) })
                .Where(x => x.Score >= 35)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Entry.Provider)
                .ThenBy(x => x.Entry.Product)
                .ThenBy(x => x.Entry.Blueprint)
                .Take(5)
                .ToList();

            foreach (var item in candidates)
            {
                result.Add(new RecoveryCandidateMatch
                {
                    MissingProvider = provider,
                    MissingProduct = product,
                    MissingBlueprint = blueprint,
                    CandidateProvider = Clean(item.Entry.Provider),
                    CandidateProduct = Clean(item.Entry.Product),
                    CandidateBlueprint = Clean(item.Entry.Blueprint),
                    CandidatePath = item.Entry.Path,
                    MatchScore = Math.Clamp(item.Score, 0, 100),
                    MatchType = ChooseMatchType(item.Score, item.Entry, provider, product, blueprint),
                    Evidence = BuildCandidateEvidence(item.Entry, provider, product, blueprint, item.Score, libraryReport),
                    RecommendedUse = item.Score >= 90
                        ? "Use as exact local recovery source after backup validation."
                        : item.Score >= 70
                            ? "Use as strong candidate; verify product/version before copying."
                            : "Use only for manual comparison; do not auto-copy."
                });
            }
        }

        return result
            .OrderByDescending(x => x.MatchScore)
            .ThenBy(x => x.MissingProvider)
            .ThenBy(x => x.MissingProduct)
            .ThenBy(x => x.MissingBlueprint)
            .Take(1000)
            .ToList();
    }

    private static bool IsCandidateForMissing(AssetIndexEntry entry, string provider, string product, string blueprint, string blueprintFile, string blueprintStem)
    {
        if (Similar(entry.Provider, provider) || Similar(entry.Product, product) || SimilarBlueprint(entry.Blueprint, blueprint)) return true;
        var entryFile = Path.GetFileName(entry.Blueprint);
        var entryStem = Path.GetFileNameWithoutExtension(entryFile);
        if (!string.IsNullOrWhiteSpace(blueprintFile) && entryFile.Equals(blueprintFile, StringComparison.OrdinalIgnoreCase)) return true;
        if (!string.IsNullOrWhiteSpace(blueprintStem) && entryStem.Equals(blueprintStem, StringComparison.OrdinalIgnoreCase)) return true;
        return ContainsToken(entry.Blueprint, blueprintStem) || ContainsToken(entry.Product, product) || ContainsToken(entry.Provider, provider);
    }

    private static int ScoreCandidateAdvanced(AssetIndexEntry item, string provider, string product, string blueprint, string blueprintFile, string blueprintStem, AssetLibraryManagementReport libraryReport)
    {
        var score = 0;
        if (Similar(item.Provider, provider)) score += 25;
        if (Similar(item.Product, product)) score += 25;
        if (SimilarBlueprint(item.Blueprint, blueprint)) score += 35;
        var itemFile = Path.GetFileName(item.Blueprint);
        var itemStem = Path.GetFileNameWithoutExtension(itemFile);
        if (!string.IsNullOrWhiteSpace(blueprintFile) && itemFile.Equals(blueprintFile, StringComparison.OrdinalIgnoreCase)) score += 20;
        if (!string.IsNullOrWhiteSpace(blueprintStem) && itemStem.Equals(blueprintStem, StringComparison.OrdinalIgnoreCase)) score += 15;
        if (ContainsToken(item.Blueprint, blueprintStem)) score += 8;
        if (libraryReport.InstalledPackages.Any(x => Similar(x.Provider, item.Provider) && Similar(x.Product, item.Product))) score += 10;
        return Math.Clamp(score, 0, 100);
    }

    private static string ChooseMatchType(int score, AssetIndexEntry entry, string provider, string product, string blueprint)
    {
        if (score >= 90 || (Similar(entry.Provider, provider) && Similar(entry.Product, product) && SimilarBlueprint(entry.Blueprint, blueprint))) return "Exact local match";
        if (Similar(entry.Provider, provider) && Similar(entry.Product, product)) return "Same package";
        if (Similar(entry.Provider, provider)) return "Same provider";
        if (SimilarBlueprint(entry.Blueprint, blueprint)) return "Same blueprint name";
        return "Fuzzy candidate";
    }

    private static string BuildCandidateEvidence(AssetIndexEntry entry, string provider, string product, string blueprint, int score, AssetLibraryManagementReport libraryReport)
    {
        var parts = new List<string>();
        if (Similar(entry.Provider, provider)) parts.Add("provider match");
        if (Similar(entry.Product, product)) parts.Add("product match");
        if (SimilarBlueprint(entry.Blueprint, blueprint)) parts.Add("blueprint/name match");
        if (libraryReport.InstalledPackages.Any(x => Similar(x.Provider, entry.Provider) && Similar(x.Product, entry.Product))) parts.Add("candidate package is registered as installed");
        parts.Add($"score {score:N0}%");
        return string.Join("; ", parts);
    }

    private static bool ContainsToken(string value, string token)
    {
        return !string.IsNullOrWhiteSpace(value)
            && !string.IsNullOrWhiteSpace(token)
            && token.Length >= 4
            && value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static List<AssetItem> DiscoverMissingFromRoute(string routePath, string assetsPath, AssetDatabaseIndex index)
    {
        var result = new List<AssetItem>();
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath)) return result;
        var files = FileSystemSafety.EnumerateFiles(routePath, limit: 500)
            .Where(x => x.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        foreach (var file in files)
        {
            var text = SafeRead(file);
            foreach (var token in ExtractAssetTokens(text).Take(100))
            {
                var parts = token.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) continue;
                var provider = parts[0];
                var product = parts[1];
                var blueprint = string.Join("/", parts.Skip(2));
                var exists = index.Entries.Values.Any(x => Similar(x.Provider, provider) && Similar(x.Product, product) && SimilarBlueprint(x.Blueprint, blueprint));
                if (!exists)
                {
                    result.Add(new AssetItem { Provider = provider, Product = product, Blueprint = blueprint, Name = Path.GetFileNameWithoutExtension(blueprint), Type = "Blueprint", SourceFile = file, Status = "Missing" });
                }
            }
        }
        return result.Take(1000).ToList();
    }

    private static IEnumerable<string> ExtractAssetTokens(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) yield break;
        var markers = new[] { "Assets/", "Assets\\" };
        foreach (var marker in markers)
        {
            var start = 0;
            while ((start = text.IndexOf(marker, start, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                var end = start + marker.Length;
                while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] != '<' && text[end] != '"' && text[end] != '\'') end++;
                var value = text.Substring(start + marker.Length, end - start - marker.Length).Trim();
                if (value.Length > 4) yield return value;
                start = end;
            }
        }
    }


    private static List<RecoveryExecutionPlanItem> BuildExecutionPlan(IReadOnlyList<RecoveryPackagePlanItem> packagePlans, IReadOnlyList<RecoveryCandidateMatch> candidateMatches, string assetsPath)
    {
        var result = new List<RecoveryExecutionPlanItem>();
        var order = 1;
        foreach (var plan in packagePlans.OrderByDescending(x => x.AverageConfidence).ThenByDescending(x => x.MissingCount))
        {
            var packageName = plan.PackageName;
            var best = candidateMatches
                .Where(x => x.PackageName.Equals(packageName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.MatchScore)
                .FirstOrDefault();

            var readiness = plan.AverageConfidence >= 80 && best != null && best.MatchScore >= 70 ? "Ready" : plan.AverageConfidence >= 55 ? "Review" : "Blocked";
            var operation = readiness == "Ready"
                ? "Backup target package, restore matching blueprint files, then rescan route."
                : readiness == "Review"
                    ? "Verify package version and candidate paths before any file operation."
                    : "Do not run automatic recovery; external/manual source is required.";

            result.Add(new RecoveryExecutionPlanItem
            {
                Order = order++,
                PackageName = packageName,
                Operation = operation,
                Source = best?.CandidatePath ?? "No local candidate selected",
                Target = BuildTargetFolder(assetsPath, plan.Provider, plan.Product),
                BackupFolder = BuildBackupFolder(assetsPath, packageName),
                Validation = "Run route scan after recovery and compare missing asset count for this provider/product.",
                Rollback = "Restore files from backup folder if scan result becomes worse or conflicts appear.",
                Readiness = readiness
            });
        }

        return result;
    }

    private static List<RecoveryRiskItem> BuildRisks(IReadOnlyList<RecoveryPackagePlanItem> packagePlans, IReadOnlyList<RecoveryCandidateMatch> candidateMatches)
    {
        var risks = new List<RecoveryRiskItem>();
        foreach (var plan in packagePlans)
        {
            var bestScore = candidateMatches
                .Where(x => x.PackageName.Equals(plan.PackageName, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.MatchScore)
                .DefaultIfEmpty(0)
                .Max();

            if (plan.AverageConfidence < 55)
            {
                risks.Add(new RecoveryRiskItem
                {
                    PackageName = plan.PackageName,
                    RiskLevel = "High",
                    Issue = "Low package confidence. Automatic recovery could install or copy the wrong object.",
                    Mitigation = "Use Package Recognition and manual route requirements before recovery.",
                    BlocksAutomaticRecovery = true
                });
            }
            else if (bestScore < 70)
            {
                risks.Add(new RecoveryRiskItem
                {
                    PackageName = plan.PackageName,
                    RiskLevel = "Medium",
                    Issue = "No strong local candidate was found for this package.",
                    Mitigation = "Verify exact product/version and keep backup before restore.",
                    BlocksAutomaticRecovery = false
                });
            }
        }

        return risks
            .OrderByDescending(x => x.BlocksAutomaticRecovery)
            .ThenBy(x => x.RiskLevel)
            .ThenBy(x => x.PackageName)
            .ToList();
    }

    private static string BuildTargetFolder(string assetsPath, string provider, string product)
    {
        if (string.IsNullOrWhiteSpace(assetsPath)) return string.Empty;
        return Path.Combine(assetsPath, Clean(provider), Clean(product));
    }

    private static string BuildBackupFolder(string assetsPath, string packageName)
    {
        var safeName = string.Join("_", packageName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Replace(" / ", "_");
        return Path.Combine(assetsPath, "_RailWorksStudio_Backups", "RC10_8", safeName);
    }

    private static string SafeRead(string file)
    {
        try { return File.ReadAllText(file); } catch { return string.Empty; }
    }

    private static string BuildEvidence(int sameProvider, int sameProduct, AssetIndexEntry? sameBlueprint, bool exactPackageInstalled, int candidateCount)
    {
        var parts = new List<string>();
        if (sameProvider > 0) parts.Add($"provider evidence: {sameProvider:N0} indexed files");
        if (sameProduct > 0) parts.Add($"product evidence: {sameProduct:N0} indexed files");
        if (sameBlueprint != null) parts.Add("same blueprint name found in index");
        if (exactPackageInstalled) parts.Add("provider/product package is installed");
        if (candidateCount > 0) parts.Add($"{candidateCount:N0} related candidates found");
        return parts.Count == 0 ? "No local evidence; external package search required." : string.Join("; ", parts);
    }

    private static int ScoreCandidate(AssetIndexEntry item, string provider, string product, string blueprint)
    {
        var score = 0;
        if (Similar(item.Provider, provider)) score += 30;
        if (Similar(item.Product, product)) score += 30;
        if (SimilarBlueprint(item.Blueprint, blueprint)) score += 40;
        return score;
    }

    private static string ChoosePackageAction(IReadOnlyList<RecoveryAssetCard> cards)
    {
        var avg = cards.Average(x => x.ConfidenceScore);
        if (avg >= 85) return "Create backup, restore exact missing blueprints, then rescan.";
        if (avg >= 65) return "Install or repair the detected provider/product package.";
        if (avg >= 45) return "Open package recognition and verify source package before installation.";
        return "Manual web/source search required; do not auto-install.";
    }

    private static bool Similar(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && a.Equals(b, StringComparison.OrdinalIgnoreCase);
    private static bool SimilarBlueprint(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && (a.Equals(b, StringComparison.OrdinalIgnoreCase) || Path.GetFileName(a).Equals(Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));
    private static string Clean(string value) => string.IsNullOrWhiteSpace(value) ? "Unknown" : value.Trim();
    private static string Key(params string[] parts) => string.Join("|", parts.Select(Clean));
    private static string PackageKey(string provider, string product) => string.IsNullOrWhiteSpace(product) || product == "Unknown" ? Clean(provider) : Clean(provider) + " / " + Clean(product);
}
