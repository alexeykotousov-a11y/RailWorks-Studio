using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AutoRecoveryRecommendationEngineService
{
    private const double SafeThreshold = 0.82;
    private const double ReviewThreshold = 0.62;

    public void Build(AiAssetRecoveryReport report)
    {
        report.AutoRecommendations.Clear();
        report.AutoActionPlans.Clear();

        if (report.Fingerprints.Count == 0)
        {
            return;
        }

        var bestCandidateByMissing = report.Candidates
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(c => c.Confidence).FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

        var patternsByMissing = BuildPatternLookup(report);
        var similarByMissing = BuildSimilarLookup(report);

        foreach (var fingerprint in report.Fingerprints)
        {
            bestCandidateByMissing.TryGetValue(fingerprint.MissingAsset, out var bestCandidate);
            patternsByMissing.TryGetValue(fingerprint.MissingAsset, out var bestPattern);
            similarByMissing.TryGetValue(fingerprint.MissingAsset, out var bestSimilar);

            var recommendation = BuildRecommendation(fingerprint, bestCandidate, bestPattern, bestSimilar);
            report.AutoRecommendations.Add(recommendation);
        }

        var ranked = report.AutoRecommendations
            .OrderByDescending(x => x.Confidence)
            .ThenBy(x => x.RecommendedOrigin, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.AutoRecommendations.Clear();
        for (var i = 0; i < ranked.Count; i++)
        {
            ranked[i].Rank = i + 1;
            report.AutoRecommendations.Add(ranked[i]);
        }

        BuildActionPlans(report);
    }

    private static AiAutoRecoveryRecommendation BuildRecommendation(
        AiAssetFingerprint fingerprint,
        AiAssetCandidate? candidate,
        AiAssetPattern? pattern,
        AiSimilarAssetMatchGroup? similar)
    {
        var candidateScore = candidate?.Confidence ?? 0;
        var patternScore = pattern?.Confidence ?? 0;
        var similarScore = similar?.SimilarityScore ?? 0;
        var blended = Clamp(candidateScore * 0.58 + patternScore * 0.24 + similarScore * 0.18);

        if (candidate is null && pattern is null && similar is null)
        {
            blended = 0;
        }
        else if (candidate is null)
        {
            blended = Clamp(patternScore * 0.56 + similarScore * 0.34);
        }

        var origin = candidate?.OriginHint;
        if (string.IsNullOrWhiteSpace(origin))
        {
            origin = pattern?.PackageName;
        }
        if (string.IsNullOrWhiteSpace(origin))
        {
            origin = similar?.PackageName;
        }
        if (string.IsNullOrWhiteSpace(origin))
        {
            origin = BuildPackageName(fingerprint.Provider, fingerprint.Product);
        }

        var sourceLayer = BuildSourceLayer(candidate, pattern, similar);
        var priority = blended >= SafeThreshold ? "Safe" : blended >= ReviewThreshold ? "Review" : "Manual";
        var safety = blended >= SafeThreshold ? "Guarded auto recovery" : blended >= ReviewThreshold ? "Operator review" : "Manual package search";
        var mode = blended >= SafeThreshold ? "Use best local candidate" : blended >= ReviewThreshold ? "Confirm then recover" : "Find original package";

        return new AiAutoRecoveryRecommendation
        {
            Priority = priority,
            MissingAsset = fingerprint.MissingAsset,
            RecommendedOrigin = origin ?? string.Empty,
            RecommendedAction = BuildAction(priority, candidate),
            RecoveryMode = mode,
            SafetyLevel = safety,
            Confidence = Math.Round(blended, 4),
            Evidence = BuildEvidence(candidate, pattern, similar),
            SourceLayer = sourceLayer,
            NextStep = BuildNextStep(priority, origin ?? BuildPackageName(fingerprint.Provider, fingerprint.Product))
        };
    }

    private static void BuildActionPlans(AiAssetRecoveryReport report)
    {
        var plans = report.AutoRecommendations
            .GroupBy(x => x.RecommendedOrigin, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var avg = group.Average(x => x.Confidence);
                var safeCount = group.Count(x => x.Confidence >= SafeThreshold);
                var reviewCount = group.Count(x => x.Confidence >= ReviewThreshold && x.Confidence < SafeThreshold);
                var manualCount = group.Count(x => x.Confidence < ReviewThreshold);
                var actionType = safeCount >= Math.Max(1, group.Count() / 2) ? "Guarded batch recovery" : reviewCount > 0 ? "Batch review" : "Manual package acquisition";
                var safety = avg >= SafeThreshold ? "Safe after backup" : avg >= ReviewThreshold ? "Review required" : "Manual only";

                return new AiAutoRecoveryActionPlan
                {
                    PackageName = group.Key,
                    ActionType = actionType,
                    AffectedAssets = group.Count(),
                    AverageConfidence = Math.Round(avg, 4),
                    SafetyLevel = safety,
                    Instruction = BuildPlanInstruction(actionType, group.Key),
                    Evidence = $"Safe: {safeCount:N0}; Review: {reviewCount:N0}; Manual: {manualCount:N0}."
                };
            })
            .OrderByDescending(x => x.AverageConfidence)
            .ThenByDescending(x => x.AffectedAssets)
            .ThenBy(x => x.PackageName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < plans.Count; i++)
        {
            plans[i].Order = i + 1;
            report.AutoActionPlans.Add(plans[i]);
        }
    }

    private static Dictionary<string, AiAssetPattern> BuildPatternLookup(AiAssetRecoveryReport report)
    {
        var map = new Dictionary<string, AiAssetPattern>(StringComparer.OrdinalIgnoreCase);
        foreach (var pattern in report.Patterns.OrderByDescending(x => x.Confidence))
        {
            foreach (var fingerprint in report.Fingerprints)
            {
                if (PatternMatches(pattern, fingerprint) && !map.ContainsKey(fingerprint.MissingAsset))
                {
                    map[fingerprint.MissingAsset] = pattern;
                }
            }
        }

        return map;
    }

    private static Dictionary<string, AiSimilarAssetMatchGroup> BuildSimilarLookup(AiAssetRecoveryReport report)
    {
        var groups = report.SimilarMatchGroups.ToDictionary(x => x.MatchKey, x => x, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, AiSimilarAssetMatchGroup>(StringComparer.OrdinalIgnoreCase);

        foreach (var member in report.SimilarMatchMembers.OrderByDescending(x => x.SimilarityScore))
        {
            if (!result.ContainsKey(member.MissingAsset) && groups.TryGetValue(member.MatchKey, out var group))
            {
                result[member.MissingAsset] = group;
            }
        }

        return result;
    }

    private static bool PatternMatches(AiAssetPattern pattern, AiAssetFingerprint fingerprint)
    {
        if (!string.IsNullOrWhiteSpace(pattern.Provider) && !EqualsIgnoreCase(pattern.Provider, fingerprint.Provider))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(pattern.Product) && !EqualsIgnoreCase(pattern.Product, fingerprint.Product))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(pattern.SemanticType) && !EqualsIgnoreCase(pattern.SemanticType, fingerprint.SemanticType))
        {
            return false;
        }

        return true;
    }

    private static string BuildSourceLayer(AiAssetCandidate? candidate, AiAssetPattern? pattern, AiSimilarAssetMatchGroup? similar)
    {
        var layers = new List<string>();
        if (candidate is not null) layers.Add("Ranked candidate");
        if (pattern is not null) layers.Add("Pattern recognition");
        if (similar is not null) layers.Add("Similar matching");
        return layers.Count == 0 ? "No local evidence" : string.Join(" + ", layers);
    }

    private static string BuildEvidence(AiAssetCandidate? candidate, AiAssetPattern? pattern, AiSimilarAssetMatchGroup? similar)
    {
        var parts = new List<string>();
        if (candidate is not null) parts.Add($"candidate {candidate.ConfidencePercent:N1}%: {candidate.Evidence}");
        if (pattern is not null) parts.Add($"pattern {pattern.ConfidencePercent:N1}%: {pattern.Evidence}");
        if (similar is not null) parts.Add($"similarity {similar.SimilarityPercent:N1}%: {similar.SharedEvidence}");
        return parts.Count == 0 ? "No reliable local recovery evidence." : string.Join("; ", parts);
    }

    private static string BuildAction(string priority, AiAssetCandidate? candidate)
    {
        if (priority == "Safe" && candidate is not null)
        {
            return "Create backup, then recover from the best ranked local candidate.";
        }

        if (priority == "Review")
        {
            return "Review the recommended origin and confirm one representative asset before applying to the group.";
        }

        return "Do not auto-recover; find/install the original route or asset package first.";
    }

    private static string BuildNextStep(string priority, string origin)
    {
        if (priority == "Safe")
        {
            return "Run guarded recovery for " + origin + " after backup validation.";
        }

        if (priority == "Review")
        {
            return "Open package " + origin + " and verify blueprint path compatibility.";
        }

        return "Search documentation, route requirements or provider package for " + origin + ".";
    }

    private static string BuildPlanInstruction(string actionType, string packageName)
    {
        if (actionType == "Guarded batch recovery")
        {
            return "Backup affected files, verify one representative asset, then apply guarded recovery for " + packageName + ".";
        }

        if (actionType == "Batch review")
        {
            return "Review candidates as a package group and promote only confirmed assets for " + packageName + ".";
        }

        return "Acquire or reinstall the original package before automatic recovery for " + packageName + ".";
    }

    private static string BuildPackageName(string provider, string product) =>
        string.IsNullOrWhiteSpace(product) ? provider : provider + " / " + product;

    private static bool EqualsIgnoreCase(string left, string right) =>
        string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static double Clamp(double value) => Math.Max(0, Math.Min(1, value));
}
