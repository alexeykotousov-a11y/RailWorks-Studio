using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC25.8 Adaptive Confidence layer.
/// Calibrates learned resolution-pattern confidence using historical success/failure evidence,
/// stability, usage frequency and recent confidence movement. The service is observational and
/// does not execute recovery actions or modify RC21-RC24 algorithms.
/// </summary>
public sealed class RecoveryAdaptiveConfidenceService
{
    private readonly string _storagePath;

    public RecoveryAdaptiveConfidenceService()
        : this(GetDefaultStoragePath())
    {
    }

    public RecoveryAdaptiveConfidenceService(string storagePath)
    {
        _storagePath = string.IsNullOrWhiteSpace(storagePath) ? GetDefaultStoragePath() : storagePath;
    }

    public AdaptiveConfidenceSnapshot Calibrate(ResolutionPatternEngineSnapshot? patternSnapshot)
    {
        if (patternSnapshot is null || patternSnapshot.Patterns.Count == 0)
        {
            return AdaptiveConfidenceSnapshot.Empty;
        }

        var store = LoadStore();
        var generatedAtUtc = DateTime.UtcNow;
        var records = new List<AdaptiveConfidenceRecord>();

        foreach (var pattern in patternSnapshot.Patterns)
        {
            var state = store.PatternStates.FirstOrDefault(x => x.PatternId.Equals(pattern.Id, StringComparison.OrdinalIgnoreCase));
            if (state is null)
            {
                state = new AdaptiveConfidencePatternState
                {
                    PatternId = pattern.Id,
                    PatternKey = pattern.PatternKey,
                    ProblemSignature = pattern.ProblemSignature,
                    FirstSeenUtc = generatedAtUtc,
                    CalibratedConfidence = Normalize(pattern.ConfidenceScore)
                };
                store.PatternStates.Add(state);
            }

            var previousConfidence = Normalize(state.CalibratedConfidence <= 0 ? pattern.ConfidenceScore : state.CalibratedConfidence);
            var evidenceConfidence = CalculateEvidenceConfidence(pattern);
            var stabilityScore = CalculateStabilityScore(pattern, state);
            var usageFrequencyScore = CalculateUsageFrequencyScore(pattern.ObservationCount);
            var failurePenalty = CalculateFailurePenalty(pattern);
            var rawTarget = (evidenceConfidence * 0.52) + (stabilityScore * 0.23) + (usageFrequencyScore * 0.15) + (Normalize(pattern.ReuseScore) * 0.10) - failurePenalty;
            var targetConfidence = Normalize(rawTarget);
            var delta = LimitDelta(targetConfidence - previousConfidence, 0.08);
            var calibratedConfidence = Normalize(previousConfidence + delta);

            state.PatternKey = pattern.PatternKey;
            state.ProblemSignature = pattern.ProblemSignature;
            state.LastSeenUtc = generatedAtUtc;
            state.ObservationCount = Math.Max(state.ObservationCount, pattern.ObservationCount);
            state.SuccessCount = Math.Max(state.SuccessCount, pattern.SuccessCount);
            state.FailureCount = Math.Max(state.FailureCount, pattern.FailureCount);
            state.StabilityScore = stabilityScore;
            state.UsageFrequencyScore = usageFrequencyScore;
            state.EvidenceConfidence = evidenceConfidence;
            state.PreviousConfidence = previousConfidence;
            state.CalibratedConfidence = calibratedConfidence;
            state.LastDelta = delta;
            state.Trend = BuildTrend(delta, pattern, state);
            state.Status = BuildStatus(calibratedConfidence, stabilityScore, pattern.FailureCount, pattern.SuccessRate);
            state.History.Add(new ConfidenceHistoryPoint
            {
                CapturedAtUtc = generatedAtUtc,
                PreviousConfidence = previousConfidence,
                EvidenceConfidence = evidenceConfidence,
                CalibratedConfidence = calibratedConfidence,
                Delta = delta,
                StabilityScore = stabilityScore,
                UsageFrequencyScore = usageFrequencyScore,
                SuccessRate = pattern.SuccessRate,
                ObservationCount = pattern.ObservationCount,
                FailureCount = pattern.FailureCount
            });

            if (state.History.Count > 25)
            {
                state.History = state.History
                    .OrderByDescending(x => x.CapturedAtUtc)
                    .Take(25)
                    .OrderBy(x => x.CapturedAtUtc)
                    .ToList();
            }

            pattern.ConfidenceScore = calibratedConfidence;
            pattern.ReuseScore = Normalize((pattern.ReuseScore * 0.65) + (calibratedConfidence * 0.35));
            pattern.ConfidenceTrend = state.Trend;

            records.Add(AdaptiveConfidenceRecord.FromState(state));
        }

        store.LastUpdatedUtc = generatedAtUtc;
        store.TotalCalibrationRuns++;
        SaveStore(store);

        var ordered = records
            .OrderByDescending(x => x.CalibratedConfidence)
            .ThenByDescending(x => x.StabilityScore)
            .ThenByDescending(x => x.ObservationCount)
            .ToList();

        var snapshot = new AdaptiveConfidenceSnapshot
        {
            GeneratedAtUtc = generatedAtUtc,
            RoutePath = patternSnapshot.RoutePath,
            CalibrationRunCount = store.TotalCalibrationRuns,
            PatternCount = ordered.Count,
            TrustedPatternCount = ordered.Count(x => x.Status.Equals("Trusted", StringComparison.OrdinalIgnoreCase)),
            ReviewPatternCount = ordered.Count(x => x.Status.Equals("Review", StringComparison.OrdinalIgnoreCase)),
            AverageCalibratedConfidence = ordered.Count == 0 ? 0 : ordered.Average(x => x.CalibratedConfidence),
            AverageStabilityScore = ordered.Count == 0 ? 0 : ordered.Average(x => x.StabilityScore),
            ImprovingCount = ordered.Count(x => x.Trend.Equals("Improving", StringComparison.OrdinalIgnoreCase)),
            DecliningCount = ordered.Count(x => x.Trend.Equals("Declining", StringComparison.OrdinalIgnoreCase)),
            Records = ordered
        };
        snapshot.CompleteStatus();
        return snapshot;
    }

