using System.Collections.Generic;
using System.Collections.ObjectModel;
using RailWorksStudio.Core.Application;

namespace RailWorksStudio.App.ViewModels;

/// <summary>
/// RC25.1 ViewModel prepared for future visualization of the internal Recovery Knowledge Base.
/// It has no WinUI/UWP dependencies and is safe for classic WPF binding in .NET 8.
/// </summary>
public sealed class RecoveryKnowledgeBaseViewModel : ViewModelBase
{
    private readonly RecoveryKnowledgeOrchestratorService _orchestratorService = new();

    public ObservableCollection<RecoveryKnowledgeProblem> Problems { get; } = new();
    public ObservableCollection<RecoveryKnowledgeResolution> Resolutions { get; } = new();
    public ObservableCollection<RecoveryKnowledgeSource> Sources { get; } = new();
    public ObservableCollection<RecoveryKnowledgePattern> LearnedPatterns { get; } = new();
    public ObservableCollection<RecoveryKnowledgeLearningSignal> LearningSignals { get; } = new();
    public ObservableCollection<IntelligentResolutionPattern> IntelligentResolutionPatterns { get; } = new();
    public ObservableCollection<IntelligentResolutionPattern> RecommendedResolutionPatterns { get; } = new();
    public ObservableCollection<RecoveryKnowledgeOrchestrationPhase> OrchestrationPhases { get; } = new();
    public ObservableCollection<RecoveryKnowledgeOrchestrationEvent> OrchestrationEvents { get; } = new();
    public ObservableCollection<RecoveryKnowledgeRecommendation> OrchestratedRecommendations { get; } = new();
    public ObservableCollection<RecoveryKnowledgeQualityCheck> KnowledgeQualityChecks { get; } = new();
    public ObservableCollection<AdaptiveConfidenceRecord> AdaptiveConfidenceRecords { get; } = new();
    public ObservableCollection<RecommendationFeedbackItem> RecommendationFeedbackItems { get; } = new();
    public ObservableCollection<RecommendationFeedbackEvent> RecommendationFeedbackEvents { get; } = new();
    public ObservableCollection<OneClickLearningItem> OneClickLearningItems { get; } = new();
    public ObservableCollection<OneClickLearningOutcomeEvent> OneClickLearningOutcomes { get; } = new();

    public string Title => "Recovery Knowledge Base";
    public string Summary { get; private set; } = RecoveryKnowledgeBase.Empty.Summary;
    public int ProblemCount { get; private set; }
    public int ResolutionCount { get; private set; }
    public int SuccessfulResolutionCount { get; private set; }
    public double AverageConfidence { get; private set; }
    public int LearnedProblemCount { get; private set; }
    public int LearnedSuccessCount { get; private set; }
    public int LearnedFailureCount { get; private set; }
    public double AverageLearnedConfidence { get; private set; }
    public string LearningSummary { get; private set; } = "RC25.2 Learning layer is ready.";
    public string PatternEngineSummary { get; private set; } = "RC25.3 Resolution Pattern Engine is ready.";
    public int ResolutionPatternCount { get; private set; }
    public int ReusableResolutionPatternCount { get; private set; }
    public int ReviewResolutionPatternCount { get; private set; }
    public double AveragePatternReuseScore { get; private set; }
    public string OrchestratorSummary { get; private set; } = "RC25.6 Knowledge Orchestrator is ready.";
    public string OrchestrationStatus { get; private set; } = "Waiting";
    public string OrchestratorNextAction { get; private set; } = string.Empty;
    public string RecommendationReadinessStatus { get; private set; } = "Waiting";
    public int OrchestratedRecommendationCount { get; private set; }
    public int KnowledgeQualityBlockingIssueCount { get; private set; }
    public int KnowledgeQualityWarningCount { get; private set; }
    public string AdaptiveConfidenceSummary { get; private set; } = "RC25.8 Adaptive Confidence is ready.";
    public string AdaptiveConfidenceStatus { get; private set; } = "Waiting";
    public int AdaptiveConfidencePatternCount { get; private set; }
    public int AdaptiveTrustedPatternCount { get; private set; }
    public int AdaptiveReviewPatternCount { get; private set; }
    public int AdaptiveImprovingPatternCount { get; private set; }
    public int AdaptiveDecliningPatternCount { get; private set; }
    public double AverageAdaptiveConfidence { get; private set; }
    public double AverageAdaptiveStabilityScore { get; private set; }
    public string RecommendationFeedbackSummary { get; private set; } = "RC25.9 Recommendation Feedback is ready.";
    public string RecommendationFeedbackStatus { get; private set; } = "Waiting";
    public int RecommendationFeedbackEventCount { get; private set; }
    public int RecommendationFeedbackAcceptedCount { get; private set; }
    public int RecommendationFeedbackRejectedCount { get; private set; }
    public int RecommendationFeedbackAppliedCount { get; private set; }
    public int RecommendationFeedbackIgnoredCount { get; private set; }
    public double RecommendationFeedbackCoverage { get; private set; }
    public double AverageFeedbackAdjustedScore { get; private set; }
    public string OneClickLearningSummary { get; private set; } = "RC25.10 One Click Learning is ready.";
    public string OneClickLearningStatus { get; private set; } = "Waiting";
    public int OneClickPreparedOperationCount { get; private set; }
    public int OneClickTrustedLearningCandidateCount { get; private set; }
    public int OneClickReviewLearningCandidateCount { get; private set; }
    public int OneClickOutcomeEventCount { get; private set; }
    public int OneClickSuccessOutcomeCount { get; private set; }
    public int OneClickFailureOutcomeCount { get; private set; }
    public int OneClickFeedbackLinkedCount { get; private set; }
    public int OneClickConfidenceLinkedCount { get; private set; }
    public double AverageOneClickLearningScore { get; private set; }

