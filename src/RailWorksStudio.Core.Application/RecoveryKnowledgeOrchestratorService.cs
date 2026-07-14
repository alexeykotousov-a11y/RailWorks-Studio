using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC25.6 central orchestration layer for the Recovery Knowledge Platform.
/// RC25.8 extends the pipeline with Adaptive Confidence calibration.
/// RC25.9 extends the pipeline with Recommendation Feedback learning.
/// RC25.10 extends the pipeline with One Click Learning readiness and outcome capture.
/// knowledge capture -> learning update -> pattern rebuild -> adaptive confidence -> recommendation readiness -> feedback snapshot -> One Click learning -> persistence.
/// It does not execute recovery actions and does not change RC21-RC24 algorithms.
/// </summary>
public sealed class RecoveryKnowledgeOrchestratorService
{
    private readonly RecoveryKnowledgeBaseService _knowledgeBaseService;
    private readonly RecoveryKnowledgeLearningService _learningService;
    private readonly RecoveryResolutionPatternEngineService _patternEngineService;
    private readonly RecoveryAdaptiveConfidenceService _adaptiveConfidenceService;
    private readonly RecoveryRecommendationFeedbackService _recommendationFeedbackService;
    private readonly RecoveryOneClickLearningService _oneClickLearningService;
    private readonly string _storagePath;

    public RecoveryKnowledgeOrchestratorService()
        : this(
            new RecoveryKnowledgeBaseService(),
            new RecoveryKnowledgeLearningService(),
            new RecoveryResolutionPatternEngineService(),
            new RecoveryAdaptiveConfidenceService(),
            new RecoveryRecommendationFeedbackService(),
            new RecoveryOneClickLearningService(),
            GetDefaultStoragePath())
    {
    }

    public RecoveryKnowledgeOrchestratorService(string storagePath)
        : this(
            new RecoveryKnowledgeBaseService(),
            new RecoveryKnowledgeLearningService(),
            new RecoveryResolutionPatternEngineService(),
            new RecoveryAdaptiveConfidenceService(),
            new RecoveryRecommendationFeedbackService(),
            new RecoveryOneClickLearningService(),
            storagePath)
    {
    }

    public RecoveryKnowledgeOrchestratorService(
        RecoveryKnowledgeBaseService knowledgeBaseService,
        RecoveryKnowledgeLearningService learningService,
        RecoveryResolutionPatternEngineService patternEngineService,
        RecoveryAdaptiveConfidenceService adaptiveConfidenceService,
        RecoveryRecommendationFeedbackService recommendationFeedbackService,
        string storagePath)
        : this(
            knowledgeBaseService,
            learningService,
            patternEngineService,
            adaptiveConfidenceService,
            recommendationFeedbackService,
            new RecoveryOneClickLearningService(),
            storagePath)
    {
    }

    public RecoveryKnowledgeOrchestratorService(
        RecoveryKnowledgeBaseService knowledgeBaseService,
        RecoveryKnowledgeLearningService learningService,
        RecoveryResolutionPatternEngineService patternEngineService,
        RecoveryAdaptiveConfidenceService adaptiveConfidenceService,
        RecoveryRecommendationFeedbackService recommendationFeedbackService,
        RecoveryOneClickLearningService oneClickLearningService,
        string storagePath)
    {
        _knowledgeBaseService = knowledgeBaseService ?? throw new ArgumentNullException(nameof(knowledgeBaseService));
        _learningService = learningService ?? throw new ArgumentNullException(nameof(learningService));
        _patternEngineService = patternEngineService ?? throw new ArgumentNullException(nameof(patternEngineService));
        _adaptiveConfidenceService = adaptiveConfidenceService ?? throw new ArgumentNullException(nameof(adaptiveConfidenceService));
        _recommendationFeedbackService = recommendationFeedbackService ?? throw new ArgumentNullException(nameof(recommendationFeedbackService));
        _oneClickLearningService = oneClickLearningService ?? throw new ArgumentNullException(nameof(oneClickLearningService));
        _storagePath = string.IsNullOrWhiteSpace(storagePath) ? GetDefaultStoragePath() : storagePath;
    }