    public AdaptiveConfidenceSnapshot LoadSnapshot()
    {
        var store = LoadStore();
        var records = store.PatternStates
            .Select(AdaptiveConfidenceRecord.FromState)
            .OrderByDescending(x => x.CalibratedConfidence)
            .ThenByDescending(x => x.StabilityScore)
            .ToList();

        var snapshot = new AdaptiveConfidenceSnapshot
        {
            GeneratedAtUtc = store.LastUpdatedUtc,
            CalibrationRunCount = store.TotalCalibrationRuns,
            PatternCount = records.Count,
            TrustedPatternCount = records.Count(x => x.Status.Equals("Trusted", StringComparison.OrdinalIgnoreCase)),
            ReviewPatternCount = records.Count(x => x.Status.Equals("Review", StringComparison.OrdinalIgnoreCase)),
            AverageCalibratedConfidence = records.Count == 0 ? 0 : records.Average(x => x.CalibratedConfidence),
            AverageStabilityScore = records.Count == 0 ? 0 : records.Average(x => x.StabilityScore),
            ImprovingCount = records.Count(x => x.Trend.Equals("Improving", StringComparison.OrdinalIgnoreCase)),
            DecliningCount = records.Count(x => x.Trend.Equals("Declining", StringComparison.OrdinalIgnoreCase)),
            Records = records
        };
        snapshot.CompleteStatus();
        return snapshot;
    }

    public void Reset()
    {
        if (File.Exists(_storagePath))
        {
            File.Delete(_storagePath);
        }
    }

