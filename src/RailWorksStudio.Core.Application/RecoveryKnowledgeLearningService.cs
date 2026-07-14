using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC25.2 safe learning layer for Recovery Knowledge Base.
/// The service accumulates observations from RC21-RC24 result summaries and produces
/// repeatable learning patterns without changing any existing resolution algorithm.
/// </summary>
public sealed class RecoveryKnowledgeLearningService
{
    private readonly RecoveryKnowledgeBaseService _foundationService = new();
    private readonly string _storagePath;

    public RecoveryKnowledgeLearningService()
        : this(GetDefaultStoragePath())
    {
    }

    public RecoveryKnowledgeLearningService(string storagePath)
    {
        _storagePath = string.IsNullOrWhiteSpace(storagePath)
            ? GetDefaultStoragePath()
            : storagePath;
    }

    public RecoveryKnowledgeLearningSnapshot CaptureFromRecoveryResults(
        MissingAssetResolutionSummary? missingAssetResolution,
        CommercialResolutionWorkspaceSummary? commercialResolutionWorkspace,
        ResolutionValidationSummary? resolutionValidation,
        AssetResolutionCommercialFreezeSummary? commercialFreeze)
    {
        var currentKnowledge = _foundationService.BuildFromRecoveryResults(
            missingAssetResolution,
            commercialResolutionWorkspace,
            resolutionValidation,
            commercialFreeze);

        var store = LoadStore();
        MergeCurrentKnowledge(store, currentKnowledge);
        SaveStore(store);

        return BuildSnapshot(currentKnowledge, store);
    }

    public RecoveryKnowledgeLearningSnapshot LoadSnapshot()
    {
        var store = LoadStore();
        return BuildSnapshot(RecoveryKnowledgeBase.Empty, store);
    }

    public void Reset()
    {
        if (File.Exists(_storagePath))
        {
            File.Delete(_storagePath);
        }
    }

    private static void MergeCurrentKnowledge(RecoveryKnowledgeLearningStore store, RecoveryKnowledgeBase currentKnowledge)
    {
        store.LastUpdatedUtc = DateTime.UtcNow;
        store.RoutePath = FirstNonEmpty(currentKnowledge.RoutePath, store.RoutePath);
        store.TotalCaptureCount++;

        var resolutionsByProblemId = currentKnowledge.Resolutions
            .GroupBy(x => x.ProblemId)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var problem in currentKnowledge.Problems)
        {
            var key = BuildProblemKey(problem);
            var profile = store.Profiles.FirstOrDefault(x => x.ProblemKey.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (profile is null)
            {
                profile = new RecoveryKnowledgeLearningProfile
                {
                    ProblemKey = key,
                    ProblemType = problem.ProblemType,
                    AssetIdentity = problem.AssetIdentity,
                    Provider = problem.Provider,
                    Product = problem.Product,
                    Blueprint = problem.Blueprint,
                    FirstSeenUtc = DateTime.UtcNow
                };
                store.Profiles.Add(profile);
            }

            profile.LastSeenUtc = DateTime.UtcNow;
            profile.ObservationCount++;
            profile.LastPriority = problem.Priority;
            profile.LastStatus = problem.Status;
            profile.SourceFiles.AddUnique(problem.SourceFile);

            if (!resolutionsByProblemId.TryGetValue(problem.Id, out var resolutions))
            {
                profile.UnresolvedCount++;
                profile.Signals.Add(RecoveryKnowledgeLearningSignal.Unresolved(problem.AssetIdentity, "No resolution was attached to the captured problem."));
                continue;
            }

            foreach (var resolution in resolutions)
            {
                profile.ResolutionAttemptCount++;
                profile.BestConfidenceScore = Math.Max(profile.BestConfidenceScore, resolution.Confidence.Score);
                profile.LastConfidenceLabel = resolution.Confidence.Label;
                profile.LastResolutionType = resolution.ResolutionType;
                profile.LastSuggestedProvider = resolution.SuggestedProvider;
                profile.LastSuggestedProduct = resolution.SuggestedProduct;
                profile.LastSuggestedBlueprint = resolution.SuggestedBlueprint;
                profile.LastAction = resolution.Action;
                profile.Evidence.AddUnique(resolution.Evidence);

                if (resolution.IsSuccessful)
                {
                    profile.SuccessCount++;
                    profile.Signals.Add(RecoveryKnowledgeLearningSignal.Success(problem.AssetIdentity, resolution.Action, resolution.Confidence.Score));
                }
                else
                {
                    profile.FailureCount++;
                    profile.Signals.Add(RecoveryKnowledgeLearningSignal.Warning(problem.AssetIdentity, resolution.Evidence, resolution.Confidence.Score));
                }
            }
        }

        foreach (var profile in store.Profiles)
        {
            profile.ConfidenceTrend = BuildConfidenceTrend(profile);
            profile.LearnedStatus = BuildLearnedStatus(profile);
        }
    }