    public RecoveryKnowledgeOrchestrationSnapshot Orchestrate(
        MissingAssetResolutionSummary? missingAssetResolution,
        CommercialResolutionWorkspaceSummary? commercialResolutionWorkspace,
        ResolutionValidationSummary? resolutionValidation,
        AssetResolutionCommercialFreezeSummary? commercialFreeze)
    {
        var startedAtUtc = DateTime.UtcNow;
        var phases = new List<RecoveryKnowledgeOrchestrationPhase>();
        var events = new List<RecoveryKnowledgeOrchestrationEvent>();

        var knowledgeBase = _knowledgeBaseService.BuildFromRecoveryResults(
            missingAssetResolution,
            commercialResolutionWorkspace,
            resolutionValidation,
            commercialFreeze);

        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Analyze",
            knowledgeBase.ProblemCount,
            "RC25.6 analyzed current RC21-RC24 recovery output and produced a knowledge base snapshot."));

        events.Add(RecoveryKnowledgeOrchestrationEvent.KnowledgeAdded(
            knowledgeBase.ProblemCount,
            "Knowledge base observation completed."));

        var learningSnapshot = _learningService.CaptureFromRecoveryResults(
            missingAssetResolution,
            commercialResolutionWorkspace,
            resolutionValidation,
            commercialFreeze);

        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Learn",
            learningSnapshot.LearnedProblemCount,
            "Learning layer captured current observations and merged them into the persistent learning store."));

        events.Add(RecoveryKnowledgeOrchestrationEvent.LearningCompleted(
            learningSnapshot.LearnedSuccessCount,
            learningSnapshot.LearnedFailureCount,
            "Learning snapshot updated."));

        var patternSnapshot = _patternEngineService.BuildFromLearningSnapshot(learningSnapshot);

        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Update Patterns",
            patternSnapshot.PatternCount,
            "Resolution patterns rebuilt from the latest learning snapshot."));

        events.Add(RecoveryKnowledgeOrchestrationEvent.PatternsUpdated(
            patternSnapshot.PatternCount,
            patternSnapshot.ReusablePatternCount,
            "Pattern engine completed."));

        var adaptiveConfidence = _adaptiveConfidenceService.Calibrate(patternSnapshot);
        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Calibrate Confidence",
            adaptiveConfidence.PatternCount,
            adaptiveConfidence.Summary));

        events.Add(new RecoveryKnowledgeOrchestrationEvent
        {
            EventType = "AdaptiveConfidenceUpdated",
            Detail = adaptiveConfidence.Summary,
            PrimaryCount = adaptiveConfidence.TrustedPatternCount,
            SecondaryCount = adaptiveConfidence.ReviewPatternCount
        });

        var recommendationReadiness = BuildRecommendationReadiness(patternSnapshot);
        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Generate Recommendations",
            patternSnapshot.RecommendedPatterns.Count,
            recommendationReadiness.Detail));

        var recommendationFeedback = _recommendationFeedbackService.BuildSnapshot(recommendationReadiness, adaptiveConfidence);
        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Capture Recommendation Feedback",
            recommendationFeedback.FeedbackEventCount,
            recommendationFeedback.Summary));

        events.Add(new RecoveryKnowledgeOrchestrationEvent
        {
            EventType = "RecommendationFeedbackUpdated",
            Detail = recommendationFeedback.Summary,
            PrimaryCount = recommendationFeedback.FeedbackEventCount,
            SecondaryCount = recommendationFeedback.RejectedCount
        });

        var oneClickPreparation = BuildOneClickPreparation(commercialResolutionWorkspace);
        var oneClickLearning = _oneClickLearningService.BuildSnapshot(oneClickPreparation, recommendationFeedback, adaptiveConfidence);
        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Update One Click Learning",
            oneClickLearning.PreparedOperationCount,
            oneClickLearning.Summary));

        events.Add(new RecoveryKnowledgeOrchestrationEvent
        {
            EventType = "OneClickLearningUpdated",
            Detail = oneClickLearning.Summary,
            PrimaryCount = oneClickLearning.TrustedLearningCandidateCount,
            SecondaryCount = oneClickLearning.OutcomeEventCount
        });

        var qualityGate = BuildQualityGate(knowledgeBase, learningSnapshot, patternSnapshot, recommendationReadiness, adaptiveConfidence, recommendationFeedback, oneClickLearning);
        phases.Add(RecoveryKnowledgeOrchestrationPhase.Completed(
            "Validate Knowledge",
            qualityGate.BlockingIssueCount,
            qualityGate.Summary));

        var snapshot = new RecoveryKnowledgeOrchestrationSnapshot
        {
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = DateTime.UtcNow,
            RoutePath = FirstNonEmpty(knowledgeBase.RoutePath, learningSnapshot.RoutePath, patternSnapshot.RoutePath),
            KnowledgeBase = knowledgeBase,
            LearningSnapshot = learningSnapshot,
            PatternSnapshot = patternSnapshot,
            AdaptiveConfidence = adaptiveConfidence,
            RecommendationReadiness = recommendationReadiness,
            RecommendationFeedback = recommendationFeedback,
            OneClickLearning = oneClickLearning,
            QualityGate = qualityGate,
            Phases = phases,
            Events = events,
            OrchestrationStatus = BuildOrchestrationStatus(qualityGate, recommendationReadiness, adaptiveConfidence, recommendationFeedback, oneClickLearning),
            NextAction = BuildNextAction(qualityGate, recommendationReadiness, patternSnapshot, adaptiveConfidence, recommendationFeedback, oneClickLearning)
        };

        snapshot.DurationMilliseconds = Math.Max(0, (int)Math.Round((snapshot.CompletedAtUtc - snapshot.StartedAtUtc).TotalMilliseconds));
        SaveSnapshot(snapshot);
        return snapshot;
    }

    public RecoveryKnowledgeOrchestrationSnapshot LoadLastSnapshot()
    {
        if (!File.Exists(_storagePath))
        {
            return RecoveryKnowledgeOrchestrationSnapshot.Empty;
        }

        try
        {
            var json = File.ReadAllText(_storagePath);
            return JsonSerializer.Deserialize<RecoveryKnowledgeOrchestrationSnapshot>(json) ?? RecoveryKnowledgeOrchestrationSnapshot.Empty;
        }
        catch
        {
            return RecoveryKnowledgeOrchestrationSnapshot.Empty;
        }
    }

    public void Reset()
    {
        if (File.Exists(_storagePath))
        {
            File.Delete(_storagePath);
        }
    }

    private void SaveSnapshot(RecoveryKnowledgeOrchestrationSnapshot snapshot)
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_storagePath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static RecoveryRecommendationReadiness BuildRecommendationReadiness(ResolutionPatternEngineSnapshot patternSnapshot)
    {
        var recommended = patternSnapshot.RecommendedPatterns
            .OrderByDescending(x => x.ReuseScore)
            .ThenByDescending(x => x.SuccessRate)
            .Take(25)
            .ToList();

        var reusable = recommended.Count(x => x.PatternStatus.Equals("Reusable", StringComparison.OrdinalIgnoreCase));
        var review = recommended.Count(x => x.PatternStatus.Equals("Needs review", StringComparison.OrdinalIgnoreCase));
        var averageScore = recommended.Count == 0 ? 0 : recommended.Average(x => x.ReuseScore);

        return new RecoveryRecommendationReadiness
        {
            CandidateCount = recommended.Count,
            ReusableCandidateCount = reusable,
            ReviewCandidateCount = review,
            AverageRecommendationScore = averageScore,
            ReadinessStatus = recommended.Count == 0
                ? "Waiting for knowledge"
                : reusable > 0 && averageScore >= 0.75
                    ? "Ready for operator review"
                    : averageScore >= 0.55
                        ? "Candidate recommendations available"
                        : "Learning required",
            Detail = recommended.Count == 0
                ? "No reusable recommendation candidates are available yet. Run more recovery captures to build learning evidence."
                : $"Prepared {recommended.Count:N0} recommendation candidate(s), {reusable:N0} reusable, average score {averageScore:P0}.",
            Recommendations = recommended.Select(RecoveryKnowledgeRecommendation.FromPattern).ToList()
        };
    }

    private static RecoveryKnowledgeQualityGate BuildQualityGate(
        RecoveryKnowledgeBase knowledgeBase,
        RecoveryKnowledgeLearningSnapshot learningSnapshot,
        ResolutionPatternEngineSnapshot patternSnapshot,
        RecoveryRecommendationReadiness recommendationReadiness,
        AdaptiveConfidenceSnapshot adaptiveConfidence,
        RecommendationFeedbackSnapshot recommendationFeedback,
        OneClickLearningSnapshot oneClickLearning)
    {
        var checks = new List<RecoveryKnowledgeQualityCheck>
        {
            RecoveryKnowledgeQualityCheck.FromCondition(
                "Knowledge capture",
                knowledgeBase.ProblemCount > 0 || knowledgeBase.ResolutionCount > 0,
                knowledgeBase.ProblemCount,
                "At least one current problem or resolution should be available before recommendations are trusted."),
            RecoveryKnowledgeQualityCheck.FromCondition(
                "Learning store",
                learningSnapshot.LearnedProblemCount > 0,
                learningSnapshot.LearnedProblemCount,
                "The learning store needs captured problem profiles."),
            RecoveryKnowledgeQualityCheck.FromCondition(
                "Pattern engine",
                patternSnapshot.PatternCount > 0,
                patternSnapshot.PatternCount,
                "Resolution patterns are required before adaptive recommendations can be reused."),
            RecoveryKnowledgeQualityCheck.FromCondition(
                "Recommendation readiness",
                recommendationReadiness.CandidateCount > 0,
                recommendationReadiness.CandidateCount,
                "No recommendation candidates were produced by the pattern engine."),
            RecoveryKnowledgeQualityCheck.FromCondition(
                "Adaptive confidence",
                adaptiveConfidence.PatternCount == 0 || adaptiveConfidence.AverageCalibratedConfidence >= 0.45,
                adaptiveConfidence.PatternCount,
                "Adaptive confidence must either wait for patterns or keep average calibrated confidence above the low-trust threshold."),
            RecoveryKnowledgeQualityCheck.FromCondition(
                "Manual safety gate",
                patternSnapshot.ReviewPatternCount == 0 || patternSnapshot.ReusablePatternCount > 0,
                patternSnapshot.ReviewPatternCount,
                "Patterns that need review are allowed, but at least one reusable pattern is required for high-trust automation."),
            RecoveryKnowledgeQualityCheck.FromCondition(
                "Recommendation feedback",
                recommendationFeedback.RecommendationCount == 0 || !recommendationFeedback.Status.Equals("Review rejected recommendations", StringComparison.OrdinalIgnoreCase),
                recommendationFeedback.FeedbackEventCount,
                "Rejected operator feedback is allowed, but must be reviewed before promoting recommendations to trusted automation."),
            RecoveryKnowledgeQualityCheck.FromCondition(
                "One Click learning",
                oneClickLearning.PreparedOperationCount == 0 || !oneClickLearning.Status.Equals("Outcome review required", StringComparison.OrdinalIgnoreCase),
                oneClickLearning.PreparedOperationCount,
                "One Click learning can observe prepared operations, but failed outcomes must be reviewed before trusted automation.")
        };

        var blocking = checks.Count(x => !x.Passed);
        var warning = checks.Count(x => x.Passed && x.Value == 0);

        return new RecoveryKnowledgeQualityGate
        {
            Checks = checks,
            BlockingIssueCount = blocking,
            WarningCount = warning,
            GateStatus = blocking == 0 ? "Passed" : blocking <= 2 ? "Review" : "Blocked",
            Summary = blocking == 0
                ? "RC25.10 Knowledge Orchestrator quality gate passed. Knowledge, learning, patterns, adaptive confidence, feedback and One Click learning are connected."
                : $"RC25.10 Knowledge Orchestrator found {blocking:N0} quality gate issue(s). Continue learning before trusted One Click automation."
        };
    }

    private static string BuildOrchestrationStatus(RecoveryKnowledgeQualityGate qualityGate, RecoveryRecommendationReadiness recommendationReadiness, AdaptiveConfidenceSnapshot adaptiveConfidence, RecommendationFeedbackSnapshot recommendationFeedback, OneClickLearningSnapshot oneClickLearning)
    {
        if (oneClickLearning.Status.Equals("Outcome review required", StringComparison.OrdinalIgnoreCase))
        {
            return "One Click outcome review required";
        }

        if (recommendationFeedback.Status.Equals("Review rejected recommendations", StringComparison.OrdinalIgnoreCase))
        {
            return "Feedback review required";
        }

        if (adaptiveConfidence.Status.Equals("Review required", StringComparison.OrdinalIgnoreCase))
        {
            return "Adaptive review required";
        }

        if (qualityGate.GateStatus.Equals("Passed", StringComparison.OrdinalIgnoreCase) && recommendationReadiness.CandidateCount > 0 && oneClickLearning.TrustedLearningCandidateCount > 0)
        {
            return "One Click learning operational";
        }

        if (qualityGate.GateStatus.Equals("Passed", StringComparison.OrdinalIgnoreCase) && recommendationReadiness.CandidateCount > 0)
        {
            return "Operational";
        }

        if (qualityGate.GateStatus.Equals("Blocked", StringComparison.OrdinalIgnoreCase))
        {
            return "Learning required";
        }

        return "Review required";
    }

    private static string BuildNextAction(
        RecoveryKnowledgeQualityGate qualityGate,
        RecoveryRecommendationReadiness recommendationReadiness,
        ResolutionPatternEngineSnapshot patternSnapshot,
        AdaptiveConfidenceSnapshot adaptiveConfidence,
        RecommendationFeedbackSnapshot recommendationFeedback,
        OneClickLearningSnapshot oneClickLearning)
    {
        if (oneClickLearning.Status.Equals("Outcome review required", StringComparison.OrdinalIgnoreCase))
        {
            return "Review failed One Click outcomes before using them as trusted learning signals.";
        }

        if (recommendationFeedback.Status.Equals("Review rejected recommendations", StringComparison.OrdinalIgnoreCase))
        {
            return "Review rejected recommendation feedback before promoting this knowledge to trusted recovery automation.";
        }

        if (qualityGate.BlockingIssueCount > 0)
        {
            return "Run additional route/scenario recovery analysis so the knowledge base can collect more evidence.";
        }

        if (recommendationReadiness.ReusableCandidateCount == 0)
        {
            return "Collect more successful recovery results before enabling One-Click learning integration.";
        }

        if (adaptiveConfidence.ReviewPatternCount > adaptiveConfidence.TrustedPatternCount)
        {
            return "Review declining or low-stability adaptive confidence records before promoting patterns to trusted recovery knowledge.";
        }

        if (patternSnapshot.ReviewPatternCount > 0)
        {
            return "Review lower-confidence patterns before promoting them to trusted recovery knowledge.";
        }

        if (oneClickLearning.TrustedLearningCandidateCount == 0 && oneClickLearning.PreparedOperationCount > 0)
        {
            return "Capture successful dry-run or operator-approved One Click outcomes to promote learning candidates.";
        }

        return "Knowledge platform is ready for RC26: AI Intelligence Platform integration.";
    }

    private static OneClickRecoveryPreparationSummary BuildOneClickPreparation(CommercialResolutionWorkspaceSummary? commercialResolutionWorkspace)
    {
        if (commercialResolutionWorkspace is null || commercialResolutionWorkspace == CommercialResolutionWorkspaceSummary.Empty)
        {
            return OneClickRecoveryPreparationSummary.Empty;
        }

        return new OneClickRecoveryPreparationService().Build(commercialResolutionWorkspace);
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
            "RecoveryKnowledgeOrchestrator_RC25_10.json");
    }
}

