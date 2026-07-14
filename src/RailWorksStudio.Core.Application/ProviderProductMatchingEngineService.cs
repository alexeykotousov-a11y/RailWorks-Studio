using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.2 Provider/Product Matching layer for the Intelligent Asset Resolution Platform.
/// It uses RC24.1 missing-asset resolution output and the existing asset index to rank the
/// most probable provider/product packages without changing any RC21-RC23 scan algorithms.
/// </summary>
public sealed class ProviderProductMatchingEngineService
{
    public ProviderProductMatchingSummary Build(
        MissingAssetResolutionSummary missingResolution,
        AssetDatabaseIndex index,
        DependencyGraphResult? graph = null)
    {
        if (missingResolution is null || missingResolution.Items.Count == 0)
        {
            return ProviderProductMatchingSummary.Empty;
        }

        var safeIndex = index ?? new AssetDatabaseIndex();
        var summary = new ProviderProductMatchingSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = missingResolution.RoutePath,
            MissingAssetCount = missingResolution.MissingAssetCount,
            SourceCandidateCount = missingResolution.CandidateCount,
            IndexedBlueprintCount = safeIndex.Summary.IndexedBlueprints,
            IndexedProviderCount = safeIndex.Summary.ProviderCount,
            IndexedProductCount = safeIndex.Summary.ProductCount,
            GraphNodeCount = graph?.NodeCount ?? missingResolution.TotalGraphNodes,
            GraphEdgeCount = graph?.EdgeCount ?? missingResolution.TotalGraphEdges
        };

        var indexedProducts = BuildIndexedProductProfiles(safeIndex).ToList();
        var exactProducts = BuildExactProductProfiles(missingResolution).ToList();
        var allProfiles = MergeProfiles(exactProducts, indexedProducts).ToList();

        var order = 1;
        foreach (var group in missingResolution.Items
            .GroupBy(x => BuildPackageKey(x.Provider, x.Product), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count(i => i.Priority == "Critical"))
            .ThenByDescending(x => x.Count())
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var missingItems = group.ToList();
            var first = missingItems.First();
            var bestCandidate = SelectBestCandidate(first.Provider, first.Product, missingItems, allProfiles);
            var confidence = BuildConfidence(first.Provider, first.Product, missingItems, bestCandidate, safeIndex);

            summary.Matches.Add(new ProviderProductMatchItem
            {
                Order = order++,
                MissingProvider = NormalizeText(first.Provider),
                MissingProduct = NormalizeText(first.Product),
                MissingBlueprintCount = missingItems.Count,
                CriticalBlueprintCount = missingItems.Count(x => x.Priority == "Critical"),
                HighBlueprintCount = missingItems.Count(x => x.Priority == "High"),
                AutoAssistedCount = missingItems.Count(x => x.ResolutionMode == "Auto-assisted"),
                ManualReviewCount = missingItems.Count(x => x.ResolutionMode == "Manual review"),
                UnresolvedCount = missingItems.Count(x => x.ResolutionMode == "Unresolved"),
                SuggestedProvider = bestCandidate.Provider,
                SuggestedProduct = bestCandidate.Product,
                SuggestedBlueprintCoverage = bestCandidate.BlueprintCount,
                MatchScore = confidence,
                MatchLevel = BuildMatchLevel(confidence),
                MatchReason = BuildMatchReason(first.Provider, first.Product, missingItems, bestCandidate, confidence),
                OperatorAction = BuildOperatorAction(confidence, first.Provider, first.Product, bestCandidate)
            });
        }

        foreach (var providerGroup in summary.Matches.GroupBy(x => x.SuggestedProvider, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Sum(i => i.MatchScore + i.CriticalBlueprintCount * 5))
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(providerGroup.Key))
            {
                continue;
            }