    private static RecoveryKnowledgeLearningSnapshot BuildSnapshot(RecoveryKnowledgeBase currentKnowledge, RecoveryKnowledgeLearningStore store)
    {
        var patterns = store.Profiles
            .OrderByDescending(x => x.SuccessRate)
            .ThenByDescending(x => x.BestConfidenceScore)
            .ThenByDescending(x => x.ObservationCount)
            .Select(x => RecoveryKnowledgePattern.FromProfile(x))
            .ToList();

        return new RecoveryKnowledgeLearningSnapshot
        {
            GeneratedAtUtc = DateTime.UtcNow,
            CurrentKnowledgeBase = currentKnowledge,
            RoutePath = FirstNonEmpty(currentKnowledge.RoutePath, store.RoutePath),
            TotalCaptureCount = store.TotalCaptureCount,
            LearnedProblemCount = store.Profiles.Count,
            LearnedResolutionAttemptCount = store.Profiles.Sum(x => x.ResolutionAttemptCount),
            LearnedSuccessCount = store.Profiles.Sum(x => x.SuccessCount),
            LearnedFailureCount = store.Profiles.Sum(x => x.FailureCount),
            AverageLearnedConfidence = store.Profiles.Count == 0 ? 0 : store.Profiles.Average(x => x.BestConfidenceScore),
            Patterns = patterns,
            Signals = store.Profiles
                .SelectMany(x => x.Signals)
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(100)
                .ToList()
        };
    }

    private RecoveryKnowledgeLearningStore LoadStore()
    {
        if (!File.Exists(_storagePath))
        {
            return new RecoveryKnowledgeLearningStore();
        }

        try
        {
            var json = File.ReadAllText(_storagePath);
            return JsonSerializer.Deserialize<RecoveryKnowledgeLearningStore>(json) ?? new RecoveryKnowledgeLearningStore();
        }
        catch
        {
            return new RecoveryKnowledgeLearningStore();
        }
    }

    private void SaveStore(RecoveryKnowledgeLearningStore store)
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_storagePath, JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string BuildProblemKey(RecoveryKnowledgeProblem problem)
    {
        return string.Join("|", new[]
        {
            problem.ProblemType,
            problem.Provider,
            problem.Product,
            problem.Blueprint,
            problem.AssetIdentity
        }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()));
    }

    private static string BuildConfidenceTrend(RecoveryKnowledgeLearningProfile profile)
    {
        if (profile.BestConfidenceScore >= 0.85 && profile.SuccessCount > profile.FailureCount) return "Improving";
        if (profile.FailureCount > profile.SuccessCount) return "Needs review";
        if (profile.ResolutionAttemptCount == 0) return "No resolution data";
        return "Stable";
    }

    private static string BuildLearnedStatus(RecoveryKnowledgeLearningProfile profile)
    {
        if (profile.SuccessCount >= 2 && profile.BestConfidenceScore >= 0.85) return "Reusable fix candidate";
        if (profile.SuccessCount > 0 && profile.BestConfidenceScore >= 0.65) return "Probable learned fix";
        if (profile.FailureCount > 0 || profile.UnresolvedCount > 0) return "Learning required";
        return "Observed";
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        return string.Empty;
    }

    private static string GetDefaultStoragePath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "RecoveryKnowledgeLearning_RC25_2.json");
    }
}

public sealed class RecoveryKnowledgeLearningStore
{
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int TotalCaptureCount { get; set; }
    public List<RecoveryKnowledgeLearningProfile> Profiles { get; set; } = new();
}

public sealed class RecoveryKnowledgeLearningProfile
{
    public string ProblemKey { get; set; } = string.Empty;
    public string ProblemType { get; set; } = string.Empty;
    public string AssetIdentity { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public DateTime FirstSeenUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    public int ObservationCount { get; set; }
    public int ResolutionAttemptCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public int UnresolvedCount { get; set; }
    public double BestConfidenceScore { get; set; }
    public string LastConfidenceLabel { get; set; } = "Unknown";
    public string LastResolutionType { get; set; } = string.Empty;
    public string LastSuggestedProvider { get; set; } = string.Empty;
    public string LastSuggestedProduct { get; set; } = string.Empty;
    public string LastSuggestedBlueprint { get; set; } = string.Empty;
    public string LastAction { get; set; } = string.Empty;
    public string LastPriority { get; set; } = string.Empty;
    public string LastStatus { get; set; } = string.Empty;
    public string LearnedStatus { get; set; } = "Observed";
    public string ConfidenceTrend { get; set; } = "Stable";
    public List<string> SourceFiles { get; set; } = new();
    public List<string> Evidence { get; set; } = new();
    public List<RecoveryKnowledgeLearningSignal> Signals { get; set; } = new();
    public double SuccessRate => ResolutionAttemptCount == 0 ? 0 : (double)SuccessCount / ResolutionAttemptCount;
}

public sealed class RecoveryKnowledgeLearningSignal
{
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
    public string SignalType { get; set; } = string.Empty;
    public string AssetIdentity { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }
    public string DisplayTitle => SignalType + " • " + AssetIdentity;