public sealed class RecoveryKnowledgeOrchestrationSnapshot
{
    public static RecoveryKnowledgeOrchestrationSnapshot Empty { get; } = new()
    {
        OrchestrationStatus = "Waiting for recovery data",
        NextAction = "Run recovery analysis to populate the Knowledge Orchestrator.",
        KnowledgeBase = RecoveryKnowledgeBase.Empty,
        LearningSnapshot = new RecoveryKnowledgeLearningSnapshot(),
        PatternSnapshot = ResolutionPatternEngineSnapshot.Empty,
        AdaptiveConfidence = AdaptiveConfidenceSnapshot.Empty,
        RecommendationReadiness = RecoveryRecommendationReadiness.Empty,
        RecommendationFeedback = RecommendationFeedbackSnapshot.Empty,
        OneClickLearning = OneClickLearningSnapshot.Empty,
        QualityGate = RecoveryKnowledgeQualityGate.Empty
    };

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
    public int DurationMilliseconds { get; set; }
    public string RoutePath { get; set; } = string.Empty;
    public string OrchestrationStatus { get; set; } = "Waiting";
    public string NextAction { get; set; } = string.Empty;
    public RecoveryKnowledgeBase KnowledgeBase { get; set; } = RecoveryKnowledgeBase.Empty;
    public RecoveryKnowledgeLearningSnapshot LearningSnapshot { get; set; } = new();
    public ResolutionPatternEngineSnapshot PatternSnapshot { get; set; } = ResolutionPatternEngineSnapshot.Empty;
    public AdaptiveConfidenceSnapshot AdaptiveConfidence { get; set; } = AdaptiveConfidenceSnapshot.Empty;
    public RecoveryRecommendationReadiness RecommendationReadiness { get; set; } = RecoveryRecommendationReadiness.Empty;
    public RecommendationFeedbackSnapshot RecommendationFeedback { get; set; } = RecommendationFeedbackSnapshot.Empty;
    public OneClickLearningSnapshot OneClickLearning { get; set; } = OneClickLearningSnapshot.Empty;
    public RecoveryKnowledgeQualityGate QualityGate { get; set; } = RecoveryKnowledgeQualityGate.Empty;
    public List<RecoveryKnowledgeOrchestrationPhase> Phases { get; set; } = new();
    public List<RecoveryKnowledgeOrchestrationEvent> Events { get; set; } = new();
    public string Summary => BuildSummary();

