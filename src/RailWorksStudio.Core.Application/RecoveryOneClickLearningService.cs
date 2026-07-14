using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC25.10 One Click Learning layer.
/// Connects prepared One Click Recovery operations with adaptive confidence and operator feedback.
/// The service is observational and learning-only: it does not execute file changes and does not alter RC21-RC24 algorithms.
/// </summary>
public sealed class RecoveryOneClickLearningService
{
    private readonly string _storagePath;

    public RecoveryOneClickLearningService()
        : this(GetDefaultStoragePath())
    {
    }

    public RecoveryOneClickLearningService(string storagePath)
    {
        _storagePath = string.IsNullOrWhiteSpace(storagePath) ? GetDefaultStoragePath() : storagePath;
    }

    public OneClickLearningSnapshot BuildSnapshot(
        OneClickRecoveryPreparationSummary? preparation,
        RecommendationFeedbackSnapshot? feedback,
        AdaptiveConfidenceSnapshot? adaptiveConfidence)
    {
        var store = LoadStore();
        var generatedAtUtc = DateTime.UtcNow;
        var operations = CollectPreparedOperations(preparation);
        var feedbackItems = feedback?.Items ?? new List<RecommendationFeedbackItem>();
        var confidenceRecords = adaptiveConfidence?.Records ?? new List<AdaptiveConfidenceRecord>();

        var items = operations
            .Select(x => BuildLearningItem(x, store, feedbackItems, confidenceRecords))
            .OrderByDescending(x => x.LearningScore)
            .ThenBy(x => x.OperationKind, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.ProblemSignature, StringComparer.OrdinalIgnoreCase)
            .ToList();

        store.LastUpdatedUtc = generatedAtUtc;
        store.RoutePath = FirstNonEmpty(preparation?.RoutePath, store.RoutePath);
        SaveStore(store);

        return BuildSnapshotFromStore(store, items, generatedAtUtc, preparation?.RoutePath ?? string.Empty);
    }

    public OneClickLearningSnapshot RegisterSuccessfulOutcome(OneClickLearningOutcomeRequest request)
    {
        request.OutcomeType = "Succeeded";
        return RegisterOutcome(request);
    }

    public OneClickLearningSnapshot RegisterFailedOutcome(OneClickLearningOutcomeRequest request)
    {
        request.OutcomeType = "Failed";
        return RegisterOutcome(request);
    }

    public OneClickLearningSnapshot RegisterSkippedOutcome(OneClickLearningOutcomeRequest request)
    {
        request.OutcomeType = "Skipped";
        return RegisterOutcome(request);
    }

    public OneClickLearningSnapshot RegisterManualReviewOutcome(OneClickLearningOutcomeRequest request)
    {
        request.OutcomeType = "ManualReview";
        return RegisterOutcome(request);
    }

    public OneClickLearningSnapshot RegisterOutcome(OneClickLearningOutcomeRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var store = LoadStore();
        var normalizedOperationId = string.IsNullOrWhiteSpace(request.OperationId)
            ? StableId(request.OperationKind + "|" + request.ProblemSignature + "|" + request.SuggestedAction)
            : request.OperationId.Trim();

        var state = store.OperationStates.FirstOrDefault(x => x.OperationId.Equals(normalizedOperationId, StringComparison.OrdinalIgnoreCase));
        if (state is null)
        {
            state = new OneClickLearningState
            {
                OperationId = normalizedOperationId,
                OperationKind = request.OperationKind ?? string.Empty,
                ProblemSignature = request.ProblemSignature ?? string.Empty,
                SuggestedAction = request.SuggestedAction ?? string.Empty,
                FirstSeenUtc = DateTime.UtcNow
            };
            store.OperationStates.Add(state);
        }

        var outcomeType = NormalizeOutcomeType(request.OutcomeType);
        state.OperationKind = FirstNonEmpty(request.OperationKind, state.OperationKind);
        state.ProblemSignature = FirstNonEmpty(request.ProblemSignature, state.ProblemSignature);
        state.SuggestedAction = FirstNonEmpty(request.SuggestedAction, state.SuggestedAction);
        state.LastOutcomeUtc = DateTime.UtcNow;
        state.LastOutcomeType = outcomeType;
        state.LastOperatorNote = request.OperatorNote ?? string.Empty;
        state.TotalOutcomeCount++;

        if (IsSuccess(outcomeType)) state.SuccessCount++;
        if (IsFailure(outcomeType)) state.FailureCount++;
        if (IsSkipped(outcomeType)) state.SkippedCount++;
        if (IsManualReview(outcomeType)) state.ManualReviewCount++;

        state.SuccessRate = CalculateRate(state.SuccessCount, state.SuccessCount + state.FailureCount);
        state.OneClickTrustScore = CalculateTrustScore(state.SuccessCount, state.FailureCount, state.SkippedCount, state.ManualReviewCount);
        state.LearningStatus = BuildStateStatus(state);

        store.Events.Add(new OneClickLearningOutcomeEvent
        {
            EventId = StableId(normalizedOperationId + "|" + outcomeType + "|" + DateTime.UtcNow.Ticks.ToString()),
            OperationId = normalizedOperationId,
            OperationKind = state.OperationKind,
            ProblemSignature = state.ProblemSignature,
            SuggestedAction = state.SuggestedAction,
            OutcomeType = outcomeType,
            OperatorNote = request.OperatorNote ?? string.Empty,
            Source = FirstNonEmpty(request.Source, "OneClickRecovery"),
            CapturedAtUtc = DateTime.UtcNow,
            ConfidenceAtOutcome = request.ConfidenceAtOutcome,
            FeedbackAdjustedScoreAtOutcome = request.FeedbackAdjustedScoreAtOutcome
        });

        if (store.Events.Count > 750)
        {
            store.Events = store.Events
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(750)
                .OrderBy(x => x.CapturedAtUtc)
                .ToList();
        }

        store.LastUpdatedUtc = DateTime.UtcNow;
        SaveStore(store);
        return LoadSnapshot();
    }