    public static RecoveryKnowledgeLearningSignal Success(string assetIdentity, string action, double confidenceScore)
    {
        return new RecoveryKnowledgeLearningSignal
        {
            SignalType = "Success",
            AssetIdentity = assetIdentity,
            Detail = string.IsNullOrWhiteSpace(action) ? "Resolution succeeded." : action,
            ConfidenceScore = confidenceScore
        };
    }

    public static RecoveryKnowledgeLearningSignal Warning(string assetIdentity, string evidence, double confidenceScore)
    {
        return new RecoveryKnowledgeLearningSignal
        {
            SignalType = "Warning",
            AssetIdentity = assetIdentity,
            Detail = string.IsNullOrWhiteSpace(evidence) ? "Resolution requires operator review." : evidence,
            ConfidenceScore = confidenceScore
        };
    }

    public static RecoveryKnowledgeLearningSignal Unresolved(string assetIdentity, string detail)
    {
        return new RecoveryKnowledgeLearningSignal
        {
            SignalType = "Unresolved",
            AssetIdentity = assetIdentity,
            Detail = detail,
            ConfidenceScore = 0
        };
    }
}

public sealed class RecoveryKnowledgePattern
{
    public string AssetIdentity { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string LearnedStatus { get; set; } = string.Empty;
    public string ConfidenceTrend { get; set; } = string.Empty;
    public double BestConfidenceScore { get; set; }
    public double SuccessRate { get; set; }
    public int ObservationCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public string DisplayTitle => LearnedStatus + " • " + AssetIdentity;

    public static RecoveryKnowledgePattern FromProfile(RecoveryKnowledgeLearningProfile profile)
    {
        return new RecoveryKnowledgePattern
        {
            AssetIdentity = profile.AssetIdentity,
            Provider = profile.Provider,
            Product = profile.Product,
            Blueprint = profile.Blueprint,
            LearnedStatus = profile.LearnedStatus,
            ConfidenceTrend = profile.ConfidenceTrend,
            BestConfidenceScore = profile.BestConfidenceScore,
            SuccessRate = profile.SuccessRate,
            ObservationCount = profile.ObservationCount,
            SuccessCount = profile.SuccessCount,
            FailureCount = profile.FailureCount,
            SuggestedProvider = profile.LastSuggestedProvider,
            SuggestedProduct = profile.LastSuggestedProduct,
            SuggestedBlueprint = profile.LastSuggestedBlueprint,
            SuggestedAction = profile.LastAction
        };
    }
}

public sealed class RecoveryKnowledgeLearningSnapshot
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public RecoveryKnowledgeBase CurrentKnowledgeBase { get; set; } = RecoveryKnowledgeBase.Empty;
    public string RoutePath { get; set; } = string.Empty;
    public int TotalCaptureCount { get; set; }
    public int LearnedProblemCount { get; set; }
    public int LearnedResolutionAttemptCount { get; set; }
    public int LearnedSuccessCount { get; set; }
    public int LearnedFailureCount { get; set; }
    public double AverageLearnedConfidence { get; set; }
    public List<RecoveryKnowledgePattern> Patterns { get; set; } = new();
    public List<RecoveryKnowledgeLearningSignal> Signals { get; set; } = new();
    public string Summary => BuildSummary();

    private string BuildSummary()
    {
        if (LearnedProblemCount == 0)
        {
            return "RC25.2 Learning layer is ready and waiting for recovery knowledge captures.";
        }

        return $"RC25.2 learned {LearnedProblemCount:N0} problem pattern(s), {LearnedSuccessCount:N0} successful resolution signal(s), average learned confidence {AverageLearnedConfidence:P0}.";
    }
}

internal static class RecoveryKnowledgeCollectionExtensions
{
    public static void AddUnique(this List<string> values, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var trimmed = value.Trim();
        if (!values.Any(x => x.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            values.Add(trimmed);
        }
    }
}
