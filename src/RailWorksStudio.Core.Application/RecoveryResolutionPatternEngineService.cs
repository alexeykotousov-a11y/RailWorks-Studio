using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC25.3 Intelligent Resolution Pattern Engine.
/// Builds reusable resolution patterns from the RC25.2 learning snapshot. The engine is observational:
/// it never changes RC21-RC24 recovery decisions and only prepares ranked pattern data for future UI use.
/// </summary>
public sealed class RecoveryResolutionPatternEngineService
{
    private readonly RecoveryKnowledgeLearningService _learningService;

    public RecoveryResolutionPatternEngineService()
        : this(new RecoveryKnowledgeLearningService())
    {
    }

    public RecoveryResolutionPatternEngineService(RecoveryKnowledgeLearningService learningService)
    {
        _learningService = learningService ?? new RecoveryKnowledgeLearningService();
    }

    public ResolutionPatternEngineSnapshot BuildFromCurrentLearning()
    {
        return BuildFromLearningSnapshot(_learningService.LoadSnapshot());
    }

    public ResolutionPatternEngineSnapshot CaptureAndBuild(
        MissingAssetResolutionSummary? missingAssetResolution,
        CommercialResolutionWorkspaceSummary? commercialResolutionWorkspace,
        ResolutionValidationSummary? resolutionValidation,
        AssetResolutionCommercialFreezeSummary? commercialFreeze)
    {
        var learningSnapshot = _learningService.CaptureFromRecoveryResults(
            missingAssetResolution,
            commercialResolutionWorkspace,
            resolutionValidation,
            commercialFreeze);

        return BuildFromLearningSnapshot(learningSnapshot);
    }

