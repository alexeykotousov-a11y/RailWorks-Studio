using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC25.9 Recommendation Feedback layer.
/// Captures operator feedback for generated recovery recommendations and turns it into safe learning signals.
/// The service is observational: it does not execute recovery operations and does not modify RC21-RC24 algorithms.
/// </summary>
public sealed class RecoveryRecommendationFeedbackService
{
    private readonly string _storagePath;

    public RecoveryRecommendationFeedbackService()
        : this(GetDefaultStoragePath())
    {
    }

    public RecoveryRecommendationFeedbackService(string storagePath)
    {
        _storagePath = string.IsNullOrWhiteSpace(storagePath) ? GetDefaultStoragePath() : storagePath;
    }

    public RecommendationFeedbackSnapshot BuildSnapshot(
        RecoveryRecommendationReadiness? recommendationReadiness,
        AdaptiveConfidenceSnapshot? adaptiveConfidence)
    {
        var store = LoadStore();
        var recommendations = recommendationReadiness?.Recommendations ?? new List<RecoveryKnowledgeRecommendation>();
        var confidenceRecords = adaptiveConfidence?.Records ?? new List<AdaptiveConfidenceRecord>();
        var generatedAtUtc = DateTime.UtcNow;

        var items = recommendations
            .Select(x => BuildFeedbackItem(x, store, confidenceRecords))
            .OrderByDescending(x => x.FeedbackAdjustedScore)
            .ThenByDescending(x => x.AcceptanceRate)
            .ThenBy(x => x.ProblemSignature)
            .ToList();

        var accepted = store.Events.Count(x => IsAccepted(x.FeedbackType));
        var rejected = store.Events.Count(x => IsRejected(x.FeedbackType));
        var applied = store.Events.Count(x => IsApplied(x.FeedbackType));
        var ignored = store.Events.Count(x => IsIgnored(x.FeedbackType));
        var totalDecisions = accepted + rejected + applied + ignored;
        var averageScore = items.Count == 0 ? 0 : items.Average(x => x.FeedbackAdjustedScore);

        var snapshot = new RecommendationFeedbackSnapshot
        {
            GeneratedAtUtc = generatedAtUtc,
            RecommendationCount = items.Count,
            FeedbackEventCount = store.Events.Count,
            AcceptedCount = accepted,
            RejectedCount = rejected,
            AppliedCount = applied,
            IgnoredCount = ignored,
            AverageFeedbackAdjustedScore = averageScore,
            FeedbackCoverage = recommendations.Count == 0 ? 0 : Math.Min(1, store.Events.Select(x => x.RecommendationId).Distinct(StringComparer.OrdinalIgnoreCase).Count() / (double)recommendations.Count),
            Items = items,
            RecentEvents = store.Events
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(50)
                .ToList(),
            Status = BuildStatus(items, totalDecisions, averageScore),
            Summary = BuildSummary(items.Count, store.Events.Count, accepted, rejected, averageScore)
        };

        store.LastUpdatedUtc = generatedAtUtc;
        SaveStore(store);
        return snapshot;
    }

    public RecommendationFeedbackSnapshot RegisterAccepted(RecoveryKnowledgeRecommendation recommendation, string? operatorNote = null)
    {
        return RegisterFeedback(RecommendationFeedbackRequest.FromRecommendation(recommendation, "Accepted", operatorNote));
    }

    public RecommendationFeedbackSnapshot RegisterRejected(RecoveryKnowledgeRecommendation recommendation, string? operatorNote = null)
    {
        return RegisterFeedback(RecommendationFeedbackRequest.FromRecommendation(recommendation, "Rejected", operatorNote));
    }

    public RecommendationFeedbackSnapshot RegisterApplied(RecoveryKnowledgeRecommendation recommendation, string? operatorNote = null)
    {
        return RegisterFeedback(RecommendationFeedbackRequest.FromRecommendation(recommendation, "Applied", operatorNote));
    }

    public RecommendationFeedbackSnapshot RegisterIgnored(RecoveryKnowledgeRecommendation recommendation, string? operatorNote = null)
    {
        return RegisterFeedback(RecommendationFeedbackRequest.FromRecommendation(recommendation, "Ignored", operatorNote));
    }

