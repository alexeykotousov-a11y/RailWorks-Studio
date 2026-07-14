using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.4 Rolling Stock Replacement Engine for the Intelligent Asset Resolution Platform.
/// Builds read-only replacement recommendations for missing rail vehicles from RC24.1-RC24.3 outputs.
/// This engine does not edit route/scenario files and does not perform automatic replacement.
/// </summary>
public sealed class RollingStockReplacementEngineService
{
    public RollingStockReplacementSummary Build(
        MissingAssetResolutionSummary missingResolution,
        ProviderProductMatchingSummary providerProductMatching,
        BlueprintCandidateSummary blueprintCandidates,
        AssetDatabaseIndex index,
        DependencyGraphResult? graph = null)
    {
        if (missingResolution is null || missingResolution.Items.Count == 0)
        {
            return RollingStockReplacementSummary.Empty;
        }

        var safeProviderMatching = providerProductMatching ?? ProviderProductMatchingSummary.Empty;
        var safeBlueprintCandidates = blueprintCandidates ?? BlueprintCandidateSummary.Empty;
        var safeIndex = index ?? new AssetDatabaseIndex();

        var rollingStockItems = missingResolution.Items
            .Where(IsRollingStockReference)
            .OrderByDescending(x => x.Priority == "Critical")
            .ThenByDescending(x => x.Priority == "High")
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var availableRollingStock = safeIndex.Entries.Values
            .Where(IsRollingStockIndexEntry)
            .DistinctBy(x => BuildReplacementIdentity(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var summary = new RollingStockReplacementSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = missingResolution.RoutePath,
            MissingAssetCount = missingResolution.MissingAssetCount,
            MissingRollingStockCount = rollingStockItems.Count,
            IndexedRollingStockCount = availableRollingStock.Count,
            ProviderProductMatchCount = safeProviderMatching.Matches.Count,
            BlueprintCandidateCount = safeBlueprintCandidates.Items.Count,
            GraphNodeCount = graph?.NodeCount ?? missingResolution.TotalGraphNodes,
            GraphEdgeCount = graph?.EdgeCount ?? missingResolution.TotalGraphEdges
        };

        var order = 1;
        foreach (var missing in rollingStockItems)
        {
            var packageMatch = FindPackageMatch(missing, safeProviderMatching);
            var blueprintItem = FindBlueprintCandidate(missing, safeBlueprintCandidates);
            var replacementCandidates = BuildReplacementCandidates(missing, packageMatch, blueprintItem, availableRollingStock)
                .Take(6)
                .ToList();

            var best = replacementCandidates.FirstOrDefault();
            var bestScore = best?.ReplacementScore ?? 0.0;

            var item = new RollingStockReplacementItem
            {
                Order = order++,
                MissingAsset = NormalizeText(missing.MissingAsset),
                MissingProvider = NormalizeText(missing.Provider),
                MissingProduct = NormalizeText(missing.Product),
                MissingBlueprint = NormalizeBlueprint(missing.Blueprint),
                MissingKind = NormalizeText(missing.Kind),
                SourceFile = NormalizeText(missing.SourceFile),
                Priority = NormalizeText(missing.Priority),
                ProviderProductMatchLevel = packageMatch?.MatchLevel ?? "Blocked",
                ProviderProductMatchScore = packageMatch?.MatchScore ?? 0.0,
                BlueprintCandidateLevel = blueprintItem?.CandidateLevel ?? "Blocked",
                BlueprintCandidateScore = blueprintItem?.BestCandidateScore ?? 0.0,
                BestReplacementProvider = best?.ReplacementProvider ?? string.Empty,
                BestReplacementProduct = best?.ReplacementProduct ?? string.Empty,
                BestReplacementBlueprint = best?.ReplacementBlueprint ?? string.Empty,
                BestReplacementPath = best?.ReplacementPath ?? string.Empty,
                BestReplacementType = best?.ReplacementType ?? string.Empty,
                BestReplacementScore = bestScore,
                ReplacementLevel = BuildReplacementLevel(bestScore),
                SafetyLevel = BuildSafetyLevel(missing, packageMatch, blueprintItem, bestScore),
                ReplacementMode = BuildReplacementMode(missing, bestScore),
                ReplacementReason = BuildReplacementReason(missing, packageMatch, blueprintItem, best),
                OperatorAction = BuildOperatorAction(missing, bestScore, packageMatch, blueprintItem)
            };

            foreach (var candidate in replacementCandidates)
            {
                item.Candidates.Add(candidate);
            }

            summary.Items.Add(item);
        }

        foreach (var group in summary.Items.GroupBy(x => NormalizeRollingStockFamily(x.MissingBlueprint), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count())
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var list = group.ToList();
            summary.FamilyBuckets.Add(new RollingStockReplacementFamilyBucket
            {
                Family = group.Key,
                MissingCount = list.Count,
                StrongReplacementCount = list.Count(x => x.ReplacementLevel == "Strong"),
                ProbableReplacementCount = list.Count(x => x.ReplacementLevel == "Probable"),
                ManualReviewCount = list.Count(x => x.SafetyLevel != "Safe"),
                CriticalCount = list.Count(x => x.Priority == "Critical"),
                Action = BuildFamilyAction(list)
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
            summary.PackageQueues.Add(new RollingStockReplacementPackageQueueItem
            {
                MissingProvider = first.MissingProvider,
                MissingProduct = first.MissingProduct,
                MissingRollingStockCount = list.Count,
                StrongReplacementCount = list.Count(x => x.ReplacementLevel == "Strong"),
                ProbableReplacementCount = list.Count(x => x.ReplacementLevel == "Probable"),
                ManualReviewCount = list.Count(x => x.SafetyLevel != "Safe"),
                PackageAction = BuildPackageAction(list)
            });
        }

        summary.StrongReplacementCount = summary.Items.Count(x => x.ReplacementLevel == "Strong");
        summary.ProbableReplacementCount = summary.Items.Count(x => x.ReplacementLevel == "Probable");
        summary.WeakReplacementCount = summary.Items.Count(x => x.ReplacementLevel == "Weak");
        summary.BlockedReplacementCount = summary.Items.Count(x => x.ReplacementLevel == "Blocked");
        summary.SafeReplacementCount = summary.Items.Count(x => x.SafetyLevel == "Safe");
        summary.ManualReviewCount = summary.Items.Count(x => x.SafetyLevel == "Manual review");
        summary.UnsafeReplacementCount = summary.Items.Count(x => x.SafetyLevel == "Unsafe");
        summary.ReadinessScore = BuildReadinessScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.Summary = BuildExecutiveSummary(summary);

        return summary;
    }

    private static IEnumerable<RollingStockReplacementCandidate> BuildReplacementCandidates(
        MissingAssetResolutionItem missing,
        ProviderProductMatchItem? packageMatch,
        BlueprintCandidateItem? blueprintItem,
        IReadOnlyCollection<AssetIndexEntry> availableRollingStock)
    {
        var missingProvider = NormalizeText(missing.Provider);
        var missingProduct = NormalizeText(missing.Product);
        var missingBlueprint = NormalizeBlueprint(missing.Blueprint);
        var suggestedProvider = NormalizeText(packageMatch?.SuggestedProvider);
        var suggestedProduct = NormalizeText(packageMatch?.SuggestedProduct);
        var blueprintCandidatePath = NormalizeBlueprint(blueprintItem?.BestCandidateBlueprint);

        return availableRollingStock
            .Select(entry => new
            {
                Entry = entry,
                Score = ScoreReplacement(missingProvider, missingProduct, missingBlueprint, suggestedProvider, suggestedProduct, blueprintCandidatePath, packageMatch, blueprintItem, entry)
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Entry.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Entry.Blueprint, StringComparer.OrdinalIgnoreCase)
            .Select((x, index) => new RollingStockReplacementCandidate
            {
                Rank = index + 1,
                ReplacementProvider = NormalizeText(x.Entry.Provider),
                ReplacementProduct = NormalizeText(x.Entry.Product),
                ReplacementBlueprint = NormalizeBlueprint(x.Entry.Blueprint),
                ReplacementPath = NormalizeText(x.Entry.Path),
                ReplacementType = NormalizeText(x.Entry.Type),
                ReplacementScore = Math.Round((double)Math.Max(0, Math.Min(100, x.Score)), 1),
                MatchReason = BuildCandidateReason(missingBlueprint, missingProvider, missingProduct, suggestedProvider, suggestedProduct, blueprintCandidatePath, x.Entry, x.Score)
            });
    }

    private static int ScoreReplacement(
        string missingProvider,
        string missingProduct,
        string missingBlueprint,
        string suggestedProvider,
        string suggestedProduct,
        string blueprintCandidatePath,
        ProviderProductMatchItem? packageMatch,
        BlueprintCandidateItem? blueprintItem,
        AssetIndexEntry entry)
    {
        var score = 0;
        var entryProvider = NormalizeText(entry.Provider);
        var entryProduct = NormalizeText(entry.Product);
        var entryBlueprint = NormalizeBlueprint(entry.Blueprint);

        if (!string.IsNullOrWhiteSpace(missingProvider) && string.Equals(missingProvider, entryProvider, StringComparison.OrdinalIgnoreCase)) score += 24;
        if (!string.IsNullOrWhiteSpace(missingProduct) && string.Equals(missingProduct, entryProduct, StringComparison.OrdinalIgnoreCase)) score += 24;
        if (!string.IsNullOrWhiteSpace(suggestedProvider) && string.Equals(suggestedProvider, entryProvider, StringComparison.OrdinalIgnoreCase)) score += 14;
        if (!string.IsNullOrWhiteSpace(suggestedProduct) && string.Equals(suggestedProduct, entryProduct, StringComparison.OrdinalIgnoreCase)) score += 14;

        if (!string.IsNullOrWhiteSpace(missingBlueprint) && string.Equals(missingBlueprint, entryBlueprint, StringComparison.OrdinalIgnoreCase)) score += 32;
        if (!string.IsNullOrWhiteSpace(blueprintCandidatePath) && string.Equals(blueprintCandidatePath, entryBlueprint, StringComparison.OrdinalIgnoreCase)) score += 22;
        if (!string.IsNullOrWhiteSpace(missingBlueprint) && SameFileName(missingBlueprint, entryBlueprint)) score += 18;
        if (!string.IsNullOrWhiteSpace(missingBlueprint) && SameParentFolder(missingBlueprint, entryBlueprint)) score += 9;
        if (!string.IsNullOrWhiteSpace(missingBlueprint) && SameRollingStockFamily(missingBlueprint, entryBlueprint)) score += 12;

        if (packageMatch is not null && packageMatch.MatchLevel == "Strong") score += 5;
        if (packageMatch is not null && packageMatch.MatchLevel == "Probable") score += 3;
        if (packageMatch is not null && packageMatch.MatchLevel == "Blocked") score -= 12;

        if (blueprintItem is not null && blueprintItem.CandidateLevel == "Strong") score += 6;
        if (blueprintItem is not null && blueprintItem.CandidateLevel == "Probable") score += 3;
        if (blueprintItem is not null && blueprintItem.SafetyLevel == "Unsafe") score -= 8;

        return Math.Max(0, Math.Min(100, score));
    }

    private static bool IsRollingStockReference(MissingAssetResolutionItem item)
    {
        var kind = NormalizeText(item.Kind);
        var blueprint = NormalizeBlueprint(item.Blueprint);
        var asset = NormalizeText(item.MissingAsset);

        return ContainsAny(kind, "rolling", "stock", "engine", "wagon", "vehicle", "consist", "train")
            || ContainsAny(blueprint, @"railvehicles\", @"rail vehicles\", @"engine\", @"wagon\", @"passenger\", @"freight\", @"diesel\", @"electric\", @"steam\", @"consist\", @"coupling\")
            || ContainsAny(asset, "railvehicles", "engine", "wagon", "coach", "locomotive", "consist");
    }

    private static bool IsRollingStockIndexEntry(AssetIndexEntry entry)
    {
        var type = NormalizeText(entry.Type);
        var blueprint = NormalizeBlueprint(entry.Blueprint);
        var path = NormalizeText(entry.Path);

        return ContainsAny(type, "rolling", "stock", "engine", "wagon", "vehicle", "train")
            || ContainsAny(blueprint, @"railvehicles\", @"engine\", @"wagon\", @"passenger\", @"freight\", @"diesel\", @"electric\", @"steam\", @"consist\", @"coupling\")
            || ContainsAny(path, "railvehicles", "engine", "wagon", "coach", "locomotive", "consist");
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

    private static BlueprintCandidateItem? FindBlueprintCandidate(MissingAssetResolutionItem missing, BlueprintCandidateSummary blueprintCandidates)
    {
        var provider = NormalizeText(missing.Provider);
        var product = NormalizeText(missing.Product);
        var blueprint = NormalizeBlueprint(missing.Blueprint);

        return blueprintCandidates.Items.FirstOrDefault(x =>
                string.Equals(NormalizeText(x.MissingProvider), provider, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizeText(x.MissingProduct), product, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizeBlueprint(x.MissingBlueprint), blueprint, StringComparison.OrdinalIgnoreCase))
            ?? blueprintCandidates.Items.FirstOrDefault(x =>
                string.Equals(NormalizeBlueprint(x.MissingBlueprint), blueprint, StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildReplacementLevel(double score)
    {
        if (score >= 88) return "Strong";
        if (score >= 70) return "Probable";
        if (score >= 42) return "Weak";
        return "Blocked";
    }

    private static string BuildSafetyLevel(MissingAssetResolutionItem missing, ProviderProductMatchItem? packageMatch, BlueprintCandidateItem? blueprintItem, double score)
    {
        if (score >= 92 && packageMatch is not null && packageMatch.MatchLevel == "Strong" && blueprintItem is not null && blueprintItem.SafetyLevel == "Safe" && missing.Priority != "Critical")
        {
            return "Safe";
        }

        if (score >= 78 && packageMatch is not null && packageMatch.MatchLevel != "Blocked")
        {
            return "Manual review";
        }

        return "Unsafe";
    }

    private static string BuildReplacementMode(MissingAssetResolutionItem missing, double score)
    {
        if (score >= 92 && missing.Priority != "Critical") return "Assisted replacement candidate";
        if (score >= 70) return "Manual replacement review";
        return "Original rolling-stock package required";
    }

    private static string BuildReplacementReason(MissingAssetResolutionItem missing, ProviderProductMatchItem? packageMatch, BlueprintCandidateItem? blueprintItem, RollingStockReplacementCandidate? best)
    {
        if (best is null)
        {
            return "No rolling-stock replacement candidate was found in the current local asset index.";
        }

        if (best.ReplacementScore >= 88)
        {
            return "Best rolling-stock candidate has strong package and blueprint-path evidence.";
        }

        if (packageMatch is not null && packageMatch.MatchLevel == "Strong")
        {
            return "Provider/product evidence is strong, but rolling-stock behavior and physics still require operator review.";
        }

        if (blueprintItem is not null && blueprintItem.CandidateLevel == "Probable")
        {
            return "Blueprint-level candidate exists, but rolling-stock replacement should be validated manually.";
        }

        return "Low-confidence rolling-stock substitute. Use only as an informational candidate.";
    }

    private static string BuildOperatorAction(MissingAssetResolutionItem missing, double score, ProviderProductMatchItem? packageMatch, BlueprintCandidateItem? blueprintItem)
    {
        if (score >= 92 && packageMatch is not null && packageMatch.MatchLevel == "Strong" && blueprintItem is not null && blueprintItem.SafetyLevel == "Safe" && missing.Priority != "Critical")
        {
            return "Prepare this rolling-stock candidate for validation-gated assisted replacement.";
        }

        if (score >= 70)
        {
            return "Compare visual model, cab requirements, coupling type, vehicle role and scenario path before replacement.";
        }

        return "Do not replace automatically. Install original rolling-stock package or rebuild the asset index.";
    }

    private static string BuildCandidateReason(string missingBlueprint, string missingProvider, string missingProduct, string suggestedProvider, string suggestedProduct, string blueprintCandidatePath, AssetIndexEntry entry, int score)
    {
        var entryBlueprint = NormalizeBlueprint(entry.Blueprint);
        if (string.Equals(missingBlueprint, entryBlueprint, StringComparison.OrdinalIgnoreCase)) return "Exact rolling-stock blueprint match.";
        if (!string.IsNullOrWhiteSpace(blueprintCandidatePath) && string.Equals(blueprintCandidatePath, entryBlueprint, StringComparison.OrdinalIgnoreCase)) return "Matches the RC24.3 blueprint candidate.";
        if (SameFileName(missingBlueprint, entryBlueprint)) return "Same rolling-stock blueprint filename with package evidence.";
        if (SameRollingStockFamily(missingBlueprint, entryBlueprint)) return "Same rolling-stock family or vehicle folder.";
        if (string.Equals(missingProvider, NormalizeText(entry.Provider), StringComparison.OrdinalIgnoreCase)
            && string.Equals(missingProduct, NormalizeText(entry.Product), StringComparison.OrdinalIgnoreCase)) return "Same original provider/product package.";
        if (string.Equals(suggestedProvider, NormalizeText(entry.Provider), StringComparison.OrdinalIgnoreCase)
            && string.Equals(suggestedProduct, NormalizeText(entry.Product), StringComparison.OrdinalIgnoreCase)) return "Matches RC24.2 provider/product candidate.";
        return $"Ranked by rolling-stock package, family and blueprint similarity. Score: {score:N0}.";
    }

    private static string BuildFamilyAction(IReadOnlyCollection<RollingStockReplacementItem> items)
    {
        if (items.Any(x => x.Priority == "Critical" && x.SafetyLevel == "Unsafe")) return "Critical rolling stock must be installed from the original package or reviewed by an expert.";
        if (items.Any(x => x.ReplacementLevel == "Blocked")) return "Family contains unresolved vehicles; keep it blocked until packages are available.";
        if (items.All(x => x.SafetyLevel == "Safe" || x.SafetyLevel == "Manual review")) return "Family is ready for validation-gated operator comparison.";
        return "Review vehicle role, consist placement and scenario compatibility before replacement.";
    }

    private static string BuildPackageAction(IReadOnlyCollection<RollingStockReplacementItem> items)
    {
        if (items.Any(x => x.ReplacementLevel == "Blocked")) return "Install missing rolling-stock package before recovery.";
        if (items.Any(x => x.SafetyLevel == "Unsafe")) return "Do not auto-apply; package contains unsafe rolling-stock substitutes.";
        if (items.All(x => x.ReplacementLevel == "Strong")) return "Package replacements can proceed to validation.";
        return "Package replacements require manual comparison.";
    }

    private static int BuildReadinessScore(RollingStockReplacementSummary summary)
    {
        if (summary.MissingRollingStockCount == 0) return 100;

        var weighted = summary.StrongReplacementCount * 100 + summary.ProbableReplacementCount * 74 + summary.WeakReplacementCount * 34;
        var raw = weighted / Math.Max(1, summary.Items.Count);
        var penalty = summary.BlockedReplacementCount * 12 + summary.UnsafeReplacementCount * 8 + summary.ManualReviewCount * 2;
        return Math.Max(0, Math.Min(100, raw - penalty));
    }

    private static string BuildCommercialStatus(RollingStockReplacementSummary summary)
    {
        if (summary.MissingRollingStockCount == 0) return "No missing rolling stock detected";
        if (summary.BlockedReplacementCount > 0 && summary.UnsafeReplacementCount > 0) return "Rolling-stock replacement blocked by unsafe unresolved vehicles";
        if (summary.BlockedReplacementCount > 0) return "Rolling-stock replacement requires original packages";
        if (summary.UnsafeReplacementCount > 0) return "Rolling-stock replacement requires manual safety review";
        if (summary.WeakReplacementCount > 0) return "Rolling-stock candidates prepared with manual review required";
        return "Rolling-stock replacement candidates ready for validation-gated review";
    }

    private static string BuildExecutiveSummary(RollingStockReplacementSummary summary)
    {
        if (summary.MissingRollingStockCount == 0)
        {
            return "RC24.4 did not detect missing rolling-stock references in the current missing asset set.";
        }

        return $"RC24.4 evaluated {summary.MissingRollingStockCount:N0} missing rolling-stock references. "
            + $"{summary.StrongReplacementCount:N0} strong, {summary.ProbableReplacementCount:N0} probable, "
            + $"{summary.WeakReplacementCount:N0} weak and {summary.BlockedReplacementCount:N0} blocked replacement decisions were prepared. "
            + $"Readiness score: {summary.ReadinessScore:N0}/100.";
    }

    private static bool SameFileName(string left, string right)
    {
        var leftName = Path.GetFileName(NormalizeBlueprint(left));
        var rightName = Path.GetFileName(NormalizeBlueprint(right));
        return !string.IsNullOrWhiteSpace(leftName)
            && !string.IsNullOrWhiteSpace(rightName)
            && string.Equals(leftName, rightName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameParentFolder(string left, string right)
    {
        var leftParent = Path.GetDirectoryName(NormalizeBlueprint(left)) ?? string.Empty;
        var rightParent = Path.GetDirectoryName(NormalizeBlueprint(right)) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(leftParent)
            && !string.IsNullOrWhiteSpace(rightParent)
            && string.Equals(leftParent, rightParent, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameRollingStockFamily(string left, string right)
    {
        var leftFamily = NormalizeRollingStockFamily(left);
        var rightFamily = NormalizeRollingStockFamily(right);
        return !string.IsNullOrWhiteSpace(leftFamily)
            && leftFamily != "Unknown rolling-stock family"
            && string.Equals(leftFamily, rightFamily, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeRollingStockFamily(string blueprint)
    {
        var normalized = NormalizeBlueprint(blueprint);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return "Unknown rolling-stock family";
        }

        var parts = normalized.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var railVehicleIndex = Array.FindIndex(parts, x => string.Equals(x, "RailVehicles", StringComparison.OrdinalIgnoreCase));
        if (railVehicleIndex >= 0 && parts.Length > railVehicleIndex + 2)
        {
            return $"{parts[railVehicleIndex + 1]} / {parts[railVehicleIndex + 2]}";
        }

        if (parts.Length >= 2)
        {
            return $"{parts[0]} / {parts[1]}";
        }

        return parts.Length == 1 ? parts[0] : "Unknown rolling-stock family";
    }

    private static bool ContainsAny(string value, params string[] tokens)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return tokens.Any(token => value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static string BuildPackageKey(string provider, string product)
    {
        return $"{NormalizeText(provider)}|{NormalizeText(product)}";
    }

    private static string BuildReplacementIdentity(string provider, string product, string blueprint)
    {
        return $"{NormalizeText(provider)}|{NormalizeText(product)}|{NormalizeBlueprint(blueprint)}";
    }

    private static string NormalizeBlueprint(string? value)
    {
        return (value ?? string.Empty).Replace('/', '\\').Trim();
    }

    private static string NormalizeText(string? value)
    {
        return (value ?? string.Empty).Trim();
    }
}

public sealed class RollingStockReplacementSummary
{
    public static RollingStockReplacementSummary Empty { get; } = new()
    {
        GeneratedAtUtc = DateTime.UtcNow,
        CommercialStatus = "Waiting for missing asset resolution",
        Summary = "RC24.4 Rolling Stock Replacement Engine has no input data yet."
    };

    public DateTime GeneratedAtUtc { get; set; }
    public string RoutePath { get; set; } = string.Empty;
    public int MissingAssetCount { get; set; }
    public int MissingRollingStockCount { get; set; }
    public int IndexedRollingStockCount { get; set; }
    public int ProviderProductMatchCount { get; set; }
    public int BlueprintCandidateCount { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int StrongReplacementCount { get; set; }
    public int ProbableReplacementCount { get; set; }
    public int WeakReplacementCount { get; set; }
    public int BlockedReplacementCount { get; set; }
    public int SafeReplacementCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int UnsafeReplacementCount { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<RollingStockReplacementItem> Items { get; } = new();
    public List<RollingStockReplacementFamilyBucket> FamilyBuckets { get; } = new();
    public List<RollingStockReplacementPackageQueueItem> PackageQueues { get; } = new();
}

public sealed class RollingStockReplacementItem
{
    public int Order { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string MissingKind { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string ProviderProductMatchLevel { get; set; } = string.Empty;
    public double ProviderProductMatchScore { get; set; }
    public string BlueprintCandidateLevel { get; set; } = string.Empty;
    public double BlueprintCandidateScore { get; set; }
    public string BestReplacementProvider { get; set; } = string.Empty;
    public string BestReplacementProduct { get; set; } = string.Empty;
    public string BestReplacementBlueprint { get; set; } = string.Empty;
    public string BestReplacementPath { get; set; } = string.Empty;
    public string BestReplacementType { get; set; } = string.Empty;
    public double BestReplacementScore { get; set; }
    public string ReplacementLevel { get; set; } = string.Empty;
    public string SafetyLevel { get; set; } = string.Empty;
    public string ReplacementMode { get; set; } = string.Empty;
    public string ReplacementReason { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public List<RollingStockReplacementCandidate> Candidates { get; } = new();
}

public sealed class RollingStockReplacementCandidate
{
    public int Rank { get; set; }
    public string ReplacementProvider { get; set; } = string.Empty;
    public string ReplacementProduct { get; set; } = string.Empty;
    public string ReplacementBlueprint { get; set; } = string.Empty;
    public string ReplacementPath { get; set; } = string.Empty;
    public string ReplacementType { get; set; } = string.Empty;
    public double ReplacementScore { get; set; }
    public string MatchReason { get; set; } = string.Empty;
}

public sealed class RollingStockReplacementFamilyBucket
{
    public string Family { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int StrongReplacementCount { get; set; }
    public int ProbableReplacementCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int CriticalCount { get; set; }
    public string Action { get; set; } = string.Empty;
}

public sealed class RollingStockReplacementPackageQueueItem
{
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public int MissingRollingStockCount { get; set; }
    public int StrongReplacementCount { get; set; }
    public int ProbableReplacementCount { get; set; }
    public int ManualReviewCount { get; set; }
    public string PackageAction { get; set; } = string.Empty;
}