            var list = providerGroup.ToList();
            summary.ProviderActions.Add(new ProviderProductProviderAction
            {
                Provider = providerGroup.Key,
                ProductCount = list.Select(x => x.SuggestedProduct).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                MissingBlueprintCount = list.Sum(x => x.MissingBlueprintCount),
                CriticalBlueprintCount = list.Sum(x => x.CriticalBlueprintCount),
                AverageMatchScore = list.Count == 0 ? 0 : Math.Round(list.Average(x => x.MatchScore), 1),
                Action = BuildProviderAction(list)
            });
        }

        foreach (var item in summary.Matches.OrderByDescending(x => x.CriticalBlueprintCount).ThenByDescending(x => x.MatchScore).Take(80))
        {
            summary.ReviewQueue.Add(new ProviderProductReviewQueueItem
            {
                Order = item.Order,
                MissingPackage = item.MissingPackageName,
                SuggestedPackage = item.SuggestedPackageName,
                Severity = item.CriticalBlueprintCount > 0 ? "Critical" : item.UnresolvedCount > 0 ? "High" : "Normal",
                MatchScore = item.MatchScore,
                RequiredCheck = BuildRequiredCheck(item)
            });
        }

        summary.StrongMatchCount = summary.Matches.Count(x => x.MatchLevel == "Strong");
        summary.ProbableMatchCount = summary.Matches.Count(x => x.MatchLevel == "Probable");
        summary.WeakMatchCount = summary.Matches.Count(x => x.MatchLevel == "Weak");
        summary.BlockedMatchCount = summary.Matches.Count(x => x.MatchLevel == "Blocked");
        summary.CriticalPackageCount = summary.Matches.Count(x => x.CriticalBlueprintCount > 0);
        summary.ReadinessScore = BuildReadinessScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.Summary = BuildExecutiveSummary(summary);
        return summary;
    }

    private static IEnumerable<ProviderProductProfile> BuildIndexedProductProfiles(AssetDatabaseIndex index)
    {
        foreach (var group in index.Entries.Values
            .GroupBy(x => BuildPackageKey(x.Provider, x.Product), StringComparer.OrdinalIgnoreCase))
        {
            var first = group.First();
            var blueprints = group.Select(x => NormalizeBlueprint(x.Blueprint)).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            yield return new ProviderProductProfile
            {
                Provider = NormalizeText(first.Provider),
                Product = NormalizeText(first.Product),
                BlueprintCount = blueprints.Count,
                BlueprintNames = blueprints,
                Source = "Asset index"
            };
        }
    }

    private static IEnumerable<ProviderProductProfile> BuildExactProductProfiles(MissingAssetResolutionSummary missingResolution)
    {
        foreach (var group in missingResolution.Items
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider) || !string.IsNullOrWhiteSpace(x.Product))
            .GroupBy(x => BuildPackageKey(x.Provider, x.Product), StringComparer.OrdinalIgnoreCase))
        {
            var first = group.First();
            var blueprints = group.Select(x => NormalizeBlueprint(x.Blueprint)).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            yield return new ProviderProductProfile
            {
                Provider = NormalizeText(first.Provider),
                Product = NormalizeText(first.Product),
                BlueprintCount = blueprints.Count,
                BlueprintNames = blueprints,
                Source = "Missing references"
            };
        }
    }

    private static IEnumerable<ProviderProductProfile> MergeProfiles(IEnumerable<ProviderProductProfile> primary, IEnumerable<ProviderProductProfile> secondary)
    {
        var byKey = new Dictionary<string, ProviderProductProfile>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in primary.Concat(secondary))
        {
            var key = BuildPackageKey(profile.Provider, profile.Product);
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            if (!byKey.TryGetValue(key, out var existing))
            {
                byKey[key] = profile;
                continue;
            }

            foreach (var blueprint in profile.BlueprintNames)
            {
                if (!existing.BlueprintNames.Contains(blueprint, StringComparer.OrdinalIgnoreCase))
                {
                    existing.BlueprintNames.Add(blueprint);
                }
            }

            existing.BlueprintCount = Math.Max(existing.BlueprintCount, existing.BlueprintNames.Count);
            if (existing.Source != profile.Source)
            {
                existing.Source = "Missing references + asset index";
            }
        }

        return byKey.Values;
    }

    private static ProviderProductProfile SelectBestCandidate(string provider, string product, IReadOnlyCollection<MissingAssetResolutionItem> missingItems, IReadOnlyCollection<ProviderProductProfile> candidates)
    {
        var normalizedProvider = NormalizeText(provider);
        var normalizedProduct = NormalizeText(product);
        var exact = candidates.FirstOrDefault(x =>
            string.Equals(x.Provider, normalizedProvider, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Product, normalizedProduct, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var best = candidates
            .Select(x => new { Profile = x, Score = ScoreProfile(normalizedProvider, normalizedProduct, missingItems, x) })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Profile.BlueprintCount)
            .FirstOrDefault();

        return best?.Profile ?? ProviderProductProfile.Empty;
    }

    private static int ScoreProfile(string provider, string product, IReadOnlyCollection<MissingAssetResolutionItem> missingItems, ProviderProductProfile profile)
    {
        var score = 0;
        if (!string.IsNullOrWhiteSpace(provider) && string.Equals(provider, profile.Provider, StringComparison.OrdinalIgnoreCase)) score += 45;
        if (!string.IsNullOrWhiteSpace(product) && string.Equals(product, profile.Product, StringComparison.OrdinalIgnoreCase)) score += 45;
        if (!string.IsNullOrWhiteSpace(provider) && ContainsToken(profile.Provider, provider)) score += 15;
        if (!string.IsNullOrWhiteSpace(product) && ContainsToken(profile.Product, product)) score += 15;

        var missingBlueprints = missingItems.Select(x => NormalizeBlueprint(x.Blueprint)).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        var overlap = missingBlueprints.Count(x => profile.BlueprintNames.Contains(x, StringComparer.OrdinalIgnoreCase));
        score += Math.Min(30, overlap * 10);

        return Math.Max(0, Math.Min(100, score));
    }

    private static double BuildConfidence(string provider, string product, IReadOnlyCollection<MissingAssetResolutionItem> missingItems, ProviderProductProfile candidate, AssetDatabaseIndex index)
    {
        if (candidate == ProviderProductProfile.Empty)
        {
            return 0;
        }

        var score = ScoreProfile(NormalizeText(provider), NormalizeText(product), missingItems, candidate);
        if (!string.IsNullOrWhiteSpace(provider) && !string.IsNullOrWhiteSpace(product) && index.Entries.Values.Any(x =>
            string.Equals(x.Provider, provider, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Product, product, StringComparison.OrdinalIgnoreCase)))
        {
            score += 10;
        }

        if (missingItems.Any(x => x.ResolutionMode == "Auto-assisted")) score += 5;
        if (missingItems.Any(x => x.Priority == "Critical" && x.ResolutionMode == "Unresolved")) score -= 10;
        return Math.Round(Math.Max(0.0, Math.Min(100.0, (double)score)), 1);
    }

    private static string BuildMatchLevel(double score)
    {
        if (score >= 85) return "Strong";
        if (score >= 65) return "Probable";
        if (score >= 35) return "Weak";
        return "Blocked";
    }

    private static string BuildMatchReason(string provider, string product, IReadOnlyCollection<MissingAssetResolutionItem> missingItems, ProviderProductProfile candidate, double score)
    {
        if (score <= 0 || candidate == ProviderProductProfile.Empty)
        {
            return "No reliable provider/product candidate could be selected from current local index and missing-reference data.";
        }

        var exactProvider = string.Equals(NormalizeText(provider), candidate.Provider, StringComparison.OrdinalIgnoreCase);
        var exactProduct = string.Equals(NormalizeText(product), candidate.Product, StringComparison.OrdinalIgnoreCase);
        if (exactProvider && exactProduct)
        {
            return $"Exact provider/product match with {candidate.BlueprintCount:N0} related blueprint(s) in matching data.";
        }

        return $"Best available provider/product candidate selected by name similarity and blueprint overlap for {missingItems.Count:N0} missing reference(s).";
    }

    private static string BuildOperatorAction(double score, string provider, string product, ProviderProductProfile candidate)
    {
        if (score >= 85)
        {
            return $"Use {candidate.PackageName} as the primary package candidate and pass it to RC24 validation before restore.";
        }

        if (score >= 65)
        {
            return $"Review {candidate.PackageName} against route requirements; keep as probable candidate.";
        }

        if (score >= 35)
        {
            return $"Do not auto-restore. Compare {candidate.PackageName} manually with missing package {BuildPackageName(provider, product)}.";
        }

        return $"Locate or install the original package {BuildPackageName(provider, product)}, then rebuild the asset index.";
    }

    private static string BuildProviderAction(IReadOnlyCollection<ProviderProductMatchItem> items)
    {
        if (items.Any(x => x.MatchLevel == "Blocked" && x.CriticalBlueprintCount > 0)) return "Install original provider packages before assisted recovery.";
        if (items.Any(x => x.MatchLevel == "Weak")) return "Perform manual provider/product verification before recovery.";
        if (items.All(x => x.MatchLevel == "Strong")) return "Provider is ready for validation-gated assisted recovery.";
        return "Keep provider in review queue with probable package candidates.";
    }

    private static string BuildRequiredCheck(ProviderProductMatchItem item)
    {
        if (item.MatchLevel == "Strong") return "Confirm package exists in Assets and run RC24 validation gate.";
        if (item.MatchLevel == "Probable") return "Compare provider/product naming and sample blueprints before restore.";
        if (item.MatchLevel == "Weak") return "Manual operator approval required; do not auto-apply.";
        return "No candidate available; install missing package or rescan asset library.";
    }

    private static int BuildReadinessScore(ProviderProductMatchingSummary summary)
    {
        if (summary.MissingAssetCount == 0) return 100;
        var weighted = summary.StrongMatchCount * 100 + summary.ProbableMatchCount * 70 + summary.WeakMatchCount * 35;
        var raw = weighted / Math.Max(1, summary.Matches.Count);
        var penalty = summary.BlockedMatchCount * 12 + summary.CriticalPackageCount * 2;
        return Math.Max(0, Math.Min(100, raw - penalty));
    }

    private static string BuildCommercialStatus(ProviderProductMatchingSummary summary)
    {
        if (summary.Matches.Count == 0) return "Waiting for missing asset resolution";
        if (summary.BlockedMatchCount > 0 && summary.CriticalPackageCount > 0) return "Provider/product matching blocked by critical missing packages";
        if (summary.BlockedMatchCount > 0) return "Provider/product matching requires package installation";
        if (summary.WeakMatchCount > 0) return "Provider/product candidates require manual review";
        if (summary.ProbableMatchCount > 0) return "Provider/product candidates prepared for review";
        return "Provider/product candidates ready for validation";
    }

    private static string BuildExecutiveSummary(ProviderProductMatchingSummary summary)
    {
        return $"RC24.2 Provider/Product Matching prepared {summary.Matches.Count:N0} package match group(s): {summary.StrongMatchCount:N0} strong, {summary.ProbableMatchCount:N0} probable, {summary.WeakMatchCount:N0} weak, {summary.BlockedMatchCount:N0} blocked.";
    }

    private static bool ContainsToken(string source, string token)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(token)) return false;
        return source.Contains(token, StringComparison.OrdinalIgnoreCase) || token.Contains(source, StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildPackageKey(string? provider, string? product) => NormalizeText(provider) + "|" + NormalizeText(product);
    private static string BuildPackageName(string? provider, string? product)
    {
        var safeProvider = NormalizeText(provider);
        var safeProduct = NormalizeText(product);
        if (string.IsNullOrWhiteSpace(safeProvider) && string.IsNullOrWhiteSpace(safeProduct)) return "Unknown package";
        if (string.IsNullOrWhiteSpace(safeProduct)) return safeProvider;
        if (string.IsNullOrWhiteSpace(safeProvider)) return safeProduct;
        return safeProvider + " / " + safeProduct;
    }

    private static string NormalizeText(string? value) => (value ?? string.Empty).Trim();
    private static string NormalizeBlueprint(string? value) => (value ?? string.Empty).Replace('/', '\\').Trim();

    private sealed class ProviderProductProfile
    {
        public string Provider { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
        public int BlueprintCount { get; set; }
        public List<string> BlueprintNames { get; set; } = new();
        public string Source { get; set; } = string.Empty;
        public string PackageName => BuildPackageName(Provider, Product);
        public static ProviderProductProfile Empty { get; } = new();
    }
}

public sealed class ProviderProductMatchingSummary
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int MissingAssetCount { get; set; }
    public int SourceCandidateCount { get; set; }
    public int IndexedBlueprintCount { get; set; }
    public int IndexedProviderCount { get; set; }
    public int IndexedProductCount { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int StrongMatchCount { get; set; }
    public int ProbableMatchCount { get; set; }
    public int WeakMatchCount { get; set; }
    public int BlockedMatchCount { get; set; }
    public int CriticalPackageCount { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string Summary { get; set; } = "Provider/product matching is not prepared.";
    public List<ProviderProductMatchItem> Matches { get; } = new();
    public List<ProviderProductProviderAction> ProviderActions { get; } = new();
    public List<ProviderProductReviewQueueItem> ReviewQueue { get; } = new();

    public static ProviderProductMatchingSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for missing asset resolution",
        Summary = "Run RC24.1 Missing Asset Resolution before provider/product matching."
    };
}

public sealed class ProviderProductMatchItem
{
    public int Order { get; set; }
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public int MissingBlueprintCount { get; set; }
    public int CriticalBlueprintCount { get; set; }
    public int HighBlueprintCount { get; set; }
    public int AutoAssistedCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int UnresolvedCount { get; set; }
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public int SuggestedBlueprintCoverage { get; set; }
    public double MatchScore { get; set; }
    public string MatchLevel { get; set; } = "Blocked";
    public string MatchReason { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public string MissingPackageName => string.IsNullOrWhiteSpace(MissingProduct) ? MissingProvider : MissingProvider + " / " + MissingProduct;
    public string SuggestedPackageName => string.IsNullOrWhiteSpace(SuggestedProduct) ? SuggestedProvider : SuggestedProvider + " / " + SuggestedProduct;
}

public sealed class ProviderProductProviderAction
{
    public string Provider { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int MissingBlueprintCount { get; set; }
    public int CriticalBlueprintCount { get; set; }
    public double AverageMatchScore { get; set; }
    public string Action { get; set; } = string.Empty;
}

public sealed class ProviderProductReviewQueueItem
{
    public int Order { get; set; }
    public string MissingPackage { get; set; } = string.Empty;
    public string SuggestedPackage { get; set; } = string.Empty;
    public string Severity { get; set; } = "Normal";
    public double MatchScore { get; set; }
    public string RequiredCheck { get; set; } = string.Empty;
}
