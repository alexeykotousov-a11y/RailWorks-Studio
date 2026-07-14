using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.3 Blueprint Candidate Engine for the Intelligent Asset Resolution Platform.
/// Builds ranked blueprint-level candidates from RC24.1 missing-asset resolution,
/// RC24.2 provider/product matching and the existing asset index. This layer is read-only:
/// it does not rescan routes, does not modify scenario/route files and does not use WinUI/UWP APIs.
/// </summary>
public sealed class BlueprintCandidateEngineService
{
    public BlueprintCandidateSummary Build(
        MissingAssetResolutionSummary missingResolution,
        ProviderProductMatchingSummary providerProductMatching,
        AssetDatabaseIndex index,
        DependencyGraphResult? graph = null)
    {
        if (missingResolution is null || missingResolution.Items.Count == 0)
        {
            return BlueprintCandidateSummary.Empty;
        }

        var safeIndex = index ?? new AssetDatabaseIndex();
        var safeProviderMatching = providerProductMatching ?? ProviderProductMatchingSummary.Empty;
        var entries = safeIndex.Entries.Values
            .DistinctBy(x => BuildCandidateIdentity(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var summary = new BlueprintCandidateSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = missingResolution.RoutePath,
            MissingAssetCount = missingResolution.MissingAssetCount,
            IndexedBlueprintCount = safeIndex.Summary.IndexedBlueprints,
            IndexedProviderCount = safeIndex.Summary.ProviderCount,
            IndexedProductCount = safeIndex.Summary.ProductCount,
            ProviderProductMatchCount = safeProviderMatching.Matches.Count,
            GraphNodeCount = graph?.NodeCount ?? missingResolution.TotalGraphNodes,
            GraphEdgeCount = graph?.EdgeCount ?? missingResolution.TotalGraphEdges
        };

        var order = 1;
        foreach (var missing in missingResolution.Items
            .OrderByDescending(x => x.Priority == "Critical")
            .ThenByDescending(x => x.Priority == "High")
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase))
        {
            var packageMatch = FindPackageMatch(missing, safeProviderMatching);
            var candidates = BuildCandidates(missing, packageMatch, entries).Take(5).ToList();
            var best = candidates.FirstOrDefault();
            var bestScore = best?.CandidateScore ?? 0;

            var item = new BlueprintCandidateItem
            {
                Order = order++,
                MissingAsset = missing.MissingAsset,
                MissingProvider = NormalizeText(missing.Provider),
                MissingProduct = NormalizeText(missing.Product),
                MissingBlueprint = NormalizeBlueprint(missing.Blueprint),
                MissingKind = NormalizeText(missing.Kind),
                SourceFile = NormalizeText(missing.SourceFile),
                Priority = NormalizeText(missing.Priority),
                ResolutionMode = NormalizeText(missing.ResolutionMode),
                ProviderProductMatchLevel = packageMatch?.MatchLevel ?? "Blocked",
                ProviderProductMatchScore = packageMatch?.MatchScore ?? 0,
                BestCandidateProvider = best?.CandidateProvider ?? string.Empty,
                BestCandidateProduct = best?.CandidateProduct ?? string.Empty,
                BestCandidateBlueprint = best?.CandidateBlueprint ?? string.Empty,
                BestCandidatePath = best?.CandidatePath ?? string.Empty,
                BestCandidateScore = bestScore,
                CandidateLevel = BuildCandidateLevel(bestScore),
                SafetyLevel = BuildSafetyLevel(missing, bestScore, packageMatch),
                CandidateReason = BuildCandidateReason(missing, best, packageMatch),
                OperatorAction = BuildOperatorAction(missing, bestScore, packageMatch)
            };

            foreach (var candidate in candidates)
            {
                item.Candidates.Add(candidate);
            }

            summary.Items.Add(item);
        }

        foreach (var group in summary.Items.GroupBy(x => x.MissingKind, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count())
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var list = group.ToList();
            summary.KindBuckets.Add(new BlueprintCandidateKindBucket
            {
                Kind = group.Key,
                MissingCount = list.Count,
                StrongCandidateCount = list.Count(x => x.CandidateLevel == "Strong"),
                ProbableCandidateCount = list.Count(x => x.CandidateLevel == "Probable"),
                WeakCandidateCount = list.Count(x => x.CandidateLevel == "Weak"),
                BlockedCandidateCount = list.Count(x => x.CandidateLevel == "Blocked"),
                CriticalCount = list.Count(x => x.Priority == "Critical"),
                Action = BuildKindAction(list)
            });
        }

        foreach (var group in summary.Items.GroupBy(x => BuildPackageKey(x.MissingProvider, x.MissingProduct), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count(i => i.Priority == "Critical"))
            .ThenByDescending(x => x.Count())
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Take(80))
        {
            var list = group.ToList();
            var first = list.First();
            summary.PackageQueues.Add(new BlueprintCandidatePackageQueueItem
            {
                MissingProvider = first.MissingProvider,
                MissingProduct = first.MissingProduct,
                MissingBlueprintCount = list.Count,
                StrongCandidateCount = list.Count(x => x.CandidateLevel == "Strong"),
                ProbableCandidateCount = list.Count(x => x.CandidateLevel == "Probable"),
                ManualReviewCount = list.Count(x => x.SafetyLevel != "Safe"),
                PackageAction = BuildPackageAction(list)
            });
        }

        summary.StrongCandidateCount = summary.Items.Count(x => x.CandidateLevel == "Strong");
        summary.ProbableCandidateCount = summary.Items.Count(x => x.CandidateLevel == "Probable");
        summary.WeakCandidateCount = summary.Items.Count(x => x.CandidateLevel == "Weak");
        summary.BlockedCandidateCount = summary.Items.Count(x => x.CandidateLevel == "Blocked");
        summary.SafeCandidateCount = summary.Items.Count(x => x.SafetyLevel == "Safe");
        summary.ManualReviewCount = summary.Items.Count(x => x.SafetyLevel == "Manual review");
        summary.UnsafeCandidateCount = summary.Items.Count(x => x.SafetyLevel == "Unsafe");
        summary.ReadinessScore = BuildReadinessScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.Summary = BuildExecutiveSummary(summary);

        return summary;
    }