    public ResolutionPatternEngineSnapshot BuildFromLearningSnapshot(RecoveryKnowledgeLearningSnapshot? learningSnapshot)
    {
        if (learningSnapshot is null)
        {
            return ResolutionPatternEngineSnapshot.Empty;
        }

        var patterns = learningSnapshot.Patterns
            .Where(x => !string.IsNullOrWhiteSpace(x.AssetIdentity) || !string.IsNullOrWhiteSpace(x.Provider) || !string.IsNullOrWhiteSpace(x.SuggestedProvider))
            .GroupBy(BuildPatternKey, StringComparer.OrdinalIgnoreCase)
            .Select(x => BuildPattern(x.Key, x.ToList()))
            .OrderByDescending(x => x.ReuseScore)
            .ThenByDescending(x => x.SuccessRate)
            .ThenByDescending(x => x.ObservationCount)
            .ToList();

        var reusable = patterns.Count(x => x.PatternStatus.Equals("Reusable", StringComparison.OrdinalIgnoreCase));
        var review = patterns.Count(x => x.PatternStatus.Equals("Needs review", StringComparison.OrdinalIgnoreCase));

        return new ResolutionPatternEngineSnapshot
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = learningSnapshot.RoutePath,
            LearningSnapshot = learningSnapshot,
            Patterns = patterns,
            PatternCount = patterns.Count,
            ReusablePatternCount = reusable,
            ReviewPatternCount = review,
            AverageReuseScore = patterns.Count == 0 ? 0 : patterns.Average(x => x.ReuseScore),
            RecommendedPatterns = patterns
                .Where(x => x.PatternStatus.Equals("Reusable", StringComparison.OrdinalIgnoreCase) || x.PatternStatus.Equals("Candidate", StringComparison.OrdinalIgnoreCase))
                .Take(25)
                .ToList()
        };
    }

    private static IntelligentResolutionPattern BuildPattern(string key, List<RecoveryKnowledgePattern> sourcePatterns)
    {
        var best = sourcePatterns
            .OrderByDescending(x => x.SuccessRate)
            .ThenByDescending(x => x.BestConfidenceScore)
            .ThenByDescending(x => x.ObservationCount)
            .FirstOrDefault() ?? new RecoveryKnowledgePattern();

        var observationCount = sourcePatterns.Sum(x => x.ObservationCount);
        var successCount = sourcePatterns.Sum(x => x.SuccessCount);
        var failureCount = sourcePatterns.Sum(x => x.FailureCount);
        var attemptCount = successCount + failureCount;
        var successRate = attemptCount == 0 ? 0 : (double)successCount / attemptCount;
        var confidenceScore = sourcePatterns.Count == 0 ? 0 : sourcePatterns.Max(x => x.BestConfidenceScore);
        var reuseScore = CalculateReuseScore(observationCount, successRate, confidenceScore, failureCount);

        return new IntelligentResolutionPattern
        {
            Id = StableId(key),
            PatternKey = key,
            ProblemSignature = BuildProblemSignature(best),
            AssetIdentity = best.AssetIdentity,
            SourceProvider = best.Provider,
            SourceProduct = best.Product,
            SourceBlueprint = best.Blueprint,
            SuggestedProvider = best.SuggestedProvider,
            SuggestedProduct = best.SuggestedProduct,
            SuggestedBlueprint = best.SuggestedBlueprint,
            SuggestedAction = best.SuggestedAction,
            ObservationCount = observationCount,
            SuccessCount = successCount,
            FailureCount = failureCount,
            SuccessRate = successRate,
            ConfidenceScore = confidenceScore,
            ReuseScore = reuseScore,
            PatternStatus = BuildPatternStatus(observationCount, successRate, confidenceScore, failureCount),
            ConfidenceTrend = PickMostFrequent(sourcePatterns.Select(x => x.ConfidenceTrend)),
            EvidenceSummary = BuildEvidenceSummary(sourcePatterns),
            SourcePatternCount = sourcePatterns.Count
        };
    }

    private static string BuildPatternKey(RecoveryKnowledgePattern pattern)
    {
        return string.Join("|", new[]
        {
            Normalize(pattern.Provider),
            Normalize(pattern.Product),
            Normalize(pattern.Blueprint),
            Normalize(pattern.SuggestedProvider),
            Normalize(pattern.SuggestedProduct),
            Normalize(pattern.SuggestedBlueprint),
            Normalize(pattern.AssetIdentity)
        }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    private static string BuildProblemSignature(RecoveryKnowledgePattern pattern)
    {
        var parts = new[]
        {
            pattern.Provider,
            pattern.Product,
            pattern.Blueprint,
            pattern.AssetIdentity
        }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();

        return parts.Count == 0 ? "Unclassified recovery problem" : string.Join(" / ", parts);
    }

    private static double CalculateReuseScore(int observationCount, double successRate, double confidenceScore, int failureCount)
    {
        var observationWeight = Math.Min(1, observationCount / 5.0);
        var penalty = Math.Min(0.35, failureCount * 0.05);
        var score = (successRate * 0.45) + (confidenceScore * 0.40) + (observationWeight * 0.15) - penalty;
        return Math.Max(0, Math.Min(1, score));
    }

    private static string BuildPatternStatus(int observationCount, double successRate, double confidenceScore, int failureCount)
    {
        if (observationCount >= 2 && successRate >= 0.80 && confidenceScore >= 0.80 && failureCount == 0) return "Reusable";
        if (successRate >= 0.60 && confidenceScore >= 0.65) return "Candidate";
        if (failureCount > 0 || confidenceScore < 0.50) return "Needs review";
        return "Observed";
    }

    private static string BuildEvidenceSummary(IReadOnlyCollection<RecoveryKnowledgePattern> patterns)
    {
        if (patterns.Count == 0) return "No learned pattern evidence available.";
        var top = patterns
            .OrderByDescending(x => x.SuccessRate)
            .ThenByDescending(x => x.BestConfidenceScore)
            .First();

        if (!string.IsNullOrWhiteSpace(top.SuggestedAction))
        {
            return top.SuggestedAction;
        }

        if (!string.IsNullOrWhiteSpace(top.SuggestedBlueprint))
        {
            return "Best learned blueprint candidate: " + top.SuggestedBlueprint;
        }

        return "Pattern built from repeated recovery knowledge observations.";
    }

    private static string PickMostFrequent(IEnumerable<string> values)
    {
        return values
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .GroupBy(x => x.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count())
            .ThenBy(x => x.Key)
            .Select(x => x.Key)
            .FirstOrDefault() ?? "Stable";
    }

    private static string Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    private static string StableId(string value)
    {
        unchecked
        {
            var hash = 17;
            foreach (var ch in value)
            {
                hash = (hash * 31) + ch;
            }

            return "rp" + Math.Abs(hash).ToString("X8");
        }
    }
}

public sealed class ResolutionPatternEngineSnapshot
{
    public static ResolutionPatternEngineSnapshot Empty { get; } = new()
    {
        LearningSnapshot = new RecoveryKnowledgeLearningSnapshot()
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public RecoveryKnowledgeLearningSnapshot LearningSnapshot { get; set; } = new();
    public List<IntelligentResolutionPattern> Patterns { get; set; } = new();
    public List<IntelligentResolutionPattern> RecommendedPatterns { get; set; } = new();
    public int PatternCount { get; set; }
    public int ReusablePatternCount { get; set; }
    public int ReviewPatternCount { get; set; }
    public double AverageReuseScore { get; set; }
    public string Summary => BuildSummary();

    private string BuildSummary()
    {
        if (PatternCount == 0)
        {
            return "RC25.3 Resolution Pattern Engine is ready and waiting for learned recovery records.";
        }

        return $"RC25.3 built {PatternCount:N0} resolution pattern(s), {ReusablePatternCount:N0} reusable pattern(s), average reuse score {AverageReuseScore:P0}.";
    }
}

public sealed class IntelligentResolutionPattern
{
    public string Id { get; set; } = string.Empty;
    public string PatternKey { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string AssetIdentity { get; set; } = string.Empty;
    public string SourceProvider { get; set; } = string.Empty;
    public string SourceProduct { get; set; } = string.Empty;
    public string SourceBlueprint { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public int ObservationCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double SuccessRate { get; set; }
    public double ConfidenceScore { get; set; }
    public double ReuseScore { get; set; }
    public string PatternStatus { get; set; } = "Observed";
    public string ConfidenceTrend { get; set; } = "Stable";
    public string EvidenceSummary { get; set; } = string.Empty;
    public int SourcePatternCount { get; set; }
    public string DisplayTitle => PatternStatus + " • " + ProblemSignature;
}