    public RecommendationFeedbackSnapshot RegisterFeedback(RecommendationFeedbackRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var store = LoadStore();
        var normalizedId = string.IsNullOrWhiteSpace(request.RecommendationId)
            ? StableId(request.ProblemSignature + "|" + request.RecommendedAction)
            : request.RecommendationId.Trim();

        var feedbackType = NormalizeFeedbackType(request.FeedbackType);
        var existing = store.RecommendationStates.FirstOrDefault(x => x.RecommendationId.Equals(normalizedId, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            existing = new RecommendationFeedbackState
            {
                RecommendationId = normalizedId,
                ProblemSignature = request.ProblemSignature,
                RecommendedAction = request.RecommendedAction,
                FirstSeenUtc = DateTime.UtcNow,
                LastFeedbackUtc = DateTime.UtcNow
            };
            store.RecommendationStates.Add(existing);
        }

        existing.ProblemSignature = FirstNonEmpty(request.ProblemSignature, existing.ProblemSignature);
        existing.RecommendedAction = FirstNonEmpty(request.RecommendedAction, existing.RecommendedAction);
        existing.LastFeedbackUtc = DateTime.UtcNow;
        existing.TotalFeedbackCount++;

        if (IsAccepted(feedbackType)) existing.AcceptedCount++;
        if (IsRejected(feedbackType)) existing.RejectedCount++;
        if (IsApplied(feedbackType)) existing.AppliedCount++;
        if (IsIgnored(feedbackType)) existing.IgnoredCount++;

        existing.AcceptanceRate = CalculateRate(existing.AcceptedCount + existing.AppliedCount, existing.TotalFeedbackCount);
        existing.RejectionRate = CalculateRate(existing.RejectedCount, existing.TotalFeedbackCount);
        existing.OperatorTrustScore = CalculateOperatorTrustScore(existing);
        existing.FeedbackStatus = BuildFeedbackStatus(existing);
        existing.LastOperatorNote = request.OperatorNote ?? string.Empty;

        store.Events.Add(new RecommendationFeedbackEvent
        {
            EventId = StableId(normalizedId + "|" + feedbackType + "|" + DateTime.UtcNow.Ticks.ToString()),
            RecommendationId = normalizedId,
            ProblemSignature = existing.ProblemSignature,
            RecommendedAction = existing.RecommendedAction,
            FeedbackType = feedbackType,
            OperatorNote = request.OperatorNote ?? string.Empty,
            Source = FirstNonEmpty(request.Source, "Operator"),
            CapturedAtUtc = DateTime.UtcNow,
            ConfidenceAtFeedback = request.ConfidenceAtFeedback,
            RecommendationScoreAtFeedback = request.RecommendationScoreAtFeedback
        });

        if (store.Events.Count > 500)
        {
            store.Events = store.Events
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(500)
                .OrderBy(x => x.CapturedAtUtc)
                .ToList();
        }

        store.LastUpdatedUtc = DateTime.UtcNow;
        SaveStore(store);
        return LoadSnapshot();
    }

    public RecommendationFeedbackSnapshot LoadSnapshot()
    {
        var store = LoadStore();
        var items = store.RecommendationStates
            .Select(x => RecommendationFeedbackItem.FromState(x))
            .OrderByDescending(x => x.FeedbackAdjustedScore)
            .ThenByDescending(x => x.AcceptanceRate)
            .ToList();

        var accepted = store.Events.Count(x => IsAccepted(x.FeedbackType));
        var rejected = store.Events.Count(x => IsRejected(x.FeedbackType));
        var applied = store.Events.Count(x => IsApplied(x.FeedbackType));
        var ignored = store.Events.Count(x => IsIgnored(x.FeedbackType));
        var averageScore = items.Count == 0 ? 0 : items.Average(x => x.FeedbackAdjustedScore);

        return new RecommendationFeedbackSnapshot
        {
            GeneratedAtUtc = store.LastUpdatedUtc,
            RecommendationCount = items.Count,
            FeedbackEventCount = store.Events.Count,
            AcceptedCount = accepted,
            RejectedCount = rejected,
            AppliedCount = applied,
            IgnoredCount = ignored,
            AverageFeedbackAdjustedScore = averageScore,
            FeedbackCoverage = items.Count == 0 ? 0 : Math.Min(1, store.RecommendationStates.Count(x => x.TotalFeedbackCount > 0) / (double)items.Count),
            Items = items,
            RecentEvents = store.Events
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(50)
                .ToList(),
            Status = BuildStatus(items, store.Events.Count, averageScore),
            Summary = BuildSummary(items.Count, store.Events.Count, accepted, rejected, averageScore)
        };
    }

    public void Reset()
    {
        if (File.Exists(_storagePath))
        {
            File.Delete(_storagePath);
        }
    }

    private RecommendationFeedbackItem BuildFeedbackItem(
        RecoveryKnowledgeRecommendation recommendation,
        RecommendationFeedbackStore store,
        IReadOnlyCollection<AdaptiveConfidenceRecord> confidenceRecords)
    {
        var state = store.RecommendationStates.FirstOrDefault(x => x.RecommendationId.Equals(recommendation.RecommendationId, StringComparison.OrdinalIgnoreCase));
        if (state is null)
        {
            state = new RecommendationFeedbackState
            {
                RecommendationId = recommendation.RecommendationId,
                ProblemSignature = recommendation.ProblemSignature,
                RecommendedAction = recommendation.RecommendedAction,
                FirstSeenUtc = DateTime.UtcNow,
                LastFeedbackUtc = DateTime.UtcNow
            };
            store.RecommendationStates.Add(state);
        }

        state.ProblemSignature = FirstNonEmpty(recommendation.ProblemSignature, state.ProblemSignature);
        state.RecommendedAction = FirstNonEmpty(recommendation.RecommendedAction, state.RecommendedAction);
        state.RecommendationStatus = FirstNonEmpty(recommendation.RecommendationStatus, state.RecommendationStatus);
        state.BaseRecommendationScore = Normalize(recommendation.RecommendationScore);
        state.LastSeenUtc = DateTime.UtcNow;

        var confidence = confidenceRecords.FirstOrDefault(x => x.PatternId.Equals(recommendation.RecommendationId, StringComparison.OrdinalIgnoreCase));
        state.AdaptiveConfidence = confidence?.CalibratedConfidence ?? state.AdaptiveConfidence;
        state.AdaptiveConfidenceStatus = confidence?.Status ?? state.AdaptiveConfidenceStatus;
        state.FeedbackAdjustedScore = CalculateFeedbackAdjustedScore(state);
        state.FeedbackStatus = BuildFeedbackStatus(state);

        return RecommendationFeedbackItem.FromState(state);
    }

    private RecommendationFeedbackStore LoadStore()
    {
        if (!File.Exists(_storagePath))
        {
            return new RecommendationFeedbackStore();
        }

        try
        {
            var json = File.ReadAllText(_storagePath);
            return JsonSerializer.Deserialize<RecommendationFeedbackStore>(json) ?? new RecommendationFeedbackStore();
        }
        catch
        {
            return new RecommendationFeedbackStore();
        }
    }

    private void SaveStore(RecommendationFeedbackStore store)
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_storagePath, JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static double CalculateFeedbackAdjustedScore(RecommendationFeedbackState state)
    {
        var baseScore = Normalize(state.BaseRecommendationScore);
        var adaptiveConfidence = Normalize(state.AdaptiveConfidence);
        var trustScore = Normalize(state.OperatorTrustScore);
        var feedbackWeight = Math.Min(0.30, state.TotalFeedbackCount * 0.06);
        var rejectionPenalty = Math.Min(0.35, state.RejectionRate * 0.40);
        var ignoredPenalty = Math.Min(0.10, state.IgnoredCount * 0.015);
        var appliedBonus = Math.Min(0.15, state.AppliedCount * 0.04);

        return Normalize((baseScore * 0.48) + (adaptiveConfidence * 0.27) + (trustScore * feedbackWeight) + appliedBonus - rejectionPenalty - ignoredPenalty);
    }

    private static double CalculateOperatorTrustScore(RecommendationFeedbackState state)
    {
        if (state.TotalFeedbackCount <= 0)
        {
            return 0;
        }

        var positive = state.AcceptedCount + state.AppliedCount;
        var negative = state.RejectedCount;
        var neutral = state.IgnoredCount * 0.35;
        return Normalize((positive + neutral) / Math.Max(1, positive + negative + state.IgnoredCount));
    }

    private static string BuildFeedbackStatus(RecommendationFeedbackState state)
    {
        if (state.TotalFeedbackCount == 0) return "No feedback";
        if (state.AppliedCount > 0 && state.RejectionRate <= 0.10) return "Validated by use";
        if (state.AcceptanceRate >= 0.75 && state.RejectionRate <= 0.15) return "Operator trusted";
        if (state.RejectionRate >= 0.50) return "Operator rejected";
        if (state.IgnoredCount > state.AcceptedCount + state.AppliedCount + state.RejectedCount) return "Ignored";
        return "Mixed feedback";
    }

    private static string BuildStatus(IReadOnlyCollection<RecommendationFeedbackItem> items, int totalDecisions, double averageScore)
    {
        if (items.Count == 0) return "Waiting for recommendations";
        if (totalDecisions == 0) return "Waiting for operator feedback";
        if (items.Any(x => x.FeedbackStatus.Equals("Operator rejected", StringComparison.OrdinalIgnoreCase))) return "Review rejected recommendations";
        if (averageScore >= 0.72) return "Feedback learning active";
        return "Collecting feedback";
    }

    private static string BuildSummary(int recommendationCount, int feedbackCount, int accepted, int rejected, double averageScore)
    {
        if (recommendationCount == 0)
        {
            return "RC25.9 Recommendation Feedback is ready and waiting for recommendation candidates.";
        }

        if (feedbackCount == 0)
        {
            return $"RC25.9 prepared feedback tracking for {recommendationCount:N0} recommendation candidate(s). Operator decisions have not been captured yet.";
        }

        return $"RC25.9 captured {feedbackCount:N0} recommendation feedback event(s): {accepted:N0} accepted, {rejected:N0} rejected, average adjusted score {averageScore:P0}.";
    }

    private static double CalculateRate(int count, int total)
    {
        return total <= 0 ? 0 : Normalize(count / (double)total);
    }

    private static string NormalizeFeedbackType(string? feedbackType)
    {
        if (string.IsNullOrWhiteSpace(feedbackType)) return "Observed";
        var value = feedbackType.Trim();
        if (value.Equals("Accept", StringComparison.OrdinalIgnoreCase)) return "Accepted";
        if (value.Equals("Reject", StringComparison.OrdinalIgnoreCase)) return "Rejected";
        if (value.Equals("Apply", StringComparison.OrdinalIgnoreCase)) return "Applied";
        if (value.Equals("Ignore", StringComparison.OrdinalIgnoreCase)) return "Ignored";
        return value;
    }

    private static bool IsAccepted(string? feedbackType) => string.Equals(feedbackType, "Accepted", StringComparison.OrdinalIgnoreCase);
    private static bool IsRejected(string? feedbackType) => string.Equals(feedbackType, "Rejected", StringComparison.OrdinalIgnoreCase);
    private static bool IsApplied(string? feedbackType) => string.Equals(feedbackType, "Applied", StringComparison.OrdinalIgnoreCase);
    private static bool IsIgnored(string? feedbackType) => string.Equals(feedbackType, "Ignored", StringComparison.OrdinalIgnoreCase);

    private static double Normalize(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
        if (value < 0) return 0;
        if (value > 1) return 1;
        return value;
    }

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
            var hash = 17;
            foreach (var ch in value ?? string.Empty)
            {
                hash = (hash * 31) + ch;
            }

            return "rf" + Math.Abs(hash).ToString("X8");
        }
    }

    private static string GetDefaultStoragePath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "RecoveryRecommendationFeedback_RC25_9.json");
    }
}