    private AdaptiveConfidenceStore LoadStore()
    {
        if (!File.Exists(_storagePath))
        {
            return new AdaptiveConfidenceStore();
        }

        try
        {
            var json = File.ReadAllText(_storagePath);
            return JsonSerializer.Deserialize<AdaptiveConfidenceStore>(json) ?? new AdaptiveConfidenceStore();
        }
        catch
        {
            return new AdaptiveConfidenceStore();
        }
    }

    private void SaveStore(AdaptiveConfidenceStore store)
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_storagePath, JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static double CalculateEvidenceConfidence(IntelligentResolutionPattern pattern)
    {
        var baseConfidence = Normalize(pattern.ConfidenceScore);
        var successSignal = Normalize(pattern.SuccessRate);
        var observationSignal = Math.Min(1, Math.Log(pattern.ObservationCount + 1, 6));
        return Normalize((baseConfidence * 0.45) + (successSignal * 0.40) + (observationSignal * 0.15));
    }

    private static double CalculateStabilityScore(IntelligentResolutionPattern pattern, AdaptiveConfidencePatternState state)
    {
        var totalAttempts = Math.Max(1, pattern.SuccessCount + pattern.FailureCount);
        var failureRatio = (double)pattern.FailureCount / totalAttempts;
        var historicalVolatility = state.History.Count < 2 ? 0 : Math.Min(0.35, state.History.Average(x => Math.Abs(x.Delta)) * 2.5);
        var repeatedEvidenceBonus = Math.Min(0.20, pattern.ObservationCount * 0.025);
        return Normalize(0.78 - failureRatio - historicalVolatility + repeatedEvidenceBonus);
    }

    private static double CalculateUsageFrequencyScore(int observationCount)
    {
        if (observationCount <= 0) return 0;
        if (observationCount >= 10) return 1;
        return observationCount / 10.0;
    }

    private static double CalculateFailurePenalty(IntelligentResolutionPattern pattern)
    {
        if (pattern.FailureCount <= 0) return 0;
        var totalAttempts = Math.Max(1, pattern.SuccessCount + pattern.FailureCount);
        return Math.Min(0.30, ((double)pattern.FailureCount / totalAttempts) * 0.35);
    }

    private static string BuildTrend(double delta, IntelligentResolutionPattern pattern, AdaptiveConfidencePatternState state)
    {
        if (delta >= 0.025) return "Improving";
        if (delta <= -0.025) return "Declining";
        if (pattern.FailureCount > pattern.SuccessCount) return "Needs review";
        if (state.History.Count >= 3 && state.History.TakeLast(3).All(x => Math.Abs(x.Delta) < 0.015)) return "Stable";
        return "Stabilizing";
    }

    private static string BuildStatus(double calibratedConfidence, double stabilityScore, int failureCount, double successRate)
    {
        if (calibratedConfidence >= 0.82 && stabilityScore >= 0.70 && failureCount == 0) return "Trusted";
        if (calibratedConfidence >= 0.68 && successRate >= 0.60) return "Candidate";
        if (failureCount > 0 || calibratedConfidence < 0.50) return "Review";
        return "Observed";
    }

    private static double LimitDelta(double delta, double maxDelta)
    {
        if (delta > maxDelta) return maxDelta;
        if (delta < -maxDelta) return -maxDelta;
        return delta;
    }

    private static double Normalize(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
        if (value < 0) return 0;
        if (value > 1) return 1;
        return value;
    }

    private static string GetDefaultStoragePath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "RecoveryAdaptiveConfidence_RC25_8.json");
    }
}

public sealed class AdaptiveConfidenceStore
{
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
    public int TotalCalibrationRuns { get; set; }
    public List<AdaptiveConfidencePatternState> PatternStates { get; set; } = new();
}