    private static IEnumerable<BlueprintCandidateDetail> BuildCandidates(
        MissingAssetResolutionItem missing,
        ProviderProductMatchItem? packageMatch,
        IReadOnlyCollection<AssetIndexEntry> entries)
    {
        var missingProvider = NormalizeText(missing.Provider);
        var missingProduct = NormalizeText(missing.Product);
        var missingBlueprint = NormalizeBlueprint(missing.Blueprint);
        var suggestedProvider = NormalizeText(packageMatch?.SuggestedProvider);
        var suggestedProduct = NormalizeText(packageMatch?.SuggestedProduct);

        return entries
            .Select(entry => new { Entry = entry, Score = ScoreEntry(missingProvider, missingProduct, missingBlueprint, missing.Kind, suggestedProvider, suggestedProduct, packageMatch, entry) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Entry.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Entry.Blueprint, StringComparer.OrdinalIgnoreCase)
            .Select((x, index) => new BlueprintCandidateDetail
            {
                Rank = index + 1,
                CandidateProvider = NormalizeText(x.Entry.Provider),
                CandidateProduct = NormalizeText(x.Entry.Product),
                CandidateBlueprint = NormalizeBlueprint(x.Entry.Blueprint),
                CandidatePath = NormalizeText(x.Entry.Path),
                CandidateType = NormalizeText(x.Entry.Type),
                CandidateScore = Math.Round(Math.Max(0.0, Math.Min(100.0, (double)x.Score)), 1),
                MatchReason = BuildDetailReason(missingBlueprint, missingProvider, missingProduct, suggestedProvider, suggestedProduct, x.Entry, x.Score)
            });
    }

    private static int ScoreEntry(
        string missingProvider,
        string missingProduct,
        string missingBlueprint,
        string missingKind,
        string suggestedProvider,
        string suggestedProduct,
        ProviderProductMatchItem? packageMatch,
        AssetIndexEntry entry)
    {
        var score = 0;
        var entryProvider = NormalizeText(entry.Provider);
        var entryProduct = NormalizeText(entry.Product);
        var entryBlueprint = NormalizeBlueprint(entry.Blueprint);
        var entryType = NormalizeText(entry.Type);

        if (!string.IsNullOrWhiteSpace(missingProvider) && string.Equals(missingProvider, entryProvider, StringComparison.OrdinalIgnoreCase)) score += 28;
        if (!string.IsNullOrWhiteSpace(missingProduct) && string.Equals(missingProduct, entryProduct, StringComparison.OrdinalIgnoreCase)) score += 28;
        if (!string.IsNullOrWhiteSpace(suggestedProvider) && string.Equals(suggestedProvider, entryProvider, StringComparison.OrdinalIgnoreCase)) score += 18;
        if (!string.IsNullOrWhiteSpace(suggestedProduct) && string.Equals(suggestedProduct, entryProduct, StringComparison.OrdinalIgnoreCase)) score += 18;

        if (!string.IsNullOrWhiteSpace(missingBlueprint) && string.Equals(missingBlueprint, entryBlueprint, StringComparison.OrdinalIgnoreCase)) score += 35;
        if (!string.IsNullOrWhiteSpace(missingBlueprint) && SameFileName(missingBlueprint, entryBlueprint)) score += 22;
        if (!string.IsNullOrWhiteSpace(missingBlueprint) && SameParentFolder(missingBlueprint, entryBlueprint)) score += 10;
        if (!string.IsNullOrWhiteSpace(missingBlueprint) && ContainsToken(entryBlueprint, Path.GetFileNameWithoutExtension(missingBlueprint) ?? missingBlueprint)) score += 8;

        if (!string.IsNullOrWhiteSpace(missingKind) && ContainsToken(entryType, missingKind)) score += 8;
        if (packageMatch is not null && packageMatch.MatchLevel == "Strong") score += 6;
        if (packageMatch is not null && packageMatch.MatchLevel == "Probable") score += 3;
        if (packageMatch is not null && packageMatch.MatchLevel == "Blocked") score -= 10;

        return Math.Max(0, Math.Min(100, score));
    }

    private static ProviderProductMatchItem? FindPackageMatch(MissingAssetResolutionItem missing, ProviderProductMatchingSummary providerProductMatching)
    {
        var provider = NormalizeText(missing.Provider);
        var product = NormalizeText(missing.Product);
        return providerProductMatching.Matches.FirstOrDefault(x =>
                string.Equals(NormalizeText(x.MissingProvider), provider, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizeText(x.MissingProduct), product, StringComparison.OrdinalIgnoreCase))
            ?? providerProductMatching.Matches.FirstOrDefault(x =>
                string.Equals(NormalizeText(x.SuggestedProvider), provider, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizeText(x.SuggestedProduct), product, StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildCandidateLevel(double score)
    {
        if (score >= 86) return "Strong";
        if (score >= 68) return "Probable";
        if (score >= 40) return "Weak";
        return "Blocked";
    }

    private static string BuildSafetyLevel(MissingAssetResolutionItem missing, double score, ProviderProductMatchItem? packageMatch)
    {
        if (score >= 90 && packageMatch is not null && packageMatch.MatchLevel == "Strong" && missing.Priority != "Critical") return "Safe";
        if (score >= 82 && packageMatch is not null && packageMatch.MatchLevel == "Strong") return "Manual review";
        if (score >= 68 && packageMatch is not null && packageMatch.MatchLevel != "Blocked") return "Manual review";
        return "Unsafe";
    }

    private static string BuildCandidateReason(MissingAssetResolutionItem missing, BlueprintCandidateDetail? best, ProviderProductMatchItem? packageMatch)
    {
        if (best is null)
        {
            return "No blueprint candidate was found in the current local asset index.";
        }

        if (best.CandidateScore >= 86)
        {
            return "Best blueprint candidate has strong provider/product and blueprint-path evidence.";
        }

        if (packageMatch is not null && packageMatch.MatchLevel == "Strong")
        {
            return "Candidate is supported by a strong provider/product match but still needs blueprint-level review.";
        }

        return "Candidate is a low-confidence blueprint alternative and must be checked manually before any restore action.";
    }

    private static string BuildOperatorAction(MissingAssetResolutionItem missing, double score, ProviderProductMatchItem? packageMatch)
    {
        if (score >= 90 && packageMatch is not null && packageMatch.MatchLevel == "Strong" && missing.Priority != "Critical")
        {
            return "Prepare blueprint candidate for validation-gated assisted restore.";
        }

        if (score >= 68)
        {
            return "Open candidate in review workspace and compare provider, product, blueprint path and asset type.";
        }

        return "Do not restore automatically. Install original package or rebuild asset index with a wider asset library.";
    }

    private static string BuildDetailReason(string missingBlueprint, string missingProvider, string missingProduct, string suggestedProvider, string suggestedProduct, AssetIndexEntry entry, int score)
    {
        if (string.Equals(missingBlueprint, NormalizeBlueprint(entry.Blueprint), StringComparison.OrdinalIgnoreCase)) return "Exact blueprint path match.";
        if (SameFileName(missingBlueprint, NormalizeBlueprint(entry.Blueprint))) return "Same blueprint filename with related provider/product evidence.";
        if (string.Equals(missingProvider, NormalizeText(entry.Provider), StringComparison.OrdinalIgnoreCase)
            && string.Equals(missingProduct, NormalizeText(entry.Product), StringComparison.OrdinalIgnoreCase)) return "Same original provider/product package.";
        if (string.Equals(suggestedProvider, NormalizeText(entry.Provider), StringComparison.OrdinalIgnoreCase)
            && string.Equals(suggestedProduct, NormalizeText(entry.Product), StringComparison.OrdinalIgnoreCase)) return "Matches the RC24.2 provider/product candidate.";
        return $"Ranked by partial naming, folder and type similarity. Score: {score:N0}.";
    }

    private static string BuildKindAction(IReadOnlyCollection<BlueprintCandidateItem> items)
    {
        if (items.Any(x => x.Priority == "Critical" && x.SafetyLevel == "Unsafe")) return "Critical references require original packages or expert review before recovery.";
        if (items.Any(x => x.CandidateLevel == "Weak" || x.CandidateLevel == "Blocked")) return "Keep this asset kind in manual review queue.";
        if (items.All(x => x.SafetyLevel == "Safe" || x.SafetyLevel == "Manual review")) return "Blueprint candidates are ready for validation-gated review.";
        return "Review candidate quality before continuing to rolling-stock replacement.";
    }

    private static string BuildPackageAction(IReadOnlyCollection<BlueprintCandidateItem> items)
    {
        if (items.Any(x => x.CandidateLevel == "Blocked")) return "Install or locate missing package before assisted recovery.";
        if (items.Any(x => x.SafetyLevel == "Unsafe")) return "Do not auto-apply; package contains unsafe candidate substitutions.";
        if (items.All(x => x.CandidateLevel == "Strong")) return "Package candidates can proceed to RC24 validation.";
        return "Package candidates require operator comparison before validation.";
    }

    private static int BuildReadinessScore(BlueprintCandidateSummary summary)
    {
        if (summary.MissingAssetCount == 0) return 100;
        var weighted = summary.StrongCandidateCount * 100 + summary.ProbableCandidateCount * 72 + summary.WeakCandidateCount * 35;
        var raw = weighted / Math.Max(1, summary.Items.Count);
        var penalty = summary.BlockedCandidateCount * 10 + summary.UnsafeCandidateCount * 6 + summary.ManualReviewCount * 2;
        return Math.Max(0, Math.Min(100, raw - penalty));
    }

    private static string BuildCommercialStatus(BlueprintCandidateSummary summary)
    {
        if (summary.Items.Count == 0) return "Waiting for missing asset resolution";
        if (summary.BlockedCandidateCount > 0 && summary.UnsafeCandidateCount > 0) return "Blueprint candidate selection blocked by unsafe unresolved references";
        if (summary.BlockedCandidateCount > 0) return "Blueprint candidates require package installation";
        if (summary.UnsafeCandidateCount > 0) return "Blueprint candidates require manual safety review";
        if (summary.WeakCandidateCount > 0) return "Blueprint candidates prepared with manual review required";
        if (summary.ProbableCandidateCount > 0) return "Blueprint candidates prepared for validation";
        return "Blueprint candidates ready for validation-gated recovery";
    }

    private static string BuildExecutiveSummary(BlueprintCandidateSummary summary)
    {
        return $"RC24.3 Blueprint Candidate Engine prepared {summary.Items.Count:N0} missing blueprint candidate set(s): {summary.StrongCandidateCount:N0} strong, {summary.ProbableCandidateCount:N0} probable, {summary.WeakCandidateCount:N0} weak, {summary.BlockedCandidateCount:N0} blocked.";
    }

    private static bool SameFileName(string left, string right)
    {
        var l = Path.GetFileNameWithoutExtension(NormalizeBlueprint(left));
        var r = Path.GetFileNameWithoutExtension(NormalizeBlueprint(right));
        return !string.IsNullOrWhiteSpace(l) && string.Equals(l, r, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameParentFolder(string left, string right)
    {
        var l = Path.GetDirectoryName(NormalizeBlueprint(left)) ?? string.Empty;
        var r = Path.GetDirectoryName(NormalizeBlueprint(right)) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(l) && string.Equals(l, r, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsToken(string source, string token)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(token)) return false;
        return source.Contains(token, StringComparison.OrdinalIgnoreCase) || token.Contains(source, StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildPackageKey(string? provider, string? product) => NormalizeText(provider) + "|" + NormalizeText(product);
    private static string BuildCandidateIdentity(string? provider, string? product, string? blueprint) => BuildPackageKey(provider, product) + "|" + NormalizeBlueprint(blueprint);
    private static string NormalizeText(string? value) => (value ?? string.Empty).Trim();
    private static string NormalizeBlueprint(string? value) => (value ?? string.Empty).Replace('/', '\\').Trim();
}

public sealed class BlueprintCandidateSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int MissingAssetCount { get; set; }
    public int IndexedBlueprintCount { get; set; }
    public int IndexedProviderCount { get; set; }
    public int IndexedProductCount { get; set; }
    public int ProviderProductMatchCount { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int StrongCandidateCount { get; set; }
    public int ProbableCandidateCount { get; set; }
    public int WeakCandidateCount { get; set; }
    public int BlockedCandidateCount { get; set; }
    public int SafeCandidateCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int UnsafeCandidateCount { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Blueprint candidate selection is not prepared.";
    public List<BlueprintCandidateItem> Items { get; } = new();
    public List<BlueprintCandidateKindBucket> KindBuckets { get; } = new();
    public List<BlueprintCandidatePackageQueueItem> PackageQueues { get; } = new();

    public static BlueprintCandidateSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for missing asset resolution",
        Summary = "Run RC24.1 Missing Asset Resolution and RC24.2 Provider/Product Matching before blueprint candidate selection."
    };
}

public sealed class BlueprintCandidateItem
{
    public int Order { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string MissingKind { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public string ResolutionMode { get; set; } = "Unresolved";
    public string ProviderProductMatchLevel { get; set; } = "Blocked";
    public double ProviderProductMatchScore { get; set; }
    public string BestCandidateProvider { get; set; } = string.Empty;
    public string BestCandidateProduct { get; set; } = string.Empty;
    public string BestCandidateBlueprint { get; set; } = string.Empty;
    public string BestCandidatePath { get; set; } = string.Empty;
    public double BestCandidateScore { get; set; }
    public string CandidateLevel { get; set; } = "Blocked";
    public string SafetyLevel { get; set; } = "Unsafe";
    public string CandidateReason { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public List<BlueprintCandidateDetail> Candidates { get; } = new();
}

public sealed class BlueprintCandidateDetail
{
    public int Rank { get; set; }
    public string CandidateProvider { get; set; } = string.Empty;
    public string CandidateProduct { get; set; } = string.Empty;
    public string CandidateBlueprint { get; set; } = string.Empty;
    public string CandidatePath { get; set; } = string.Empty;
    public string CandidateType { get; set; } = "Blueprint";
    public double CandidateScore { get; set; }
    public string MatchReason { get; set; } = string.Empty;
}

public sealed class BlueprintCandidateKindBucket
{
    public string Kind { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int StrongCandidateCount { get; set; }
    public int ProbableCandidateCount { get; set; }
    public int WeakCandidateCount { get; set; }
    public int BlockedCandidateCount { get; set; }
    public int CriticalCount { get; set; }
    public string Action { get; set; } = string.Empty;
}

public sealed class BlueprintCandidatePackageQueueItem
{
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public int MissingBlueprintCount { get; set; }
    public int StrongCandidateCount { get; set; }
    public int ProbableCandidateCount { get; set; }
    public int ManualReviewCount { get; set; }
    public string PackageAction { get; set; } = string.Empty;
    public string MissingPackageName => string.IsNullOrWhiteSpace(MissingProduct) ? MissingProvider : MissingProvider + " / " + MissingProduct;
}