public sealed class RecommendationFeedbackStore
{
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
    public List<RecommendationFeedbackState> RecommendationStates { get; set; } = new();
    public List<RecommendationFeedbackEvent> Events { get; set; } = new();
}

public sealed class RecommendationFeedbackState
{
    public string RecommendationId { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string RecommendationStatus { get; set; } = "Observed";
    public DateTime FirstSeenUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastFeedbackUtc { get; set; } = DateTime.UtcNow;
    public int TotalFeedbackCount { get; set; }
    public int AcceptedCount { get; set; }
    public int RejectedCount { get; set; }
    public int AppliedCount { get; set; }
    public int IgnoredCount { get; set; }
    public double AcceptanceRate { get; set; }
    public double RejectionRate { get; set; }
    public double OperatorTrustScore { get; set; }
    public double BaseRecommendationScore { get; set; }
    public double AdaptiveConfidence { get; set; }
    public double FeedbackAdjustedScore { get; set; }
    public string AdaptiveConfidenceStatus { get; set; } = "Observed";
    public string FeedbackStatus { get; set; } = "No feedback";
    public string LastOperatorNote { get; set; } = string.Empty;
}

public sealed class RecommendationFeedbackEvent
{
    public string EventId { get; set; } = string.Empty;
    public string RecommendationId { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string FeedbackType { get; set; } = "Observed";
    public string OperatorNote { get; set; } = string.Empty;
    public string Source { get; set; } = "Operator";
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
    public double ConfidenceAtFeedback { get; set; }
    public double RecommendationScoreAtFeedback { get; set; }
    public string DisplayTitle => FeedbackType + " • " + ProblemSignature;
}

public sealed class RecommendationFeedbackRequest
{
    public string RecommendationId { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string FeedbackType { get; set; } = "Observed";
    public string OperatorNote { get; set; } = string.Empty;
    public string Source { get; set; } = "Operator";
    public double ConfidenceAtFeedback { get; set; }
    public double RecommendationScoreAtFeedback { get; set; }

    public static RecommendationFeedbackRequest FromRecommendation(RecoveryKnowledgeRecommendation recommendation, string feedbackType, string? operatorNote)
    {
        return new RecommendationFeedbackRequest
        {
            RecommendationId = recommendation?.RecommendationId ?? string.Empty,
            ProblemSignature = recommendation?.ProblemSignature ?? string.Empty,
            RecommendedAction = recommendation?.RecommendedAction ?? string.Empty,
            FeedbackType = feedbackType,
            OperatorNote = operatorNote ?? string.Empty,
            RecommendationScoreAtFeedback = recommendation?.RecommendationScore ?? 0
        };
    }
}

public sealed class RecommendationFeedbackItem
{
    public string RecommendationId { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string RecommendationStatus { get; set; } = "Observed";
    public int TotalFeedbackCount { get; set; }
    public int AcceptedCount { get; set; }
    public int RejectedCount { get; set; }
    public int AppliedCount { get; set; }
    public int IgnoredCount { get; set; }
    public double AcceptanceRate { get; set; }
    public double RejectionRate { get; set; }
    public double OperatorTrustScore { get; set; }
    public double BaseRecommendationScore { get; set; }
    public double AdaptiveConfidence { get; set; }
    public double FeedbackAdjustedScore { get; set; }
    public string AdaptiveConfidenceStatus { get; set; } = "Observed";
    public string FeedbackStatus { get; set; } = "No feedback";
    public string LastOperatorNote { get; set; } = string.Empty;
    public string DisplayTitle => FeedbackStatus + " • " + ProblemSignature;

    public static RecommendationFeedbackItem FromState(RecommendationFeedbackState state)
    {
        return new RecommendationFeedbackItem
        {
            RecommendationId = state.RecommendationId,
            ProblemSignature = state.ProblemSignature,
            RecommendedAction = state.RecommendedAction,
            RecommendationStatus = state.RecommendationStatus,
            TotalFeedbackCount = state.TotalFeedbackCount,
            AcceptedCount = state.AcceptedCount,
            RejectedCount = state.RejectedCount,
            AppliedCount = state.AppliedCount,
            IgnoredCount = state.IgnoredCount,
            AcceptanceRate = state.AcceptanceRate,
            RejectionRate = state.RejectionRate,
            OperatorTrustScore = state.OperatorTrustScore,
            BaseRecommendationScore = state.BaseRecommendationScore,
            AdaptiveConfidence = state.AdaptiveConfidence,
            FeedbackAdjustedScore = state.FeedbackAdjustedScore,
            AdaptiveConfidenceStatus = state.AdaptiveConfidenceStatus,
            FeedbackStatus = state.FeedbackStatus,
            LastOperatorNote = state.LastOperatorNote
        };
    }
}

public sealed class RecommendationFeedbackSnapshot
{
    public static RecommendationFeedbackSnapshot Empty { get; } = new()
    {
        Status = "Waiting for recommendations",
        Summary = "No recommendation feedback snapshot has been generated yet."
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Waiting";
    public string Summary { get; set; } = string.Empty;
    public int RecommendationCount { get; set; }
    public int FeedbackEventCount { get; set; }
    public int AcceptedCount { get; set; }
    public int RejectedCount { get; set; }
    public int AppliedCount { get; set; }
    public int IgnoredCount { get; set; }
    public double FeedbackCoverage { get; set; }
    public double AverageFeedbackAdjustedScore { get; set; }
    public List<RecommendationFeedbackItem> Items { get; set; } = new();
    public List<RecommendationFeedbackEvent> RecentEvents { get; set; } = new();
}