public sealed class AdaptiveConfidencePatternState
{
    public string PatternId { get; set; } = string.Empty;
    public string PatternKey { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public DateTime FirstSeenUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    public int ObservationCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double PreviousConfidence { get; set; }
    public double EvidenceConfidence { get; set; }
    public double CalibratedConfidence { get; set; }
    public double LastDelta { get; set; }
    public double StabilityScore { get; set; }
    public double UsageFrequencyScore { get; set; }
    public string Trend { get; set; } = "Stable";
    public string Status { get; set; } = "Observed";
    public List<ConfidenceHistoryPoint> History { get; set; } = new();
}

public sealed class ConfidenceHistoryPoint
{
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
    public double PreviousConfidence { get; set; }
    public double EvidenceConfidence { get; set; }
    public double CalibratedConfidence { get; set; }
    public double Delta { get; set; }
    public double StabilityScore { get; set; }
    public double UsageFrequencyScore { get; set; }
    public double SuccessRate { get; set; }
    public int ObservationCount { get; set; }
    public int FailureCount { get; set; }
}

public sealed class AdaptiveConfidenceRecord
{
    public string PatternId { get; set; } = string.Empty;
    public string PatternKey { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public int ObservationCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double PreviousConfidence { get; set; }
    public double EvidenceConfidence { get; set; }
    public double CalibratedConfidence { get; set; }
    public double Delta { get; set; }
    public double StabilityScore { get; set; }
    public double UsageFrequencyScore { get; set; }
    public string Trend { get; set; } = "Stable";
    public string Status { get; set; } = "Observed";
    public List<ConfidenceHistoryPoint> History { get; set; } = new();
    public string DisplayTitle => Status + " • " + ProblemSignature;

    public static AdaptiveConfidenceRecord FromState(AdaptiveConfidencePatternState state)
    {
        return new AdaptiveConfidenceRecord
        {
            PatternId = state.PatternId,
            PatternKey = state.PatternKey,
            ProblemSignature = state.ProblemSignature,
            ObservationCount = state.ObservationCount,
            SuccessCount = state.SuccessCount,
            FailureCount = state.FailureCount,
            PreviousConfidence = state.PreviousConfidence,
            EvidenceConfidence = state.EvidenceConfidence,
            CalibratedConfidence = state.CalibratedConfidence,
            Delta = state.LastDelta,
            StabilityScore = state.StabilityScore,
            UsageFrequencyScore = state.UsageFrequencyScore,
            Trend = state.Trend,
            Status = state.Status,
            History = state.History.ToList()
        };
    }
}

public sealed class AdaptiveConfidenceSnapshot
{
    public static AdaptiveConfidenceSnapshot Empty { get; } = new()
    {
        Status = "Waiting",
        Summary = "RC25.8 Adaptive Confidence is ready and waiting for resolution patterns."
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int CalibrationRunCount { get; set; }
    public int PatternCount { get; set; }
    public int TrustedPatternCount { get; set; }
    public int ReviewPatternCount { get; set; }
    public int ImprovingCount { get; set; }
    public int DecliningCount { get; set; }
    public double AverageCalibratedConfidence { get; set; }
    public double AverageStabilityScore { get; set; }
    public string Status { get; set; } = "Waiting";
    public string Summary { get; set; } = string.Empty;
    public List<AdaptiveConfidenceRecord> Records { get; set; } = new();

    public string BuildSummary()
    {
        if (PatternCount == 0)
        {
            return "RC25.8 Adaptive Confidence is ready and waiting for resolution patterns.";
        }

        return $"RC25.8 calibrated {PatternCount:N0} pattern(s), trusted {TrustedPatternCount:N0}, review {ReviewPatternCount:N0}, average confidence {AverageCalibratedConfidence:P0}.";
    }

    public void CompleteStatus()
    {
        Status = PatternCount == 0
            ? "Waiting"
            : ReviewPatternCount > TrustedPatternCount
                ? "Review required"
                : TrustedPatternCount > 0
                    ? "Adaptive confidence operational"
                    : "Learning required";
        Summary = BuildSummary();
    }
}