    private string BuildSummary()
    {
        if (Phases.Count == 0)
        {
            return "RC25.6 Knowledge Orchestrator is ready and waiting for recovery data.";
        }

        return $"RC25.10 Knowledge Orchestrator completed {Phases.Count:N0} phase(s), status: {OrchestrationStatus}, recommendation candidates: {RecommendationReadiness.CandidateCount:N0}, calibrated patterns: {AdaptiveConfidence.PatternCount:N0}, feedback events: {RecommendationFeedback.FeedbackEventCount:N0}, One Click learning candidates: {OneClickLearning.TrustedLearningCandidateCount:N0}.";
    }
}

public sealed class RecoveryKnowledgeOrchestrationPhase
{
    public string PhaseName { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public int ItemCount { get; set; }
    public string Detail { get; set; } = string.Empty;
    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
    public string DisplayTitle => PhaseName + " • " + Status;

    public static RecoveryKnowledgeOrchestrationPhase Completed(string phaseName, int itemCount, string detail)
    {
        return new RecoveryKnowledgeOrchestrationPhase
        {
            PhaseName = phaseName,
            Status = "Completed",
            ItemCount = itemCount,
            Detail = detail,
            CompletedAtUtc = DateTime.UtcNow
        };
    }
}

public sealed class RecoveryKnowledgeOrchestrationEvent
{
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
    public string EventType { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public int PrimaryCount { get; set; }
    public int SecondaryCount { get; set; }
    public string DisplayTitle => EventType + " • " + PrimaryCount.ToString("N0");

    public static RecoveryKnowledgeOrchestrationEvent KnowledgeAdded(int problemCount, string detail)
    {
        return new RecoveryKnowledgeOrchestrationEvent
        {
            EventType = "KnowledgeAdded",
            Detail = detail,
            PrimaryCount = problemCount
        };
    }

    public static RecoveryKnowledgeOrchestrationEvent LearningCompleted(int successCount, int failureCount, string detail)
    {
        return new RecoveryKnowledgeOrchestrationEvent
        {
            EventType = "LearningCompleted",
            Detail = detail,
            PrimaryCount = successCount,
            SecondaryCount = failureCount
        };
    }

    public static RecoveryKnowledgeOrchestrationEvent PatternsUpdated(int patternCount, int reusablePatternCount, string detail)
    {
        return new RecoveryKnowledgeOrchestrationEvent
        {
            EventType = "PatternUpdated",
            Detail = detail,
            PrimaryCount = patternCount,
            SecondaryCount = reusablePatternCount
        };
    }
}

public sealed class RecoveryRecommendationReadiness
{
    public static RecoveryRecommendationReadiness Empty { get; } = new()
    {
        ReadinessStatus = "Waiting for knowledge",
        Detail = "No recommendation readiness snapshot has been generated yet."
    };