    public OneClickLearningSnapshot LoadSnapshot()
    {
        var store = LoadStore();
        var items = store.OperationStates
            .Select(OneClickLearningItem.FromState)
            .OrderByDescending(x => x.LearningScore)
            .ThenBy(x => x.OperationKind, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return BuildSnapshotFromStore(store, items, store.LastUpdatedUtc, store.RoutePath);
    }

    public void Reset()
    {
        if (File.Exists(_storagePath))
        {
            File.Delete(_storagePath);
        }
    }

    private static List<OneClickPreparedLearningOperation> CollectPreparedOperations(OneClickRecoveryPreparationSummary? preparation)
    {
        if (preparation is null || preparation == OneClickRecoveryPreparationSummary.Empty)
        {
            return new List<OneClickPreparedLearningOperation>();
        }

        var operations = new List<OneClickPreparedLearningOperation>();

        foreach (var operation in preparation.BlueprintOperations)
        {
            operations.Add(OneClickPreparedLearningOperation.FromOperation(operation));
        }

        foreach (var operation in preparation.RollingStockOperations)
        {
            operations.Add(OneClickPreparedLearningOperation.FromOperation(operation));
        }

        foreach (var batch in preparation.PackageBatches)
        {
            operations.Add(OneClickPreparedLearningOperation.FromPackageBatch(batch));
        }

        return operations;
    }

    private static OneClickLearningItem BuildLearningItem(
        OneClickPreparedLearningOperation operation,
        OneClickLearningStore store,
        IReadOnlyCollection<RecommendationFeedbackItem> feedbackItems,
        IReadOnlyCollection<AdaptiveConfidenceRecord> confidenceRecords)
    {
        var state = store.OperationStates.FirstOrDefault(x => x.OperationId.Equals(operation.OperationId, StringComparison.OrdinalIgnoreCase));
        var feedback = FindFeedback(operation, feedbackItems);
        var confidence = FindConfidence(operation, confidenceRecords);

        var adaptiveConfidence = confidence?.CalibratedConfidence ?? operation.BaseConfidence;
        var feedbackAdjustedScore = feedback?.FeedbackAdjustedScore ?? operation.BaseConfidence;
        var outcomeTrust = state?.OneClickTrustScore ?? 0.50;
        var safetyScore = BuildSafetyScore(operation);
        var learningScore = Clamp01((adaptiveConfidence * 0.35) + (feedbackAdjustedScore * 0.25) + (outcomeTrust * 0.25) + (safetyScore * 0.15));

        return new OneClickLearningItem
        {
            OperationId = operation.OperationId,
            OperationKind = operation.OperationKind,
            ProblemSignature = operation.ProblemSignature,
            SuggestedAction = operation.SuggestedAction,
            ExecutionMode = operation.ExecutionMode,
            SafetyStatus = operation.SafetyStatus,
            MatchScore = operation.MatchScore,
            AdaptiveConfidence = adaptiveConfidence,
            FeedbackAdjustedScore = feedbackAdjustedScore,
            OutcomeSuccessRate = state?.SuccessRate ?? 0,
            TotalOutcomeCount = state?.TotalOutcomeCount ?? 0,
            SuccessCount = state?.SuccessCount ?? 0,
            FailureCount = state?.FailureCount ?? 0,
            LearningScore = learningScore,
            LearningStatus = BuildItemStatus(operation, learningScore, state, feedback, confidence),
            LastOutcomeStatus = state?.LastOutcomeType ?? "No outcome yet",
            LastOperatorNote = state?.LastOperatorNote ?? string.Empty,
            RecommendationId = feedback?.RecommendationId ?? string.Empty,
            ConfidenceRecordId = confidence?.PatternId ?? string.Empty
        };
    }

    private static RecommendationFeedbackItem? FindFeedback(OneClickPreparedLearningOperation operation, IReadOnlyCollection<RecommendationFeedbackItem> feedbackItems)
    {
        return feedbackItems
            .OrderByDescending(x => CalculateTextMatch(operation.ProblemSignature, x.ProblemSignature) + CalculateTextMatch(operation.SuggestedAction, x.RecommendedAction))
            .FirstOrDefault(x => CalculateTextMatch(operation.ProblemSignature, x.ProblemSignature) >= 0.35
                || CalculateTextMatch(operation.SuggestedAction, x.RecommendedAction) >= 0.35);
    }

    private static AdaptiveConfidenceRecord? FindConfidence(OneClickPreparedLearningOperation operation, IReadOnlyCollection<AdaptiveConfidenceRecord> confidenceRecords)
    {
        return confidenceRecords
            .OrderByDescending(x => CalculateTextMatch(operation.ProblemSignature, x.ProblemSignature))
            .ThenByDescending(x => x.CalibratedConfidence)
            .FirstOrDefault(x => CalculateTextMatch(operation.ProblemSignature, x.ProblemSignature) >= 0.35);
    }

    private static OneClickLearningSnapshot BuildSnapshotFromStore(
        OneClickLearningStore store,
        List<OneClickLearningItem> items,
        DateTime generatedAtUtc,
        string routePath)
    {
        var successCount = store.Events.Count(x => IsSuccess(x.OutcomeType));
        var failureCount = store.Events.Count(x => IsFailure(x.OutcomeType));
        var skippedCount = store.Events.Count(x => IsSkipped(x.OutcomeType));
        var manualReviewCount = store.Events.Count(x => IsManualReview(x.OutcomeType));
        var trustedCount = items.Count(x => x.LearningStatus.Equals("Trusted for One Click", StringComparison.OrdinalIgnoreCase));
        var reviewCount = items.Count(x => x.LearningStatus.Contains("review", StringComparison.OrdinalIgnoreCase));
        var averageScore = items.Count == 0 ? 0 : items.Average(x => x.LearningScore);

        var snapshot = new OneClickLearningSnapshot
        {
            GeneratedAtUtc = generatedAtUtc,
            RoutePath = FirstNonEmpty(routePath, store.RoutePath),
            PreparedOperationCount = items.Count,
            TrustedLearningCandidateCount = trustedCount,
            ReviewLearningCandidateCount = reviewCount,
            OutcomeEventCount = store.Events.Count,
            SuccessOutcomeCount = successCount,
            FailureOutcomeCount = failureCount,
            SkippedOutcomeCount = skippedCount,
            ManualReviewOutcomeCount = manualReviewCount,
            AverageLearningScore = averageScore,
            FeedbackLinkedCount = items.Count(x => !string.IsNullOrWhiteSpace(x.RecommendationId)),
            ConfidenceLinkedCount = items.Count(x => !string.IsNullOrWhiteSpace(x.ConfidenceRecordId)),
            Items = items,
            RecentOutcomes = store.Events
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(75)
                .ToList()
        };

        snapshot.CompleteStatus();
        return snapshot;
    }

    private OneClickLearningStore LoadStore()
    {
        if (!File.Exists(_storagePath))
        {
            return new OneClickLearningStore();
        }

        try
        {
            var json = File.ReadAllText(_storagePath);
            return JsonSerializer.Deserialize<OneClickLearningStore>(json) ?? new OneClickLearningStore();
        }
        catch
        {
            return new OneClickLearningStore();
        }
    }

    private void SaveStore(OneClickLearningStore store)
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_storagePath, JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static double CalculateTextMatch(string left, string right)
    {
        var l = Tokenize(left);
        var r = Tokenize(right);
        if (l.Count == 0 || r.Count == 0) return 0;
        var intersection = l.Intersect(r, StringComparer.OrdinalIgnoreCase).Count();
        var union = l.Union(r, StringComparer.OrdinalIgnoreCase).Count();
        return union == 0 ? 0 : intersection / (double)union;
    }

    private static HashSet<string> Tokenize(string value)
    {
        return value
            .Split(new[] { ' ', '/', '\\', '|', '-', '_', '.', ':', ';', '(', ')', '[', ']' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Length >= 2)
            .Select(x => x.Trim().ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static double BuildSafetyScore(OneClickPreparedLearningOperation operation)
    {
        if (operation.ExecutionMode.Equals("Automatic", StringComparison.OrdinalIgnoreCase)
            && operation.SafetyStatus.Equals("Safe", StringComparison.OrdinalIgnoreCase)) return 1.0;
        if (operation.SafetyStatus.Equals("Safe", StringComparison.OrdinalIgnoreCase)) return 0.80;
        if (operation.ExecutionMode.Equals("Manual review", StringComparison.OrdinalIgnoreCase)) return 0.55;
        if (operation.SafetyStatus.Equals("Unsafe", StringComparison.OrdinalIgnoreCase)) return 0.05;
        return 0.25;
    }

    private static string BuildItemStatus(
        OneClickPreparedLearningOperation operation,
        double learningScore,
        OneClickLearningState? state,
        RecommendationFeedbackItem? feedback,
        AdaptiveConfidenceRecord? confidence)
    {
        if (operation.ExecutionMode.Equals("Blocked", StringComparison.OrdinalIgnoreCase)
            || operation.SafetyStatus.Equals("Unsafe", StringComparison.OrdinalIgnoreCase))
        {
            return "Blocked from learning";
        }

        if (state is not null && state.FailureCount > state.SuccessCount && state.FailureCount > 0)
        {
            return "Outcome review required";
        }

        if (feedback is not null && feedback.RejectionRate >= 0.50)
        {
            return "Feedback review required";
        }

        if (confidence is not null && confidence.Status.Equals("Trusted", StringComparison.OrdinalIgnoreCase) && learningScore >= 0.78)
        {
            return "Trusted for One Click";
        }

        if (learningScore >= 0.72 && (state?.SuccessCount ?? 0) > 0)
        {
            return "Trusted for One Click";
        }

        if (learningScore >= 0.55)
        {
            return "Candidate for guided learning";
        }

        return "Learning evidence required";
    }

    private static string BuildStateStatus(OneClickLearningState state)
    {
        if (state.FailureCount > state.SuccessCount && state.FailureCount > 0) return "Outcome review required";
        if (state.SuccessCount >= 2 && state.SuccessRate >= 0.80) return "Trusted outcome pattern";
        if (state.SuccessCount > 0) return "Positive learning signal";
        if (state.ManualReviewCount > 0) return "Manual review learning signal";
        return "Observed";
    }

    private static double CalculateTrustScore(int successCount, int failureCount, int skippedCount, int manualReviewCount)
    {
        var total = successCount + failureCount + skippedCount + manualReviewCount;
        if (total == 0) return 0.50;
        var score = (successCount * 1.0) + (manualReviewCount * 0.45) + (skippedCount * 0.20) - (failureCount * 0.85);
        return Clamp01(score / Math.Max(1, total));
    }

    private static double CalculateRate(int numerator, int denominator)
    {
        return denominator <= 0 ? 0 : numerator / (double)denominator;
    }

    private static bool IsSuccess(string value) => value.Equals("Succeeded", StringComparison.OrdinalIgnoreCase) || value.Equals("Applied", StringComparison.OrdinalIgnoreCase);
    private static bool IsFailure(string value) => value.Equals("Failed", StringComparison.OrdinalIgnoreCase) || value.Equals("Rejected", StringComparison.OrdinalIgnoreCase);
    private static bool IsSkipped(string value) => value.Equals("Skipped", StringComparison.OrdinalIgnoreCase) || value.Equals("Ignored", StringComparison.OrdinalIgnoreCase);
    private static bool IsManualReview(string value) => value.Equals("ManualReview", StringComparison.OrdinalIgnoreCase) || value.Equals("Manual review", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeOutcomeType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Observed";
        var normalized = value.Trim();
        if (normalized.Equals("Success", StringComparison.OrdinalIgnoreCase)) return "Succeeded";
        if (normalized.Equals("Failure", StringComparison.OrdinalIgnoreCase)) return "Failed";
        if (normalized.Equals("Manual review", StringComparison.OrdinalIgnoreCase)) return "ManualReview";
        return normalized;
    }

    private static double Clamp01(double value) => Math.Max(0, Math.Min(1, value));

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        return string.Empty;
    }

    private static string StableId(string value)
    {
        unchecked
        {
            var hash = 23;
            foreach (var ch in value ?? string.Empty)
            {
                hash = (hash * 31) + ch;
            }

            return "ocl" + Math.Abs(hash).ToString("X8");
        }
    }

    private static string GetDefaultStoragePath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "RecoveryOneClickLearning_RC25_10.json");
    }

    private sealed class OneClickPreparedLearningOperation
    {
        public string OperationId { get; set; } = string.Empty;
        public string OperationKind { get; set; } = string.Empty;
        public string ProblemSignature { get; set; } = string.Empty;
        public string SuggestedAction { get; set; } = string.Empty;
        public string ExecutionMode { get; set; } = string.Empty;
        public string SafetyStatus { get; set; } = string.Empty;
        public double MatchScore { get; set; }
        public double BaseConfidence { get; set; }

        public static OneClickPreparedLearningOperation FromOperation(OneClickRecoveryOperation operation)
        {
            var signature = string.Join(" / ", new[]
            {
                operation.MissingProvider,
                operation.MissingProduct,
                operation.MissingBlueprint
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

            var action = FirstNonEmpty(operation.DryRunAction, operation.OperatorAction, operation.SuggestedDisplay);
            return new OneClickPreparedLearningOperation
            {
                OperationId = StableId(operation.OperationKind + "|" + signature + "|" + action),
                OperationKind = operation.OperationKind,
                ProblemSignature = string.IsNullOrWhiteSpace(signature) ? operation.MissingDisplay : signature,
                SuggestedAction = action,
                ExecutionMode = operation.ExecutionMode,
                SafetyStatus = operation.SafetyStatus,
                MatchScore = operation.MatchScore,
                BaseConfidence = Clamp01(operation.MatchScore / 100.0)
            };
        }

        public static OneClickPreparedLearningOperation FromPackageBatch(OneClickRecoveryPackageBatch batch)
        {
            var signature = string.Join(" / ", new[]
            {
                batch.MissingProvider,
                batch.MissingProduct
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

            var action = "Resolve package provider: " + batch.MissingPackageName + " -> " + batch.SuggestedPackageName;
            return new OneClickPreparedLearningOperation
            {
                OperationId = StableId("ProviderPackage|" + signature + "|" + action),
                OperationKind = "ProviderPackage",
                ProblemSignature = signature,
                SuggestedAction = action,
                ExecutionMode = batch.ExecutionMode,
                SafetyStatus = batch.SafetyStatus,
                MatchScore = batch.ProviderProductMatchScore,
                BaseConfidence = Clamp01(batch.ProviderProductMatchScore / 100.0)
            };
        }
    }
}

public sealed class OneClickLearningSnapshot
{
    public static OneClickLearningSnapshot Empty { get; } = new()
    {
        Status = "Waiting",
        Summary = "RC25.10 One Click Learning is ready and waiting for prepared recovery operations."
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int PreparedOperationCount { get; set; }
    public int TrustedLearningCandidateCount { get; set; }
    public int ReviewLearningCandidateCount { get; set; }
    public int OutcomeEventCount { get; set; }
    public int SuccessOutcomeCount { get; set; }
    public int FailureOutcomeCount { get; set; }
    public int SkippedOutcomeCount { get; set; }
    public int ManualReviewOutcomeCount { get; set; }
    public int FeedbackLinkedCount { get; set; }
    public int ConfidenceLinkedCount { get; set; }
    public double AverageLearningScore { get; set; }
    public string Status { get; set; } = "Waiting";
    public string Summary { get; set; } = string.Empty;
    public List<OneClickLearningItem> Items { get; set; } = new();
    public List<OneClickLearningOutcomeEvent> RecentOutcomes { get; set; } = new();

    public void CompleteStatus()
    {
        if (PreparedOperationCount == 0)
        {
            Status = "Waiting";
            Summary = "RC25.10 One Click Learning is ready and waiting for prepared recovery operations.";
            return;
        }

        if (FailureOutcomeCount > SuccessOutcomeCount && FailureOutcomeCount > 0)
        {
            Status = "Outcome review required";
        }
        else if (TrustedLearningCandidateCount > 0 && AverageLearningScore >= 0.70)
        {
            Status = "One Click learning operational";
        }
        else if (ReviewLearningCandidateCount > 0)
        {
            Status = "Guided learning review";
        }
        else
        {
            Status = "Learning evidence required";
        }

        Summary = $"RC25.10 evaluated {PreparedOperationCount:N0} prepared One Click operation(s), trusted {TrustedLearningCandidateCount:N0}, feedback-linked {FeedbackLinkedCount:N0}, confidence-linked {ConfidenceLinkedCount:N0}, outcomes {OutcomeEventCount:N0}.";
    }
}

public sealed class OneClickLearningItem
{
    public string OperationId { get; set; } = string.Empty;
    public string OperationKind { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public string ExecutionMode { get; set; } = string.Empty;
    public string SafetyStatus { get; set; } = string.Empty;
    public double MatchScore { get; set; }
    public double AdaptiveConfidence { get; set; }
    public double FeedbackAdjustedScore { get; set; }
    public double OutcomeSuccessRate { get; set; }
    public int TotalOutcomeCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double LearningScore { get; set; }
    public string LearningStatus { get; set; } = "Observed";
    public string LastOutcomeStatus { get; set; } = string.Empty;
    public string LastOperatorNote { get; set; } = string.Empty;
    public string RecommendationId { get; set; } = string.Empty;
    public string ConfidenceRecordId { get; set; } = string.Empty;
    public string DisplayTitle => LearningStatus + " • " + OperationKind;

    public static OneClickLearningItem FromState(OneClickLearningState state)
    {
        return new OneClickLearningItem
        {
            OperationId = state.OperationId,
            OperationKind = state.OperationKind,
            ProblemSignature = state.ProblemSignature,
            SuggestedAction = state.SuggestedAction,
            OutcomeSuccessRate = state.SuccessRate,
            TotalOutcomeCount = state.TotalOutcomeCount,
            SuccessCount = state.SuccessCount,
            FailureCount = state.FailureCount,
            LearningScore = state.OneClickTrustScore,
            LearningStatus = state.LearningStatus,
            LastOutcomeStatus = state.LastOutcomeType,
            LastOperatorNote = state.LastOperatorNote
        };
    }
}

public sealed class OneClickLearningOutcomeRequest
{
    public string OperationId { get; set; } = string.Empty;
    public string OperationKind { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public string OutcomeType { get; set; } = "Observed";
    public string OperatorNote { get; set; } = string.Empty;
    public string Source { get; set; } = "OneClickRecovery";
    public double ConfidenceAtOutcome { get; set; }
    public double FeedbackAdjustedScoreAtOutcome { get; set; }

    public static OneClickLearningOutcomeRequest FromItem(OneClickLearningItem item, string outcomeType, string? operatorNote = null)
    {
        return new OneClickLearningOutcomeRequest
        {
            OperationId = item.OperationId,
            OperationKind = item.OperationKind,
            ProblemSignature = item.ProblemSignature,
            SuggestedAction = item.SuggestedAction,
            OutcomeType = outcomeType,
            OperatorNote = operatorNote ?? string.Empty,
            ConfidenceAtOutcome = item.AdaptiveConfidence,
            FeedbackAdjustedScoreAtOutcome = item.FeedbackAdjustedScore
        };
    }
}

public sealed class OneClickLearningOutcomeEvent
{
    public string EventId { get; set; } = string.Empty;
    public string OperationId { get; set; } = string.Empty;
    public string OperationKind { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public string OutcomeType { get; set; } = string.Empty;
    public string OperatorNote { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
    public double ConfidenceAtOutcome { get; set; }
    public double FeedbackAdjustedScoreAtOutcome { get; set; }
    public string DisplayTitle => OutcomeType + " • " + OperationKind;
}

public sealed class OneClickLearningState
{
    public string OperationId { get; set; } = string.Empty;
    public string OperationKind { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public DateTime FirstSeenUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastOutcomeUtc { get; set; } = DateTime.UtcNow;
    public string LastOutcomeType { get; set; } = string.Empty;
    public string LastOperatorNote { get; set; } = string.Empty;
    public int TotalOutcomeCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public int SkippedCount { get; set; }
    public int ManualReviewCount { get; set; }
    public double SuccessRate { get; set; }
    public double OneClickTrustScore { get; set; }
    public string LearningStatus { get; set; } = "Observed";
}

public sealed class OneClickLearningStore
{
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public List<OneClickLearningState> OperationStates { get; set; } = new();
    public List<OneClickLearningOutcomeEvent> Events { get; set; } = new();
}