    public void Refresh(
        MissingAssetResolutionSummary? missingAssetResolution,
        CommercialResolutionWorkspaceSummary? commercialResolutionWorkspace,
        ResolutionValidationSummary? resolutionValidation,
        AssetResolutionCommercialFreezeSummary? commercialFreeze)
    {
        var orchestrationSnapshot = _orchestratorService.Orchestrate(
            missingAssetResolution,
            commercialResolutionWorkspace,
            resolutionValidation,
            commercialFreeze);

        var knowledgeBase = orchestrationSnapshot.KnowledgeBase;
        Summary = knowledgeBase.Summary;
        ProblemCount = knowledgeBase.ProblemCount;
        ResolutionCount = knowledgeBase.ResolutionCount;
        SuccessfulResolutionCount = knowledgeBase.SuccessfulResolutionCount;
        AverageConfidence = knowledgeBase.AverageConfidence;
        Replace(Problems, knowledgeBase.Problems);
        Replace(Resolutions, knowledgeBase.Resolutions);
        Replace(Sources, knowledgeBase.Sources);

        var learningSnapshot = orchestrationSnapshot.LearningSnapshot;
        LearnedProblemCount = learningSnapshot.LearnedProblemCount;
        LearnedSuccessCount = learningSnapshot.LearnedSuccessCount;
        LearnedFailureCount = learningSnapshot.LearnedFailureCount;
        AverageLearnedConfidence = learningSnapshot.AverageLearnedConfidence;
        LearningSummary = learningSnapshot.Summary;
        Replace(LearnedPatterns, learningSnapshot.Patterns);
        Replace(LearningSignals, learningSnapshot.Signals);

        var patternSnapshot = orchestrationSnapshot.PatternSnapshot;
        PatternEngineSummary = patternSnapshot.Summary;
        ResolutionPatternCount = patternSnapshot.PatternCount;
        ReusableResolutionPatternCount = patternSnapshot.ReusablePatternCount;
        ReviewResolutionPatternCount = patternSnapshot.ReviewPatternCount;
        AveragePatternReuseScore = patternSnapshot.AverageReuseScore;
        Replace(IntelligentResolutionPatterns, patternSnapshot.Patterns);
        Replace(RecommendedResolutionPatterns, patternSnapshot.RecommendedPatterns);

        var adaptiveConfidence = orchestrationSnapshot.AdaptiveConfidence;
        AdaptiveConfidenceSummary = adaptiveConfidence.Summary;
        AdaptiveConfidenceStatus = adaptiveConfidence.Status;
        AdaptiveConfidencePatternCount = adaptiveConfidence.PatternCount;
        AdaptiveTrustedPatternCount = adaptiveConfidence.TrustedPatternCount;
        AdaptiveReviewPatternCount = adaptiveConfidence.ReviewPatternCount;
        AdaptiveImprovingPatternCount = adaptiveConfidence.ImprovingCount;
        AdaptiveDecliningPatternCount = adaptiveConfidence.DecliningCount;
        AverageAdaptiveConfidence = adaptiveConfidence.AverageCalibratedConfidence;
        AverageAdaptiveStabilityScore = adaptiveConfidence.AverageStabilityScore;
        Replace(AdaptiveConfidenceRecords, adaptiveConfidence.Records);

        var recommendationFeedback = orchestrationSnapshot.RecommendationFeedback;
        RecommendationFeedbackSummary = recommendationFeedback.Summary;
        RecommendationFeedbackStatus = recommendationFeedback.Status;
        RecommendationFeedbackEventCount = recommendationFeedback.FeedbackEventCount;
        RecommendationFeedbackAcceptedCount = recommendationFeedback.AcceptedCount;
        RecommendationFeedbackRejectedCount = recommendationFeedback.RejectedCount;
        RecommendationFeedbackAppliedCount = recommendationFeedback.AppliedCount;
        RecommendationFeedbackIgnoredCount = recommendationFeedback.IgnoredCount;
        RecommendationFeedbackCoverage = recommendationFeedback.FeedbackCoverage;
        AverageFeedbackAdjustedScore = recommendationFeedback.AverageFeedbackAdjustedScore;
        Replace(RecommendationFeedbackItems, recommendationFeedback.Items);
        Replace(RecommendationFeedbackEvents, recommendationFeedback.RecentEvents);

        var oneClickLearning = orchestrationSnapshot.OneClickLearning;
        OneClickLearningSummary = oneClickLearning.Summary;
        OneClickLearningStatus = oneClickLearning.Status;
        OneClickPreparedOperationCount = oneClickLearning.PreparedOperationCount;
        OneClickTrustedLearningCandidateCount = oneClickLearning.TrustedLearningCandidateCount;
        OneClickReviewLearningCandidateCount = oneClickLearning.ReviewLearningCandidateCount;
        OneClickOutcomeEventCount = oneClickLearning.OutcomeEventCount;
        OneClickSuccessOutcomeCount = oneClickLearning.SuccessOutcomeCount;
        OneClickFailureOutcomeCount = oneClickLearning.FailureOutcomeCount;
        OneClickFeedbackLinkedCount = oneClickLearning.FeedbackLinkedCount;
        OneClickConfidenceLinkedCount = oneClickLearning.ConfidenceLinkedCount;
        AverageOneClickLearningScore = oneClickLearning.AverageLearningScore;
        Replace(OneClickLearningItems, oneClickLearning.Items);
        Replace(OneClickLearningOutcomes, oneClickLearning.RecentOutcomes);

        OrchestratorSummary = orchestrationSnapshot.Summary;
        OrchestrationStatus = orchestrationSnapshot.OrchestrationStatus;
        OrchestratorNextAction = orchestrationSnapshot.NextAction;
        RecommendationReadinessStatus = orchestrationSnapshot.RecommendationReadiness.ReadinessStatus;
        OrchestratedRecommendationCount = orchestrationSnapshot.RecommendationReadiness.CandidateCount;
        KnowledgeQualityBlockingIssueCount = orchestrationSnapshot.QualityGate.BlockingIssueCount;
        KnowledgeQualityWarningCount = orchestrationSnapshot.QualityGate.WarningCount;
        Replace(OrchestrationPhases, orchestrationSnapshot.Phases);
        Replace(OrchestrationEvents, orchestrationSnapshot.Events);
        Replace(OrchestratedRecommendations, orchestrationSnapshot.RecommendationReadiness.Recommendations);
        Replace(KnowledgeQualityChecks, orchestrationSnapshot.QualityGate.Checks);

        OnAllPropertiesChanged();
    }

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> values)
    {
        collection.Clear();
        foreach (var value in values)
        {
            collection.Add(value);
        }
    }
}