    public string ReadinessStatus { get; set; } = "Waiting";
    public string Detail { get; set; } = string.Empty;
    public int CandidateCount { get; set; }
    public int ReusableCandidateCount { get; set; }
    public int ReviewCandidateCount { get; set; }
    public double AverageRecommendationScore { get; set; }
    public List<RecoveryKnowledgeRecommendation> Recommendations { get; set; } = new();
}

public sealed class RecoveryKnowledgeRecommendation
{
    public string RecommendationId { get; set; } = string.Empty;
    public string ProblemSignature { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public double RecommendationScore { get; set; }
    public string RecommendationStatus { get; set; } = "Observed";
    public string EvidenceSummary { get; set; } = string.Empty;
    public string DisplayTitle => RecommendationStatus + " • " + ProblemSignature;

    public static RecoveryKnowledgeRecommendation FromPattern(IntelligentResolutionPattern pattern)
    {
        return new RecoveryKnowledgeRecommendation
        {
            RecommendationId = pattern.Id,
            ProblemSignature = pattern.ProblemSignature,
            RecommendedAction = string.IsNullOrWhiteSpace(pattern.SuggestedAction)
                ? "Review learned resolution candidate."
                : pattern.SuggestedAction,
            SuggestedProvider = pattern.SuggestedProvider,
            SuggestedProduct = pattern.SuggestedProduct,
            SuggestedBlueprint = pattern.SuggestedBlueprint,
            RecommendationScore = pattern.ReuseScore,
            RecommendationStatus = pattern.PatternStatus,
            EvidenceSummary = pattern.EvidenceSummary
        };
    }
}

public sealed class RecoveryKnowledgeQualityGate
{
    public static RecoveryKnowledgeQualityGate Empty { get; } = new()
    {
        GateStatus = "Waiting",
        Summary = "No quality gate has been generated yet."
    };

    public string GateStatus { get; set; } = "Waiting";
    public string Summary { get; set; } = string.Empty;
    public int BlockingIssueCount { get; set; }
    public int WarningCount { get; set; }
    public List<RecoveryKnowledgeQualityCheck> Checks { get; set; } = new();
}

public sealed class RecoveryKnowledgeQualityCheck
{
    public string CheckName { get; set; } = string.Empty;
    public bool Passed { get; set; }
    public int Value { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string Status => Passed ? "Passed" : "Review";
    public string DisplayTitle => CheckName + " • " + Status;

    public static RecoveryKnowledgeQualityCheck FromCondition(string checkName, bool passed, int value, string detail)
    {
        return new RecoveryKnowledgeQualityCheck
        {
            CheckName = checkName,
            Passed = passed,
            Value = value,
            Detail = detail
        };
    }
}
