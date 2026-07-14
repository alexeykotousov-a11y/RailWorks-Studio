using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RailWorksStudio.App.ViewModels;
using RailWorksStudio.Core.Application;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.App;

public class MainViewModel : ViewModelBase
{
    private const int UiBatchSize = 180;

    public void RefreshBindings() => OnAllPropertiesChanged();
    private readonly RouteAssetScannerReal _scanner = new();
    private readonly IntelligentMissingAssetResolver _resolver = new();
    private readonly CommercialReportEngine _reportEngine = new();
    private readonly MissingAssetPackageEngine _packageEngine = new();
    private readonly FullBlueprintReferenceEngine _referenceEngine = new();
    private readonly SmartInstallPlannerService _installPlanner = new();
    private readonly AssetPackageRecognitionService _packageRecognition = new();
    private readonly OneClickAssetInstallerService _oneClickInstaller = new();
    private readonly AssetConflictDetectorService _conflictDetector = new();
    private readonly AssetRepairEngineService _repairEngine = new();
    private readonly AssetManagerPlatformService _assetManager = new();
    private readonly AssetIntelligenceEngineService _assetIntelligence = new();
    private readonly OneClickAutoRepairAiService _autoRepairAi = new();
    private readonly RouteOptimizerService _routeOptimizer = new();
    private readonly AssetPackageBuilderService _assetPackageBuilder = new();
    private readonly AssetLibraryManagementPlatformService _libraryManagement = new();
    private readonly IntelligentAssetRecoveryPlatformService _recoveryPlatform = new();
    private readonly AutomaticRecoveryEngineService _automaticRecoveryEngine = new();
    private readonly RecoveryValidationReportService _recoveryValidation = new();
    private readonly RecoverySessionManagerService _recoverySessionManager = new();
    private readonly RecoveryIntegrityGuardService _recoveryIntegrityGuard = new();
    private readonly RecoveryRollbackManagerService _recoveryRollbackManager = new();
    private readonly RecoveryReleaseFreezeService _releaseFreeze = new();
    private readonly CommercialRecoveryWorkspaceService _commercialRecoveryWorkspace = new();
    private readonly GuidedRecoveryAssistantService _guidedRecoveryAssistant = new();
    private readonly CommercialUxPolishOverviewService _commercialUxOverview = new();
    private readonly RecoveryCommandCenterService _recoveryCommandCenter = new();
    private readonly RecoveryWorkflowAutomationService _workflowAutomation = new();
    private readonly RecoveryPresetProfileService _presetProfiles = new();
    private readonly RecoveryClientReportExportService _clientReportExport = new();
    private readonly RecoveryQualityGateAuditService _qualityGateAudit = new();
    private readonly RecoveryReleaseReadinessCenterService _releaseReadinessCenter = new();
    private readonly AiAssetRecoveryCoreService _aiRecoveryCore = new();
    private readonly IntelligentAssetResolverService _intelligentAssetResolver = new();
    private readonly DependencyGraphEngineService _dependencyGraphEngine = new();
    private readonly DependencyGraphWorkspaceService _dependencyGraphWorkspaceService = new();
    private readonly DependencyImpactAnalysisService _dependencyImpactAnalysisService = new();
    private readonly DependencyPathExplorerService _dependencyPathExplorerService = new();
    private readonly DependencyResolutionPlanService _dependencyResolutionPlanService = new();
    private readonly DependencyValidationGateService _dependencyValidationGateService = new();
    private readonly DependencyOperatorBriefingService _dependencyOperatorBriefingService = new();
    private readonly DependencyIntelligenceFreezeService _dependencyIntelligenceFreezeService = new();
    private readonly IntelligentReplacementRecommendationEngineService _replacementRecommendationEngine = new();
    public IntelligentReplacementRecommendationSummary ReplacementRecommendationSummary { get; private set; } = new();
    public int ReplacementRecommendedCount { get; private set; }
    public int ReplacementStrongCandidateCount { get; private set; }
    public int ReplacementProbableCandidateCount { get; private set; }
    public int ReplacementReviewCandidateCount { get; private set; }
    public int ReplacementNoCandidateCount { get; private set; }
    public int ReplacementReadinessScore { get; private set; }
    public string ReplacementCommercialStatus { get; private set; } = string.Empty;
    public string ReplacementSummaryText { get; private set; } = string.Empty;
    private int _assetRestoreSessionNumber;

    public ObservableCollection<AssetItem> MissingAssets { get; } = new();
    public ObservableCollection<AssetResolverCandidate> AssetResolverCandidates { get; } = new();
    public ObservableCollection<AssetResolverPlanItem> AssetResolverPlanItems { get; } = new();
    public ObservableCollection<AssetRecoveryOperation> AssetRecoveryOperations { get; } = new();
    public ObservableCollection<AssetRecoveryConflictReviewItem> AssetRecoveryConflictReview { get; } = new();
    public ObservableCollection<AssetRestoreExecutionLogItem> AssetRestoreExecutionLog { get; } = new();
    public ObservableCollection<AssetRestoreSessionHistoryItem> AssetRestoreSessionHistory { get; } = new();
    public ObservableCollection<AssetRestoreAuditTrailItem> AssetRestoreAuditTrail { get; } = new();
    public ObservableCollection<AssetRestoreVerificationItem> AssetRestoreVerificationItems { get; } = new();
    public ObservableCollection<AssetRestoreRecommendationItem> AssetRestoreRecommendations { get; } = new();
    public ObservableCollection<GuidedAssetRestoreWizardStep> GuidedAssetRestoreWizardSteps { get; } = new();
    public ObservableCollection<AssetResolverQualityMetric> AssetResolverQualityMetrics { get; } = new();
    public ObservableCollection<OneClickRestoreReadinessGateCheck> OneClickRestoreReadinessGateChecks { get; } = new();
    public ObservableCollection<CommercialRestoreCenterDecisionItem> CommercialRestoreCenterDecisions { get; } = new();
    public ObservableCollection<AssetFixSuggestion> Fixes { get; } = new();
    public ObservableCollection<BlueprintReferenceNode> DependencyRoots { get; } = new();
    public ObservableCollection<DependencyGraphNode> DependencyGraphNodes { get; } = new();
    public ObservableCollection<DependencyGraphEdge> DependencyGraphEdges { get; } = new();
    public ObservableCollection<DependencyGraphKindSummaryItem> DependencyGraphKindSummary { get; } = new();
    public ObservableCollection<DependencyGraphProviderSummaryItem> DependencyGraphProviderSummary { get; } = new();
    public ObservableCollection<DependencyGraphVisualizationNode> DependencyGraphVisualizationNodes { get; } = new();
    public ObservableCollection<DependencyGraphMissingReviewItem> DependencyGraphMissingReview { get; } = new();
    public ObservableCollection<DependencyProviderImpactItem> DependencyProviderImpact { get; } = new();
    public ObservableCollection<DependencyCriticalNodeItem> DependencyCriticalNodes { get; } = new();
    public ObservableCollection<DependencyBlockerItem> DependencyBlockers { get; } = new();
    public ObservableCollection<DependencyBlockedPathItem> DependencyBlockedPaths { get; } = new();
    public ObservableCollection<DependencySourceCoverageItem> DependencySourceCoverage { get; } = new();
    public ObservableCollection<DependencyEdgeFlowItem> DependencyEdgeFlow { get; } = new();
    public ObservableCollection<DependencyResolutionPlanItem> DependencyResolutionPlanItems { get; } = new();
    public ObservableCollection<DependencyProviderResolutionAction> DependencyProviderResolutionActions { get; } = new();
    public ObservableCollection<DependencyProductResolutionAction> DependencyProductResolutionActions { get; } = new();
    public ObservableCollection<DependencyValidationGateItem> DependencyValidationGateItems { get; } = new();
    public ObservableCollection<DependencyValidationQueueItem> DependencyValidationQueueItems { get; } = new();
    public ObservableCollection<DependencyProviderValidationGateItem> DependencyProviderValidationGateItems { get; } = new();
    public ObservableCollection<DependencyOperatorBriefingItem> DependencyOperatorBriefingItems { get; } = new();
    public ObservableCollection<DependencyProviderOperatorBriefingItem> DependencyProviderOperatorBriefingItems { get; } = new();
    public ObservableCollection<DependencyOperatorHandoffChecklistItem> DependencyOperatorHandoffChecklist { get; } = new();
    public ObservableCollection<DependencyIntelligenceModuleReadinessItem> DependencyIntelligenceModuleReadiness { get; } = new();
    public ObservableCollection<DependencyIntelligenceReleaseChecklistItem> DependencyIntelligenceReleaseChecklist { get; } = new();
    public ObservableCollection<DependencyIntelligenceFreezeRiskItem> DependencyIntelligenceFreezeRisks { get; } = new();
    public ObservableCollection<DependencyIntelligenceHandoffPackageItem> DependencyIntelligenceHandoffPackage { get; } = new();
    public ObservableCollection<InstallPlanItem> InstallPlanItems { get; } = new();
    public ObservableCollection<RecognizedPackageProduct> RecognizedPackageProducts { get; } = new();
    public ObservableCollection<AssetInstallFileItem> InstallSessionItems { get; } = new();
    public ObservableCollection<AssetConflictItem> AssetConflicts { get; } = new();
    public ObservableCollection<AssetRepairItem> AssetRepairs { get; } = new();
    public ObservableCollection<LibraryProviderNode> LibraryProviders { get; } = new();
    public ObservableCollection<BlueprintInspectorItem> BlueprintInspectorItems { get; } = new();
    public ObservableCollection<DuplicateCleanerItem> DuplicateCleanerItems { get; } = new();
    public ObservableCollection<AssetUsageItem> AssetUsageItems { get; } = new();
    public ObservableCollection<AssetGraphNode> AssetGraphNodes { get; } = new();
    public ObservableCollection<AssetDependencyTreeNode> AssetDependencyTree { get; } = new();
    public ObservableCollection<BrokenChainItem> BrokenChains { get; } = new();
    public ObservableCollection<OrphanAssetItem> OrphanAssets { get; } = new();
    public ObservableCollection<PackageIntegrityItem> PackageIntegrityItems { get; } = new();
    public ObservableCollection<SmartSearchItem> SmartSearchItems { get; } = new();
    public ObservableCollection<AutoRepairAiAction> AutoRepairAiActions { get; } = new();
    public ObservableCollection<AutoRepairAiPackagePlan> AutoRepairAiPackagePlans { get; } = new();
    public ObservableCollection<AutoRepairAiRiskItem> AutoRepairAiRisks { get; } = new();
    public ObservableCollection<RouteOptimizerUsageItem> RouteOptimizerUsage { get; } = new();
    public ObservableCollection<RouteOptimizerCandidate> RouteOptimizerCandidates { get; } = new();
    public ObservableCollection<RouteOptimizerImpactItem> RouteOptimizerImpact { get; } = new();
    public ObservableCollection<RouteOptimizerPackagePlanItem> RouteOptimizerPackagePlan { get; } = new();
    public ObservableCollection<RouteOptimizerSafetyStep> RouteOptimizerSafetyPlan { get; } = new();
    public ObservableCollection<AssetPackageFileItem> AssetPackageFiles { get; } = new();
    public ObservableCollection<AssetPackageMissingFile> AssetPackageMissingFiles { get; } = new();
    public ObservableCollection<AssetPackageGroupItem> AssetPackageGroups { get; } = new();
    public ObservableCollection<AssetPackageManifestItem> AssetPackageManifest { get; } = new();
    public ObservableCollection<AssetPackageCopyStep> AssetPackageCopyPlan { get; } = new();
    public ObservableCollection<LibraryPackageRegistryItem> LibraryPackageRegistry { get; } = new();
    public ObservableCollection<InstalledPackageDetectorItem> InstalledPackages { get; } = new();
    public ObservableCollection<LibraryBackupItem> LibraryBackups { get; } = new();
    public ObservableCollection<LibraryRestorePointItem> LibraryRestorePoints { get; } = new();
    public ObservableCollection<LibraryIntegrityMonitorItem> LibraryIntegrityIssues { get; } = new();
    public ObservableCollection<LibraryDuplicateGroupItem> LibraryDuplicateGroups { get; } = new();
    public ObservableCollection<LibraryAssetUsageItem> LibraryAssetUsage { get; } = new();
    public ObservableCollection<LibraryUnusedAssetCandidate> LibraryUnusedAssetCandidates { get; } = new();
    public ObservableCollection<LibraryRouteUsageFileItem> LibraryRouteUsageFiles { get; } = new();
    public ObservableCollection<LibraryCleanupPlanItem> LibraryCleanupPlan { get; } = new();
    public ObservableCollection<LibraryProviderNode> LibraryBrowserProviders { get; } = new();
    public ObservableCollection<LibraryProductNode> LibraryBrowserProducts { get; } = new();
    public ObservableCollection<LibraryBlueprintNode> LibraryBrowserBlueprints { get; } = new();
    public ObservableCollection<LibraryStatisticsItem> LibraryStatisticsItems { get; } = new();
    public ObservableCollection<LibraryPackageSizeItem> LibraryLargestPackages { get; } = new();
    public ObservableCollection<CommercialDashboardMetric> CommercialMetrics { get; } = new();
    public ObservableCollection<RecoveryAssetCard> RecoveryAssetCards { get; } = new();
    public ObservableCollection<RecoveryPackagePlanItem> RecoveryPackagePlans { get; } = new();
    public ObservableCollection<RecoveryActionStep> RecoveryActionSteps { get; } = new();
    public ObservableCollection<RecoveryCandidateMatch> RecoveryCandidateMatches { get; } = new();
    public ObservableCollection<RecoveryExecutionPlanItem> RecoveryExecutionPlan { get; } = new();
    public ObservableCollection<RecoveryRiskItem> RecoveryRisks { get; } = new();
    public ObservableCollection<AutomaticRecoveryOperation> AutomaticRecoveryOperations { get; } = new();
    public ObservableCollection<AutomaticRecoveryTransactionLogItem> AutomaticRecoveryLog { get; } = new();
    public ObservableCollection<RecoveryValidationCheckItem> RecoveryValidationChecks { get; } = new();
    public ObservableCollection<RecoveryReportExportItem> RecoveryReportItems { get; } = new();
    public ObservableCollection<RecoverySessionHistoryItem> RecoverySessionHistory { get; } = new();
    public ObservableCollection<RecoverySessionCheckpoint> RecoverySessionCheckpoints { get; } = new();
    public ObservableCollection<RecoveryIntegrityAuditItem> RecoveryIntegrityAudit { get; } = new();
    public ObservableCollection<RecoveryRollbackPoint> RecoveryRollbackPoints { get; } = new();
    public ObservableCollection<RecoveryRollbackActionItem> RecoveryRollbackActions { get; } = new();
    public ObservableCollection<AutomaticRecoveryTransactionLogItem> RecoveryRollbackAuditLog { get; } = new();
    public ObservableCollection<RecoveryReleaseFreezeModuleStatus> RecoveryReleaseFreezeModules { get; } = new();
    public ObservableCollection<RecoveryReleaseFreezeChecklistItem> RecoveryReleaseFreezeChecklist { get; } = new();
    public ObservableCollection<CommercialRecoveryWizardStep> CommercialRecoveryWizardSteps { get; } = new();
    public ObservableCollection<CommercialRecoveryProblemCard> CommercialRecoveryProblemCards { get; } = new();
    public ObservableCollection<CommercialRecoveryRecommendation> CommercialRecoveryRecommendations { get; } = new();
    public ObservableCollection<GuidedRecoveryNextAction> GuidedRecoveryNextActions { get; } = new();
    public ObservableCollection<GuidedRecoveryDecisionItem> GuidedRecoveryDecisionItems { get; } = new();
    public ObservableCollection<GuidedRecoveryHint> GuidedRecoveryHints { get; } = new();
    public ObservableCollection<CommercialUxHealthCard> CommercialUxHealthCards { get; } = new();
    public ObservableCollection<CommercialUxNavigationItem> CommercialUxNavigationItems { get; } = new();
    public ObservableCollection<CommercialUxFunnelStep> CommercialUxFunnelSteps { get; } = new();
    public ObservableCollection<RecoveryCommandCenterCommand> RecoveryCommandCenterCommands { get; } = new();
    public ObservableCollection<RecoveryCommandCenterPriorityItem> RecoveryCommandCenterPriorityQueue { get; } = new();
    public ObservableCollection<RecoveryCommandCenterQuickAction> RecoveryCommandCenterQuickActions { get; } = new();
    public ObservableCollection<RecoveryWorkflowAutomationItem> RecoveryAutomationWorkflows { get; } = new();
    public ObservableCollection<RecoveryWorkflowGate> RecoveryAutomationGates { get; } = new();
    public ObservableCollection<RecoveryWorkflowQueueItem> RecoveryAutomationQueue { get; } = new();
    public ObservableCollection<RecoveryPresetItem> RecoveryPresets { get; } = new();
    public ObservableCollection<RecoveryUserProfileItem> RecoveryUserProfiles { get; } = new();
    public ObservableCollection<RecoveryProfileRuleItem> RecoveryProfileRules { get; } = new();
    public ObservableCollection<RecoveryClientSummaryItem> RecoveryClientSummaryItems { get; } = new();
    public ObservableCollection<RecoveryExportArtifactItem> RecoveryExportArtifacts { get; } = new();
    public ObservableCollection<RecoveryReportFindingItem> RecoveryReportFindings { get; } = new();
    public ObservableCollection<RecoveryReportRecommendationItem> RecoveryReportRecommendations { get; } = new();
    public ObservableCollection<RecoveryQualityGateItem> RecoveryQualityGates { get; } = new();
    public ObservableCollection<RecoveryQualityFindingItem> RecoveryQualityFindings { get; } = new();
    public ObservableCollection<RecoveryQualityActionItem> RecoveryQualityActions { get; } = new();
    public ObservableCollection<RecoveryReleaseReadinessArea> RecoveryReleaseReadinessAreas { get; } = new();
    public ObservableCollection<RecoveryReleaseReadinessMilestone> RecoveryReleaseReadinessMilestones { get; } = new();
    public ObservableCollection<RecoveryReleasePackageItem> RecoveryReleasePackageItems { get; } = new();
    public ObservableCollection<AiAssetFingerprint> AiRecoveryFingerprints { get; } = new();
    public ObservableCollection<AiAssetOriginGroup> AiRecoveryOriginGroups { get; } = new();
    public ObservableCollection<AiAssetCandidate> AiRecoveryCandidates { get; } = new();
    public ObservableCollection<AiRecoverySuggestion> AiRecoverySuggestions { get; } = new();
    public ObservableCollection<AiAssetKnowledgeRecord> AiRecoveryKnowledgeRecords { get; } = new();
    public ObservableCollection<AiAssetPattern> AiRecoveryPatterns { get; } = new();
    public ObservableCollection<AiPatternAction> AiRecoveryPatternActions { get; } = new();
    public ObservableCollection<AiSimilarAssetMatchGroup> AiRecoverySimilarMatchGroups { get; } = new();
    public ObservableCollection<AiSimilarAssetMember> AiRecoverySimilarMatchMembers { get; } = new();
    public ObservableCollection<AiAutoRecoveryRecommendation> AiRecoveryAutoRecommendations { get; } = new();
    public ObservableCollection<AiAutoRecoveryActionPlan> AiRecoveryAutoActionPlans { get; } = new();
    public ObservableCollection<AiCommercialRecoveryDecision> AiRecoveryCommercialDecisions { get; } = new();
    public ObservableCollection<AiCommercialRecoveryPackagePlan> AiRecoveryCommercialPackages { get; } = new();
    public ObservableCollection<AiCommercialRecoveryRiskItem> AiRecoveryCommercialRisks { get; } = new();
    public ObservableCollection<AiRecoveryValidationResult> AiRecoveryValidationResults { get; } = new();
    public ObservableCollection<AiRecoveryAuditEntry> AiRecoveryValidationAuditLog { get; } = new();
    public ObservableCollection<AiRecoveryExplainabilityItem> AiRecoveryExplainabilityReport { get; } = new();
    public ObservableCollection<AiAutoRecoveryExecutionPlan> AiRecoveryExecutionPlans { get; } = new();
    public ObservableCollection<AiAutoRecoveryExecutionStep> AiRecoveryExecutionSteps { get; } = new();
    public ObservableCollection<AiAutoRecoverySafetyEvent> AiRecoverySafetyEvents { get; } = new();

    public AssetIndexSummary AssetIndexSummary { get; private set; } = AssetIndexSummary.Empty;
    public PackageRecognitionResult PackageRecognition { get; private set; } = PackageRecognitionResult.Empty;
    public AssetInstallSessionResult InstallSession { get; private set; } = AssetInstallSessionResult.Empty;
    public AssetConflictReport ConflictReport { get; private set; } = AssetConflictReport.Empty;
    public AssetRepairReport RepairReport { get; private set; } = AssetRepairReport.Empty;
    public AssetManagerReport AssetManagerReport { get; private set; } = AssetManagerReport.Empty;
    public AssetIntelligenceReport AssetIntelligenceReport { get; private set; } = AssetIntelligenceReport.Empty;
    public AutoRepairAiReport AutoRepairAiReport { get; private set; } = AutoRepairAiReport.Empty;
    public RouteOptimizerReport RouteOptimizerReport { get; private set; } = RouteOptimizerReport.Empty;
    public AssetPackageBuilderReport AssetPackageBuilderReport { get; private set; } = AssetPackageBuilderReport.Empty;
    public AssetLibraryManagementReport LibraryManagementReport { get; private set; } = AssetLibraryManagementReport.Empty;
    public IntelligentAssetRecoveryReport RecoveryReport { get; private set; } = IntelligentAssetRecoveryReport.Empty;
    public RecoveryValidationReport RecoveryValidationReport { get; private set; } = RecoveryValidationReport.Empty;
    public RecoverySessionSnapshot RecoverySession { get; private set; } = RecoverySessionSnapshot.Empty;
    public RecoveryIntegrityReport RecoveryIntegrityReport { get; private set; } = RecoveryIntegrityReport.Empty;
    public RecoveryRollbackReport RecoveryRollbackReport { get; private set; } = RecoveryRollbackReport.Empty;
    public RecoveryReleaseFreezeReport RecoveryReleaseFreezeReport { get; private set; } = RecoveryReleaseFreezeReport.Empty;
    public CommercialRecoveryWorkspaceSummary CommercialRecoveryWorkspace { get; private set; } = CommercialRecoveryWorkspaceSummary.Empty;
    public GuidedRecoveryAssistantSummary GuidedRecoveryAssistant { get; private set; } = GuidedRecoveryAssistantSummary.Empty;
    public CommercialUxOverviewSummary CommercialUxOverview { get; private set; } = CommercialUxOverviewSummary.Empty;
    public RecoveryCommandCenterSummary RecoveryCommandCenter { get; private set; } = RecoveryCommandCenterSummary.Empty;
    public RecoveryWorkflowAutomationSummary RecoveryWorkflowAutomation { get; private set; } = RecoveryWorkflowAutomationSummary.Empty;
    public RecoveryPresetProfileSummary RecoveryPresetProfiles { get; private set; } = RecoveryPresetProfileSummary.Empty;
    public RecoveryClientReportSummary RecoveryClientReport { get; private set; } = RecoveryClientReportSummary.Empty;
    public RecoveryQualityGateAuditSummary RecoveryQualityGateAudit { get; private set; } = RecoveryQualityGateAuditSummary.Empty;
    public RecoveryReleaseReadinessSummary RecoveryReleaseReadiness { get; private set; } = RecoveryReleaseReadinessSummary.Empty;
    public AiAssetRecoveryReport AiRecoveryCoreReport { get; private set; } = AiAssetRecoveryReport.Empty;

    public int DependencyNodeCount { get; private set; }
    public int DependencyMaxDepth { get; private set; }
    public int DependencyGraphNodeCount { get; private set; }
    public int DependencyGraphEdgeCount { get; private set; }
    public int DependencyGraphProviderCount { get; private set; }
    public int DependencyGraphProductCount { get; private set; }
    public int DependencyGraphScenarioCount { get; private set; }
    public int DependencyGraphMissingNodeCount { get; private set; }
    public string DependencyGraphSummary { get; private set; } = "Not built";
    public DependencyGraphResult DependencyGraph { get; private set; } = DependencyGraphResult.Empty;
    public DependencyGraphWorkspaceSummary DependencyGraphWorkspace { get; private set; } = DependencyGraphWorkspaceSummary.Empty;
    public DependencyImpactAnalysisSummary DependencyImpactAnalysis { get; private set; } = DependencyImpactAnalysisSummary.Empty;
    public DependencyPathExplorerSummary DependencyPathExplorer { get; private set; } = DependencyPathExplorerSummary.Empty;
    public DependencyResolutionPlanSummary DependencyResolutionPlan { get; private set; } = DependencyResolutionPlanSummary.Empty;
    public DependencyValidationGateSummary DependencyValidationGate { get; private set; } = DependencyValidationGateSummary.Empty;
    public DependencyOperatorBriefingSummary DependencyOperatorBriefing { get; private set; } = DependencyOperatorBriefingSummary.Empty;
    public int DependencyGraphReadinessScore { get; private set; }
    public string DependencyGraphCommercialStatus { get; private set; } = "Waiting for route scan";
    public int DependencyImpactReadinessScore { get; private set; }
    public int DependencyImpactBlockerCount { get; private set; }
    public int DependencyImpactHighRiskProviderCount { get; private set; }
    public int DependencyImpactHighRiskNodeCount { get; private set; }
    public string DependencyImpactSummary { get; private set; } = "Not prepared";
    public string DependencyImpactCommercialStatus { get; private set; } = "Waiting for Dependency Graph";
    public int DependencyPathBlockedPathCount { get; private set; }
    public int DependencyPathBlockedSourceCount { get; private set; }
    public int DependencyPathAverageCoverageScore { get; private set; } = 100;
    public string DependencyPathSummary { get; private set; } = "Not prepared";
    public string DependencyPathCommercialStatus { get; private set; } = "Waiting for Dependency Graph";
    public int DependencyResolutionCriticalPlanCount { get; private set; }
    public int DependencyResolutionHighPlanCount { get; private set; }
    public int DependencyResolutionAutoResolvableCount { get; private set; }
    public int DependencyResolutionManualReviewCount { get; private set; }
    public int DependencyResolutionReadinessAfterPlanScore { get; private set; }
    public string DependencyResolutionSummary { get; private set; } = "Not prepared";
    public string DependencyResolutionCommercialStatus { get; private set; } = "Waiting for Dependency Graph";
    public int DependencyValidationPassedGateCount { get; private set; }
    public int DependencyValidationWarningGateCount { get; private set; }
    public int DependencyValidationBlockedGateCount { get; private set; }
    public int DependencyValidationOverallScore { get; private set; }
    public string DependencyValidationSummary { get; private set; } = "Not prepared";
    public string DependencyValidationCommercialStatus { get; private set; } = "Waiting for Dependency Graph";
    public int DependencyOperatorBriefingReadinessScore { get; private set; }
    public int DependencyOperatorBriefingCriticalCount { get; private set; }
    public int DependencyOperatorBriefingHighCount { get; private set; }
    public string DependencyOperatorBriefingText { get; private set; } = "Not prepared";
    public string DependencyOperatorBriefingCommercialStatus { get; private set; } = "Waiting for Dependency Graph";
    public DependencyIntelligenceFreezeSummary DependencyIntelligenceFreeze { get; private set; } = DependencyIntelligenceFreezeSummary.Empty;
    public int DependencyIntelligenceFreezeScore { get; private set; }
    public int DependencyIntelligenceFreezeCriticalRiskCount { get; private set; }
    public int DependencyIntelligenceFreezeHighRiskCount { get; private set; }
    public int DependencyIntelligenceFreezeBlockedChecklistCount { get; private set; }
    public string DependencyIntelligenceFreezeSummaryText { get; private set; } = "Not prepared";
    public string DependencyIntelligenceFreezeCommercialStatus { get; private set; } = "Waiting for Dependency Graph";
    public int InstallPackageCount { get; private set; }
    public int InstallCriticalCount { get; private set; }
    public int InstallRequiredCount { get; private set; }
    public int InstallRecommendedCount { get; private set; }
    public int InstallOptionalCount { get; private set; }
    public int AiRecoveryConfidenceScore { get; private set; }
    public int AiRecoveryStrongCandidateCount { get; private set; }
    public int AiRecoveryReviewCandidateCount { get; private set; }
    public int AiRecoveryNoCandidateCount { get; private set; }
    public int AiRecoveryPatternCount { get; private set; }
    public int AiRecoveryStrongPatternCount { get; private set; }
    public int AiRecoveryReviewPatternCount { get; private set; }
    public int AiRecoverySimilarMatchGroupCount { get; private set; }
    public int AiRecoveryStrongSimilarMatchCount { get; private set; }
    public int AiRecoveryReviewSimilarMatchCount { get; private set; }
    public int AiRecoveryAutoRecommendationCount { get; private set; }
    public int AiRecoverySafeAutoRecommendationCount { get; private set; }
    public int AiRecoveryReviewAutoRecommendationCount { get; private set; }
    public int AiRecoveryCommercialDecisionCount { get; private set; }
    public int AiRecoveryClientReadyCount { get; private set; }
    public int AiRecoveryOperatorApprovalCount { get; private set; }
    public int AiRecoveryKnowledgeRequiredCount { get; private set; }
    public int AiRecoveryCommercialReadinessScore { get; private set; }
    public int AiRecoveryValidationDecisionCount { get; private set; }
    public int AiRecoveryValidatedCount { get; private set; }
    public int AiRecoveryValidationReviewCount { get; private set; }
    public int AiRecoveryValidationBlockedCount { get; private set; }
    public int AiRecoveryTrustedPercent { get; private set; }
    public int AiRecoveryAverageValidationScore { get; private set; }
    public int AiRecoveryExecutionPlanCount { get; private set; }
    public int AiRecoveryDryRunActionCount { get; private set; }
    public int AiRecoveryExecutableActionCount { get; private set; }
    public int AiRecoverySkippedActionCount { get; private set; }
    public int AiRecoverySafetyEventCount { get; private set; }
    public int AiRecoveryAutoReadinessScore { get; private set; }
    public int RecognizedProductCount { get; private set; }
    public int RecognizedBlueprintCount { get; private set; }
    public double PackageConfidence { get; private set; }
    public int InstalledFileCount { get; private set; }
    public int InstallMatchedCount { get; private set; }
    public int InstallNotFoundCount { get; private set; }
    public int ConflictCount { get; private set; }
    public int ConflictCriticalCount { get; private set; }
    public int ConflictWarningCount { get; private set; }
    public int RepairCount { get; private set; }
    public int RepairSafeCount { get; private set; }
    public int RepairMediumRiskCount { get; private set; }
    public int RepairHighRiskCount { get; private set; }
    public int HealthMissingCount { get; private set; }
    public int HealthBrokenCount { get; private set; }
    public int HealthDuplicateCount { get; private set; }
    public int HealthUnusedCount { get; private set; }
    public int HealthIntegrityScore { get; private set; }
    public int IntelligenceNodeCount { get; private set; }
    public int IntelligenceEdgeCount { get; private set; }
    public int IntelligenceBrokenChainCount { get; private set; }
    public int IntelligenceOrphanCount { get; private set; }
    public int IntelligencePackageIssueCount { get; private set; }
    public int IntelligenceScore { get; private set; }
    public int AutoRepairAiActionCount { get; private set; }
    public int AutoRepairAiSafeCount { get; private set; }
    public int AutoRepairAiBackupCount { get; private set; }
    public int AutoRepairAiManualCount { get; private set; }
    public int AutoRepairAiConfidence { get; private set; }
    public int RouteOptimizerRouteFileCount { get; private set; }
    public int RouteOptimizerDirectReferenceCount { get; private set; }
    public int RouteOptimizerRequiredAssetCount { get; private set; }
    public int RouteOptimizerCandidateCount { get; private set; }
    public double RouteOptimizerRecoverableMegabytes { get; private set; }
    public int RouteOptimizerScore { get; private set; }
    public int AssetPackageRouteFileCount { get; private set; }
    public int AssetPackageRequiredBlueprintCount { get; private set; }
    public int AssetPackageFileCount { get; private set; }
    public int AssetPackageMissingFileCount { get; private set; }
    public double AssetPackageTotalMegabytes { get; private set; }
    public int AssetPackageScore { get; private set; }
    public int LibraryRegistryPackageCount { get; private set; }
    public int LibraryInstalledPackageCount { get; private set; }
    public int LibraryBackupCount { get; private set; }
    public int LibraryRestorePointCount { get; private set; }
    public int LibraryIntegrityIssueCount { get; private set; }
    public int LibraryDuplicateGroupCount { get; private set; }
    public int LibraryDuplicateFileCount { get; private set; }
    public double LibraryDuplicateRecoverableMegabytes { get; private set; }
    public int LibraryUsedAssetCount { get; private set; }
    public int LibraryUnusedAssetCount { get; private set; }
    public int LibraryRouteReferenceCount { get; private set; }
    public int LibraryRouteFileScanCount { get; private set; }
    public double LibraryUnusedCandidateMegabytes { get; private set; }
    public int LibraryCleanupProtectedCount { get; private set; }
    public int LibraryCleanupReviewCount { get; private set; }
    public int LibraryCleanupReadyCount { get; private set; }
    public double LibraryCleanupPotentialMegabytes { get; private set; }
    public int LibraryBrowserProviderCount { get; private set; }
    public int LibraryBrowserProductCount { get; private set; }
    public int LibraryBrowserBlueprintCount { get; private set; }
    public int LibraryStatisticsMetricCount { get; private set; }
    public double LibraryStatisticsTotalMegabytes { get; private set; }
    public int LibraryStatisticsFileCount { get; private set; }
    public int LibraryStatisticsModelCount { get; private set; }
    public int LibraryStatisticsTextureCount { get; private set; }
    public int LibraryCommercialScore { get; private set; }
    public int RecoveryMissingCount { get; private set; }
    public int RecoveryPackagePlanCount { get; private set; }
    public int RecoveryHighConfidenceCount { get; private set; }
    public int RecoveryMediumConfidenceCount { get; private set; }
    public int RecoveryLowConfidenceCount { get; private set; }
    public int RecoveryOverallConfidence { get; private set; }
    public int RecoveryExecutionPlanCount { get; private set; }
    public int RecoveryReadyToRecoverCount { get; private set; }
    public int RecoveryBlockedByRiskCount { get; private set; }
    public int AutomaticRecoveryOperationCount { get; private set; }
    public int AutomaticRecoveryReadyCount { get; private set; }
    public int AutomaticRecoveryBlockedCount { get; private set; }
    public int RecoveryValidationCheckCount { get; private set; }
    public int RecoveryValidationWarningCount { get; private set; }
    public int RecoveryValidationFailedCount { get; private set; }
    public int RecoveryReleaseScore { get; private set; }
    public string RecoverySessionStatus { get; private set; } = "Not built";
    public int RecoverySessionHistoryCount { get; private set; }
    public int RecoverySessionCheckpointCount { get; private set; }
    public string RecoveryIntegrityStatus { get; private set; } = "Not built";
    public int RecoveryIntegrityScore { get; private set; }
    public int RecoveryIntegrityBlockedCount { get; private set; }
    public int RecoveryIntegrityWarningCount { get; private set; }
    public string RecoveryRollbackStatus { get; private set; } = "Not built";
    public int RecoveryRollbackPointCount { get; private set; }
    public int RecoveryRollbackAvailableCount { get; private set; }
    public int RecoveryRollbackBlockedCount { get; private set; }
    public int RecoveryRollbackReadinessScore { get; private set; }
    public string RecoveryReleaseFreezeStatus { get; private set; } = "Not built";
    public int RecoveryReleaseFreezeScore { get; private set; }
    public int RecoveryReleaseReadyModuleCount { get; private set; }
    public int RecoveryReleaseReviewModuleCount { get; private set; }
    public int RecoveryReleaseBlockedModuleCount { get; private set; }
    public int RecoveryReleaseBlockingIssueCount { get; private set; }
    public string CommercialWorkspaceStatus { get; private set; } = "Not built";
    public int CommercialWorkspaceScore { get; private set; }
    public int CommercialWorkspaceWizardStepCount { get; private set; }
    public int CommercialWorkspaceReadyCardCount { get; private set; }
    public int CommercialWorkspaceReviewCardCount { get; private set; }
    public int CommercialWorkspaceBlockedCardCount { get; private set; }
    public string GuidedAssistantStatus { get; private set; } = "Not built";
    public int GuidedAssistantScore { get; private set; }
    public int GuidedAssistantNextActionCount { get; private set; }
    public int GuidedAssistantHighPriorityCount { get; private set; }
    public int GuidedAssistantManualReviewCount { get; private set; }
    public string CommercialUxOverviewStatus { get; private set; } = "Not built";
    public int CommercialUxOverviewScore { get; private set; }
    public int CommercialUxHealthCardCount { get; private set; }
    public int CommercialUxNavigationItemCount { get; private set; }
    public int CommercialUxFunnelStepCount { get; private set; }
    public int CommercialUxReviewActionCount { get; private set; }
    public int CommercialUxBlockedActionCount { get; private set; }
    public string RecoveryCommandCenterStatus { get; private set; } = "Not built";
    public int RecoveryCommandCenterScore { get; private set; }
    public int RecoveryCommandCenterCommandCount { get; private set; }
    public int RecoveryCommandCenterReadyCount { get; private set; }
    public int RecoveryCommandCenterReviewCount { get; private set; }
    public int RecoveryCommandCenterBlockedCount { get; private set; }
    public string RecoveryAutomationStatus { get; private set; } = "Not built";
    public int RecoveryAutomationScore { get; private set; }
    public int RecoveryAutomationWorkflowCount { get; private set; }
    public int RecoveryAutomationReadyCount { get; private set; }
    public int RecoveryAutomationReviewCount { get; private set; }
    public int RecoveryAutomationBlockedCount { get; private set; }
    public int RecoveryAutomationGateCount { get; private set; }
    public int RecoveryAutomationQueueCount { get; private set; }
    public string RecoveryPresetProfileStatus { get; private set; } = "Not built";
    public int RecoveryPresetProfileScore { get; private set; }
    public int RecoveryPresetCount { get; private set; }
    public int RecoveryRecommendedPresetCount { get; private set; }
    public int RecoveryUserProfileCount { get; private set; }
    public int RecoveryProfileRuleCount { get; private set; }
    public string RecoverySelectedPresetName { get; private set; } = string.Empty;
    public string RecoveryClientReportStatus { get; private set; } = "Not built";
    public int RecoveryClientReportScore { get; private set; }
    public int RecoveryClientSummaryCount { get; private set; }
    public int RecoveryExportArtifactCount { get; private set; }
    public int RecoveryReportFindingCount { get; private set; }
    public int RecoveryReportRecommendationCount { get; private set; }
    public string RecoveryQualityGateStatus { get; private set; } = "Not built";
    public int RecoveryQualityGateScore { get; private set; }
    public int RecoveryQualityGateCount { get; private set; }
    public int RecoveryQualityReadyGateCount { get; private set; }
    public int RecoveryQualityReviewGateCount { get; private set; }
    public int RecoveryQualityBlockedGateCount { get; private set; }
    public string RecoveryReleaseReadinessStatus { get; private set; } = "Not built";
    public int RecoveryReleaseReadinessScore { get; private set; }
    public int RecoveryReleaseReadinessAreaCount { get; private set; }
    public int RecoveryReleaseReadinessReadyCount { get; private set; }
    public int RecoveryReleaseReadinessReviewCount { get; private set; }
    public int RecoveryReleaseReadinessBlockedCount { get; private set; }
    public int RecoveryReleaseMilestoneCount { get; private set; }
    public int RecoveryReleasePackageItemCount { get; private set; }

    public string Status { get; private set; } = "Ready";

        public AssetResolverPlan IntelligentAssetResolverPlan { get; private set; } = AssetResolverPlan.Empty;
    public bool HasIntelligentAssetResolverData => AssetResolverPlanItems.Count > 0 || AssetResolverCandidates.Count > 0 || AssetRecoveryOperations.Count > 0;
    public int AssetResolverIndexedFileCount => IntelligentAssetResolverPlan.IndexedLibraryFileCount;
    public int AssetResolverCandidateCount => IntelligentAssetResolverPlan.CandidateCount;
    public int AssetResolverSafeCount => IntelligentAssetResolverPlan.SafeRestoreCount;
    public int AssetResolverReviewCount => IntelligentAssetResolverPlan.ReviewRequiredCount;
    public int AssetResolverNoCandidateCount => IntelligentAssetResolverPlan.NoCandidateCount;
    public double AssetResolverAverageScore => IntelligentAssetResolverPlan.AverageBestScore;
    public AssetRecoveryExecutionPlan AssetRecoveryExecutionPlan { get; private set; } = AssetRecoveryExecutionPlan.Empty;
    public int AssetRecoveryReadyOperationCount => AssetRecoveryExecutionPlan.ReadyOperationCount;
    public int AssetRecoveryReviewOperationCount => AssetRecoveryExecutionPlan.ReviewOperationCount;
    public int AssetRecoveryBlockedOperationCount => AssetRecoveryExecutionPlan.BlockedOperationCount;
    public int AssetRecoveryHighRiskReviewCount => AssetRecoveryConflictReview.Count(x => x.RiskLevel == "High" || x.RiskLevel == "Blocked");
    public AssetRestoreExecutionResult AssetRestoreExecutionResult { get; private set; } = AssetRestoreExecutionResult.Empty;
    public bool HasAssetRestoreExecutionData => AssetRestoreExecutionLog.Count > 0;
    public bool HasAssetRestoreAuditData => AssetRestoreSessionHistory.Count > 0 || AssetRestoreAuditTrail.Count > 0;
    public int AssetRestoreSessionCount => AssetRestoreSessionHistory.Count;
    public int AssetRestoreAuditEventCount => AssetRestoreAuditTrail.Count;
    public int AssetRestoreExecutedCount => AssetRestoreExecutionResult.ExecutedOperationCount;
    public int AssetRestoreFailedCount => AssetRestoreExecutionResult.FailedOperationCount;
    public int AssetRestoreSkippedCount => AssetRestoreExecutionResult.SkippedOperationCount;
    public long AssetRestoreCopiedBytes => AssetRestoreExecutionResult.CopiedBytes;
    public AssetRestoreVerificationReport AssetRestoreVerificationReport { get; private set; } = AssetRestoreVerificationReport.Empty;
    public bool HasAssetRestoreVerificationData => AssetRestoreVerificationItems.Count > 0;
    public int AssetRestoreVerifiedCount => AssetRestoreVerificationReport.VerifiedCount;
    public int AssetRestoreVerificationWarningCount => AssetRestoreVerificationReport.WarningCount;
    public int AssetRestoreVerificationFailedCount => AssetRestoreVerificationReport.FailedCount;
    public AssetRestoreRecommendationReport AssetRestoreRecommendationReport { get; private set; } = AssetRestoreRecommendationReport.Empty;
    public bool HasAssetRestoreRecommendationData => AssetRestoreRecommendations.Count > 0;
    public int AssetRestoreAutoRecommendationCount => AssetRestoreRecommendationReport.AutoRestoreRecommendedCount;
    public int AssetRestoreManualRecommendationCount => AssetRestoreRecommendationReport.ManualReviewRecommendedCount;
    public int AssetRestoreBlockedRecommendationCount => AssetRestoreRecommendationReport.BlockedCount;
    public GuidedAssetRestoreWizardReport GuidedAssetRestoreWizardReport { get; private set; } = GuidedAssetRestoreWizardReport.Empty;
    public bool HasGuidedAssetRestoreWizardData => GuidedAssetRestoreWizardSteps.Count > 0;
    public string GuidedAssetRestoreCurrentStage => GuidedAssetRestoreWizardReport.CurrentStage;
    public string GuidedAssetRestoreNextAction => GuidedAssetRestoreWizardReport.NextAction;
    public int GuidedAssetRestoreCompletedSteps => GuidedAssetRestoreWizardReport.CompletedStepCount;
    public AssetResolverQualityDashboardReport AssetResolverQualityDashboardReport { get; private set; } = AssetResolverQualityDashboardReport.Empty;
    public bool HasAssetResolverQualityDashboardData => AssetResolverQualityMetrics.Count > 0;
    public int AssetResolverQualityScore => AssetResolverQualityDashboardReport.OverallQualityScore;
    public string AssetResolverQualityStatus => AssetResolverQualityDashboardReport.OverallStatus;
    public string AssetResolverOneClickReadiness => AssetResolverQualityDashboardReport.OneClickReadiness;
    public OneClickRestoreReadinessGateReport OneClickRestoreReadinessGateReport { get; private set; } = OneClickRestoreReadinessGateReport.Empty;
    public bool HasOneClickRestoreReadinessGateData => OneClickRestoreReadinessGateChecks.Count > 0;
    public string OneClickRestoreGateStatus => OneClickRestoreReadinessGateReport.GateStatus;
    public bool IsOneClickRestoreAllowed => OneClickRestoreReadinessGateReport.IsOneClickAllowed;
    public string OneClickRestoreOperatorDecision => OneClickRestoreReadinessGateReport.OperatorDecision;
    public CommercialRestoreCenterReport CommercialRestoreCenterReport { get; private set; } = CommercialRestoreCenterReport.Empty;
    public bool HasCommercialRestoreCenterData => CommercialRestoreCenterDecisions.Count > 0;
    public string CommercialRestoreCenterStatus => CommercialRestoreCenterReport.CenterStatus;
    public int CommercialRestoreCenterScore => CommercialRestoreCenterReport.CommercialReadinessScore;
    public string CommercialRestoreCenterDecision => CommercialRestoreCenterReport.FinalDecision;
    public string CommercialRestoreCenterPrimaryAction => CommercialRestoreCenterReport.PrimaryAction;

public bool HasReportData => MissingAssets.Count > 0 || Fixes.Count > 0;
    public bool HasPackageRecognitionData => RecognizedPackageProducts.Count > 0;
    public bool HasInstallSessionData => InstallSessionItems.Count > 0;
    public bool HasConflictData => AssetConflicts.Count > 0;
    public bool HasRepairData => AssetRepairs.Count > 0;
    public bool HasAssetManagerData => BlueprintInspectorItems.Count > 0 || LibraryProviders.Count > 0;
    public bool HasAssetIntelligenceData => AssetGraphNodes.Count > 0 || BrokenChains.Count > 0 || PackageIntegrityItems.Count > 0;
    public bool HasAutoRepairAiData => AutoRepairAiActions.Count > 0 || AutoRepairAiPackagePlans.Count > 0 || AutoRepairAiRisks.Count > 0;
    public bool HasRouteOptimizerData => RouteOptimizerUsage.Count > 0 || RouteOptimizerCandidates.Count > 0 || RouteOptimizerImpact.Count > 0 || RouteOptimizerPackagePlan.Count > 0;
    public bool HasAssetPackageBuilderData => AssetPackageFiles.Count > 0 || AssetPackageMissingFiles.Count > 0 || AssetPackageGroups.Count > 0 || AssetPackageManifest.Count > 0;
    public bool HasLibraryManagementData => LibraryPackageRegistry.Count > 0 || InstalledPackages.Count > 0 || LibraryBackups.Count > 0 || LibraryRestorePoints.Count > 0 || LibraryIntegrityIssues.Count > 0 || LibraryDuplicateGroups.Count > 0 || LibraryAssetUsage.Count > 0 || LibraryCleanupPlan.Count > 0 || LibraryBrowserProviders.Count > 0 || LibraryStatisticsItems.Count > 0;
    public bool HasRecoveryData => RecoveryAssetCards.Count > 0 || RecoveryPackagePlans.Count > 0 || RecoveryActionSteps.Count > 0 || RecoveryCandidateMatches.Count > 0 || RecoveryExecutionPlan.Count > 0 || RecoveryRisks.Count > 0 || AutomaticRecoveryOperations.Count > 0 || RecoveryValidationChecks.Count > 0 || RecoveryReportItems.Count > 0;
    public bool HasRecoverySessionData => RecoverySessionCheckpoints.Count > 0 || RecoverySessionHistory.Count > 0;
    public bool HasRecoveryIntegrityData => RecoveryIntegrityAudit.Count > 0;
    public bool HasRecoveryRollbackData => RecoveryRollbackPoints.Count > 0 || RecoveryRollbackActions.Count > 0 || RecoveryRollbackAuditLog.Count > 0;
    public bool HasRecoveryReleaseFreezeData => RecoveryReleaseFreezeModules.Count > 0 || RecoveryReleaseFreezeChecklist.Count > 0;
    public bool HasCommercialRecoveryWorkspaceData => CommercialRecoveryWizardSteps.Count > 0 || CommercialRecoveryProblemCards.Count > 0 || CommercialRecoveryRecommendations.Count > 0;
    public bool HasGuidedRecoveryAssistantData => GuidedRecoveryNextActions.Count > 0 || GuidedRecoveryDecisionItems.Count > 0 || GuidedRecoveryHints.Count > 0;
    public bool HasCommercialUxOverviewData => CommercialUxHealthCards.Count > 0 || CommercialUxNavigationItems.Count > 0 || CommercialUxFunnelSteps.Count > 0;
    public bool HasRecoveryCommandCenterData => RecoveryCommandCenterCommands.Count > 0 || RecoveryCommandCenterPriorityQueue.Count > 0 || RecoveryCommandCenterQuickActions.Count > 0;
    public bool HasRecoveryWorkflowAutomationData => RecoveryAutomationWorkflows.Count > 0 || RecoveryAutomationGates.Count > 0 || RecoveryAutomationQueue.Count > 0;
    public bool HasRecoveryPresetProfileData => RecoveryPresets.Count > 0 || RecoveryUserProfiles.Count > 0 || RecoveryProfileRules.Count > 0;
    public bool HasRecoveryClientReportData => RecoveryClientSummaryItems.Count > 0 || RecoveryExportArtifacts.Count > 0 || RecoveryReportFindings.Count > 0 || RecoveryReportRecommendations.Count > 0;
    public bool HasRecoveryQualityGateData => RecoveryQualityGates.Count > 0 || RecoveryQualityFindings.Count > 0 || RecoveryQualityActions.Count > 0;
    public bool HasRecoveryReleaseReadinessData => RecoveryReleaseReadinessAreas.Count > 0 || RecoveryReleaseReadinessMilestones.Count > 0 || RecoveryReleasePackageItems.Count > 0;


    public async Task BuildLibraryManagement(string routePath, string assetsPath, CancellationToken token)
    {
        LibraryPackageRegistry.Clear();
        InstalledPackages.Clear();
        LibraryBackups.Clear();
        LibraryRestorePoints.Clear();
        LibraryIntegrityIssues.Clear();
        LibraryDuplicateGroups.Clear();
        LibraryAssetUsage.Clear();
        LibraryUnusedAssetCandidates.Clear();
        LibraryRouteUsageFiles.Clear();
        LibraryCleanupPlan.Clear();
        LibraryBrowserProviders.Clear();
        LibraryBrowserProducts.Clear();
        LibraryBrowserBlueprints.Clear();
        LibraryStatisticsItems.Clear();
        LibraryLargestPackages.Clear();
        CommercialMetrics.Clear();
        LibraryManagementReport = AssetLibraryManagementReport.Empty;
        LibraryRegistryPackageCount = 0;
        LibraryInstalledPackageCount = 0;
        LibraryBackupCount = 0;
        LibraryRestorePointCount = 0;
        LibraryIntegrityIssueCount = 0;
        LibraryDuplicateGroupCount = 0;
        LibraryDuplicateFileCount = 0;
        LibraryDuplicateRecoverableMegabytes = 0;
        LibraryUsedAssetCount = 0;
        LibraryUnusedAssetCount = 0;
        LibraryRouteReferenceCount = 0;
        LibraryRouteFileScanCount = 0;
        LibraryUnusedCandidateMegabytes = 0;
        LibraryCleanupProtectedCount = 0;
        LibraryCleanupReviewCount = 0;
        LibraryCleanupReadyCount = 0;
        LibraryCleanupPotentialMegabytes = 0;
        LibraryBrowserProviderCount = 0;
        LibraryBrowserProductCount = 0;
        LibraryBrowserBlueprintCount = 0;
        LibraryStatisticsMetricCount = 0;
        LibraryStatisticsTotalMegabytes = 0;
        LibraryStatisticsFileCount = 0;
        LibraryStatisticsModelCount = 0;
        LibraryStatisticsTextureCount = 0;
        LibraryCommercialScore = 0;

        var manager = AssetManagerReport;
        var intelligence = AssetIntelligenceReport;
        var packageBuilder = AssetPackageBuilderReport;
        var result = await Task.Run(() => _libraryManagement.Build(assetsPath, routePath, manager, intelligence, packageBuilder), token);
        LibraryManagementReport = result;

        foreach (var item in result.PackageRegistry) LibraryPackageRegistry.Add(item);
        foreach (var item in result.InstalledPackages) InstalledPackages.Add(item);
        foreach (var item in result.Backups) LibraryBackups.Add(item);
        foreach (var item in result.RestorePoints) LibraryRestorePoints.Add(item);
        foreach (var item in result.IntegrityIssues) LibraryIntegrityIssues.Add(item);
        foreach (var item in result.DuplicateGroups) LibraryDuplicateGroups.Add(item);
        foreach (var item in result.AssetUsage) LibraryAssetUsage.Add(item);
        foreach (var item in result.UnusedAssetCandidates) LibraryUnusedAssetCandidates.Add(item);
        foreach (var item in result.RouteUsageFiles) LibraryRouteUsageFiles.Add(item);
        foreach (var item in result.CleanupPlan) LibraryCleanupPlan.Add(item);
        foreach (var item in result.BrowserProviders) LibraryBrowserProviders.Add(item);
        foreach (var item in result.BrowserProducts) LibraryBrowserProducts.Add(item);
        foreach (var item in result.BrowserBlueprints) LibraryBrowserBlueprints.Add(item);
        foreach (var item in result.StatisticsItems) LibraryStatisticsItems.Add(item);
        foreach (var item in result.LargestPackages) LibraryLargestPackages.Add(item);
        foreach (var item in result.CommercialMetrics) CommercialMetrics.Add(item);

        LibraryRegistryPackageCount = result.PackageCount;
        LibraryInstalledPackageCount = result.InstalledPackageCount;
        LibraryBackupCount = result.BackupCount;
        LibraryRestorePointCount = result.RestorePointCount;
        LibraryIntegrityIssueCount = result.IntegrityIssueCount;
        LibraryDuplicateGroupCount = result.DuplicateGroupCount;
        LibraryDuplicateFileCount = result.DuplicateFileCount;
        LibraryDuplicateRecoverableMegabytes = Math.Round(result.DuplicateWastedBytes / 1024.0 / 1024.0, 2);
        LibraryUsedAssetCount = result.UsedAssetCount;
        LibraryUnusedAssetCount = result.UnusedAssetCount;
        LibraryRouteReferenceCount = result.RouteReferenceCount;
        LibraryRouteFileScanCount = result.RouteFileScanCount;
        LibraryUnusedCandidateMegabytes = Math.Round(result.UnusedCandidateBytes / 1024.0 / 1024.0, 2);
        LibraryCleanupProtectedCount = result.CleanupProtectedCount;
        LibraryCleanupReviewCount = result.CleanupReviewCount;
        LibraryCleanupReadyCount = result.CleanupReadyCount;
        LibraryCleanupPotentialMegabytes = Math.Round(result.CleanupPotentialBytes / 1024.0 / 1024.0, 2);
        LibraryBrowserProviderCount = result.BrowserProviderCount;
        LibraryBrowserProductCount = result.BrowserProductCount;
        LibraryBrowserBlueprintCount = result.BrowserBlueprintCount;
        LibraryStatisticsMetricCount = result.StatisticsItems.Count;
        LibraryStatisticsTotalMegabytes = Math.Round(result.StatisticsTotalBytes / 1024.0 / 1024.0, 2);
        LibraryStatisticsFileCount = result.StatisticsTotalFileCount;
        LibraryStatisticsModelCount = result.StatisticsModelCount;
        LibraryStatisticsTextureCount = result.StatisticsTextureCount;
        LibraryCommercialScore = result.CommercialScore;
        Status = result.Summary;
    }


    public async Task BuildRecoveryPlatform(string routePath, string assetsPath, CancellationToken token)
    {
        RecoveryAssetCards.Clear();
        RecoveryPackagePlans.Clear();
        RecoveryActionSteps.Clear();
        RecoveryCandidateMatches.Clear();
        RecoveryExecutionPlan.Clear();
        RecoveryRisks.Clear();
        AutomaticRecoveryOperations.Clear();
        AutomaticRecoveryLog.Clear();
        RecoveryValidationChecks.Clear();
        RecoveryReportItems.Clear();
        RecoverySessionCheckpoints.Clear();
        RecoveryIntegrityAudit.Clear();
        RecoveryRollbackPoints.Clear();
        RecoveryRollbackActions.Clear();
        RecoveryRollbackAuditLog.Clear();
        RecoveryReleaseFreezeModules.Clear();
        RecoveryReleaseFreezeChecklist.Clear();
        CommercialRecoveryWizardSteps.Clear();
        CommercialRecoveryProblemCards.Clear();
        CommercialRecoveryRecommendations.Clear();
        GuidedRecoveryNextActions.Clear();
        GuidedRecoveryDecisionItems.Clear();
        GuidedRecoveryHints.Clear();
        CommercialUxHealthCards.Clear();
        CommercialUxNavigationItems.Clear();
        CommercialUxFunnelSteps.Clear();
        RecoveryCommandCenterCommands.Clear();
        RecoveryCommandCenterPriorityQueue.Clear();
        RecoveryCommandCenterQuickActions.Clear();
        RecoveryAutomationWorkflows.Clear();
        RecoveryAutomationGates.Clear();
        RecoveryAutomationQueue.Clear();
        RecoveryPresets.Clear();
        RecoveryUserProfiles.Clear();
        RecoveryProfileRules.Clear();
        RecoveryClientSummaryItems.Clear();
        RecoveryExportArtifacts.Clear();
        RecoveryReportFindings.Clear();
        RecoveryReportRecommendations.Clear();
        RecoveryQualityGates.Clear();
        RecoveryQualityFindings.Clear();
        RecoveryQualityActions.Clear();
        RecoveryReleaseReadinessAreas.Clear();
        RecoveryReleaseReadinessMilestones.Clear();
        RecoveryReleasePackageItems.Clear();
        AiRecoveryFingerprints.Clear();
        AiRecoveryOriginGroups.Clear();
        AiRecoveryCandidates.Clear();
        AiRecoverySuggestions.Clear();
        AiRecoveryKnowledgeRecords.Clear();
        AiRecoveryPatterns.Clear();
        AiRecoveryPatternActions.Clear();
        AiRecoverySimilarMatchGroups.Clear();
        AiRecoverySimilarMatchMembers.Clear();
        AiRecoveryAutoRecommendations.Clear();
        AiRecoveryAutoActionPlans.Clear();
        AiRecoveryCommercialDecisions.Clear();
        AiRecoveryCommercialPackages.Clear();
        AiRecoveryCommercialRisks.Clear();
        AiRecoveryValidationResults.Clear();
        AiRecoveryValidationAuditLog.Clear();
        AiRecoveryExplainabilityReport.Clear();
        AiRecoveryExecutionPlans.Clear();
        AiRecoveryExecutionSteps.Clear();
        AiRecoverySafetyEvents.Clear();
        RecoveryReport = IntelligentAssetRecoveryReport.Empty;
        RecoveryMissingCount = 0;
        RecoveryPackagePlanCount = 0;
        RecoveryHighConfidenceCount = 0;
        RecoveryMediumConfidenceCount = 0;
        RecoveryLowConfidenceCount = 0;
        RecoveryOverallConfidence = 0;
        RecoveryExecutionPlanCount = 0;
        RecoveryReadyToRecoverCount = 0;
        RecoveryBlockedByRiskCount = 0;
        AutomaticRecoveryOperationCount = 0;
        AutomaticRecoveryReadyCount = 0;
        AutomaticRecoveryBlockedCount = 0;
        RecoveryValidationReport = RecoveryValidationReport.Empty;
        RecoveryValidationCheckCount = 0;
        RecoveryValidationWarningCount = 0;
        RecoveryValidationFailedCount = 0;
        RecoveryReleaseScore = 0;
        RecoverySessionStatus = "Not built";
        RecoverySessionCheckpointCount = 0;
        RecoveryIntegrityStatus = "Not built";
        RecoveryIntegrityScore = 0;
        RecoveryIntegrityBlockedCount = 0;
        RecoveryIntegrityWarningCount = 0;
        RecoveryRollbackReport = RecoveryRollbackReport.Empty;
        RecoveryRollbackStatus = "Not built";
        RecoveryRollbackPointCount = 0;
        RecoveryRollbackAvailableCount = 0;
        RecoveryRollbackBlockedCount = 0;
        RecoveryRollbackReadinessScore = 0;
        RecoveryReleaseFreezeReport = RecoveryReleaseFreezeReport.Empty;
        RecoveryReleaseFreezeStatus = "Not built";
        RecoveryReleaseFreezeScore = 0;
        CommercialRecoveryWorkspace = CommercialRecoveryWorkspaceSummary.Empty;
        CommercialWorkspaceStatus = "Not built";
        CommercialWorkspaceScore = 0;
        CommercialWorkspaceWizardStepCount = 0;
        CommercialWorkspaceReadyCardCount = 0;
        CommercialWorkspaceReviewCardCount = 0;
        CommercialWorkspaceBlockedCardCount = 0;
        GuidedRecoveryAssistant = GuidedRecoveryAssistantSummary.Empty;
        CommercialUxOverview = CommercialUxOverviewSummary.Empty;
        RecoveryCommandCenter = RecoveryCommandCenterSummary.Empty;
        RecoveryWorkflowAutomation = RecoveryWorkflowAutomationSummary.Empty;
        GuidedAssistantStatus = "Not built";
        GuidedAssistantScore = 0;
        GuidedAssistantNextActionCount = 0;
        GuidedAssistantHighPriorityCount = 0;
        GuidedAssistantManualReviewCount = 0;
        CommercialUxOverviewStatus = "Not built";
        CommercialUxOverviewScore = 0;
        CommercialUxHealthCardCount = 0;
        CommercialUxNavigationItemCount = 0;
        CommercialUxFunnelStepCount = 0;
        CommercialUxReviewActionCount = 0;
        CommercialUxBlockedActionCount = 0;
        RecoveryCommandCenterStatus = "Not built";
        RecoveryCommandCenterScore = 0;
        RecoveryCommandCenterCommandCount = 0;
        RecoveryCommandCenterReadyCount = 0;
        RecoveryCommandCenterReviewCount = 0;
        RecoveryCommandCenterBlockedCount = 0;
        RecoveryAutomationStatus = "Not built";
        RecoveryAutomationScore = 0;
        RecoveryAutomationWorkflowCount = 0;
        RecoveryAutomationReadyCount = 0;
        RecoveryAutomationReviewCount = 0;
        RecoveryAutomationBlockedCount = 0;
        RecoveryAutomationGateCount = 0;
        RecoveryAutomationQueueCount = 0;
        RecoveryReleaseReadyModuleCount = 0;
        RecoveryReleaseReviewModuleCount = 0;
        RecoveryReleaseBlockedModuleCount = 0;
        RecoveryReleaseBlockingIssueCount = 0;
        RecoveryClientReportStatus = "Not built";
        RecoveryClientReportScore = 0;
        RecoveryClientSummaryCount = 0;
        RecoveryExportArtifactCount = 0;
        RecoveryReportFindingCount = 0;
        RecoveryReportRecommendationCount = 0;
        RecoveryClientReport = RecoveryClientReportSummary.Empty;
        RecoveryQualityGateAudit = RecoveryQualityGateAuditSummary.Empty;
        RecoveryQualityGateStatus = "Not built";
        RecoveryQualityGateScore = 0;
        RecoveryQualityGateCount = 0;
        RecoveryQualityReadyGateCount = 0;
        RecoveryQualityReviewGateCount = 0;
        RecoveryQualityBlockedGateCount = 0;
        RecoveryReleaseReadiness = RecoveryReleaseReadinessSummary.Empty;
        RecoveryReleaseReadinessStatus = "Not built";
        RecoveryReleaseReadinessScore = 0;
        RecoveryReleaseReadinessAreaCount = 0;
        RecoveryReleaseReadinessReadyCount = 0;
        RecoveryReleaseReadinessReviewCount = 0;
        RecoveryReleaseReadinessBlockedCount = 0;
        RecoveryReleaseMilestoneCount = 0;
        RecoveryReleasePackageItemCount = 0;

        var missingSnapshot = MissingAssets.ToList();
        var librarySnapshot = LibraryManagementReport;
        var result = await Task.Run(() => _recoveryPlatform.Build(routePath, assetsPath, missingSnapshot, librarySnapshot), token);
        RecoveryReport = result;

        foreach (var item in result.RecoveryCards) RecoveryAssetCards.Add(item);
        foreach (var item in result.PackagePlans) RecoveryPackagePlans.Add(item);
        foreach (var item in result.ActionSteps) RecoveryActionSteps.Add(item);
        foreach (var item in result.CandidateMatches) RecoveryCandidateMatches.Add(item);
        foreach (var item in result.ExecutionPlan) RecoveryExecutionPlan.Add(item);
        foreach (var item in result.Risks) RecoveryRisks.Add(item);
        foreach (var item in result.AutomaticRecovery.Operations) AutomaticRecoveryOperations.Add(item);
        foreach (var item in result.AutomaticRecovery.TransactionLog) AutomaticRecoveryLog.Add(item);
        RecoveryValidationReport = result.ValidationReport;
        foreach (var item in result.ValidationReport.Checks) RecoveryValidationChecks.Add(item);
        foreach (var item in result.ValidationReport.ReportItems) RecoveryReportItems.Add(item);

        RecoveryMissingCount = result.MissingCount;
        RecoveryPackagePlanCount = result.PackagePlanCount;
        RecoveryHighConfidenceCount = result.HighConfidenceCount;
        RecoveryMediumConfidenceCount = result.MediumConfidenceCount;
        RecoveryLowConfidenceCount = result.LowConfidenceCount;
        RecoveryOverallConfidence = result.OverallConfidence;
        RecoveryExecutionPlanCount = result.ExecutionPlanCount;
        RecoveryReadyToRecoverCount = result.ReadyToRecoverCount;
        RecoveryBlockedByRiskCount = result.BlockedByRiskCount;
        AutomaticRecoveryOperationCount = result.AutomaticRecoveryOperationCount;
        AutomaticRecoveryReadyCount = result.AutomaticRecoveryReadyCount;
        AutomaticRecoveryBlockedCount = result.AutomaticRecoveryBlockedCount;
        RecoveryValidationCheckCount = result.ValidationReport.TotalChecks;
        RecoveryValidationWarningCount = result.ValidationReport.WarningChecks;
        RecoveryValidationFailedCount = result.ValidationReport.FailedChecks;
        RecoveryReleaseScore = result.ValidationReport.ReleaseScore;
        RecoveryIntegrityReport = _recoveryIntegrityGuard.Audit(result);
        result.IntegrityReport = RecoveryIntegrityReport;
        RecoveryRollbackReport = _recoveryRollbackManager.BuildRollbackPlan(result);
        result.RollbackReport = RecoveryRollbackReport;
        RecoverySession = _recoverySessionManager.CreateSession(result, RecoverySessionHistory);
        RecoverySession.RollbackReport = RecoveryRollbackReport;
        RecoveryReleaseFreezeReport = _releaseFreeze.BuildFreezeReport(result, RecoverySession);
        result.ReleaseFreezeReport = RecoveryReleaseFreezeReport;
        CommercialRecoveryWorkspace = _commercialRecoveryWorkspace.Build(result, RecoverySession, RecoveryReleaseFreezeReport);
        GuidedRecoveryAssistant = _guidedRecoveryAssistant.Build(CommercialRecoveryWorkspace, result);
        CommercialUxOverview = _commercialUxOverview.Build(CommercialRecoveryWorkspace, GuidedRecoveryAssistant, result);
        RecoveryCommandCenter = _recoveryCommandCenter.Build(CommercialUxOverview, CommercialRecoveryWorkspace, GuidedRecoveryAssistant, result);
        RecoveryWorkflowAutomation = _workflowAutomation.Build(RecoveryCommandCenter, CommercialUxOverview, GuidedRecoveryAssistant, result);
        RecoveryPresetProfiles = _presetProfiles.Build(RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialRecoveryWorkspace, result);
        RecoveryClientReport = _clientReportExport.Build(RecoveryPresetProfiles, RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialRecoveryWorkspace, result);
        RecoveryQualityGateAudit = _qualityGateAudit.Build(RecoveryClientReport, RecoveryPresetProfiles, RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialUxOverview, result);
        RecoveryReleaseReadiness = _releaseReadinessCenter.Build(RecoveryQualityGateAudit, RecoveryClientReport, RecoveryPresetProfiles, RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialRecoveryWorkspace, result);
        RecoverySession.ReleaseFreezeReport = RecoveryReleaseFreezeReport;
        RecoveryIntegrityReport = RecoverySession.IntegrityReport;
        RecoverySessionCheckpoints.Clear();
        foreach (var item in RecoverySession.Checkpoints) RecoverySessionCheckpoints.Add(item);
        RecoverySessionHistory.Clear();
        foreach (var item in RecoverySession.History) RecoverySessionHistory.Add(item);
        RecoveryIntegrityAudit.Clear();
        foreach (var item in RecoveryIntegrityReport.Items) RecoveryIntegrityAudit.Add(item);
        foreach (var item in RecoveryRollbackReport.RollbackPoints) RecoveryRollbackPoints.Add(item);
        foreach (var item in RecoveryRollbackReport.Actions) RecoveryRollbackActions.Add(item);
        foreach (var item in RecoveryRollbackReport.AuditLog) RecoveryRollbackAuditLog.Add(item);
        foreach (var item in RecoveryReleaseFreezeReport.Modules) RecoveryReleaseFreezeModules.Add(item);
        foreach (var item in RecoveryReleaseFreezeReport.Checklist) RecoveryReleaseFreezeChecklist.Add(item);
        foreach (var item in CommercialRecoveryWorkspace.WizardSteps) CommercialRecoveryWizardSteps.Add(item);
        foreach (var item in CommercialRecoveryWorkspace.ProblemCards) CommercialRecoveryProblemCards.Add(item);
        foreach (var item in CommercialRecoveryWorkspace.Recommendations) CommercialRecoveryRecommendations.Add(item);
        foreach (var item in GuidedRecoveryAssistant.NextActions) GuidedRecoveryNextActions.Add(item);
        foreach (var item in GuidedRecoveryAssistant.DecisionItems) GuidedRecoveryDecisionItems.Add(item);
        foreach (var item in GuidedRecoveryAssistant.UserHints) GuidedRecoveryHints.Add(item);
        foreach (var item in CommercialUxOverview.HealthCards) CommercialUxHealthCards.Add(item);
        foreach (var item in CommercialUxOverview.NavigationItems) CommercialUxNavigationItems.Add(item);
        foreach (var item in CommercialUxOverview.FunnelSteps) CommercialUxFunnelSteps.Add(item);
        foreach (var item in RecoveryCommandCenter.Commands) RecoveryCommandCenterCommands.Add(item);
        foreach (var item in RecoveryCommandCenter.PriorityQueue) RecoveryCommandCenterPriorityQueue.Add(item);
        foreach (var item in RecoveryCommandCenter.QuickActions) RecoveryCommandCenterQuickActions.Add(item);
        foreach (var item in RecoveryWorkflowAutomation.Workflows) RecoveryAutomationWorkflows.Add(item);
        foreach (var item in RecoveryWorkflowAutomation.Gates) RecoveryAutomationGates.Add(item);
        foreach (var item in RecoveryWorkflowAutomation.Queue) RecoveryAutomationQueue.Add(item);
        foreach (var item in RecoveryPresetProfiles.Presets) RecoveryPresets.Add(item);
        foreach (var item in RecoveryPresetProfiles.UserProfiles) RecoveryUserProfiles.Add(item);
        foreach (var item in RecoveryPresetProfiles.ProfileRules) RecoveryProfileRules.Add(item);
        foreach (var item in RecoveryClientReport.ClientSummaryItems) RecoveryClientSummaryItems.Add(item);
        foreach (var item in RecoveryClientReport.ExportArtifacts) RecoveryExportArtifacts.Add(item);
        foreach (var item in RecoveryClientReport.Findings) RecoveryReportFindings.Add(item);
        foreach (var item in RecoveryClientReport.Recommendations) RecoveryReportRecommendations.Add(item);
        foreach (var item in RecoveryQualityGateAudit.Gates) RecoveryQualityGates.Add(item);
        foreach (var item in RecoveryQualityGateAudit.Findings) RecoveryQualityFindings.Add(item);
        foreach (var item in RecoveryQualityGateAudit.Actions) RecoveryQualityActions.Add(item);
        foreach (var item in RecoveryReleaseReadiness.Areas) RecoveryReleaseReadinessAreas.Add(item);
        foreach (var item in RecoveryReleaseReadiness.Milestones) RecoveryReleaseReadinessMilestones.Add(item);
        foreach (var item in RecoveryReleaseReadiness.PackageItems) RecoveryReleasePackageItems.Add(item);
        RecoverySessionStatus = RecoverySession.SessionStatus;
        RecoverySessionHistoryCount = RecoverySessionHistory.Count;
        RecoverySessionCheckpointCount = RecoverySessionCheckpoints.Count;
        RecoveryIntegrityStatus = RecoveryIntegrityReport.Status;
        RecoveryIntegrityScore = RecoveryIntegrityReport.IntegrityScore;
        RecoveryIntegrityBlockedCount = RecoveryIntegrityReport.BlockedChecks;
        RecoveryIntegrityWarningCount = RecoveryIntegrityReport.WarningChecks;
        RecoveryRollbackStatus = RecoveryRollbackReport.Status;
        RecoveryRollbackPointCount = RecoveryRollbackReport.RollbackPointCount;
        RecoveryRollbackAvailableCount = RecoveryRollbackReport.AvailableRollbackCount;
        RecoveryRollbackBlockedCount = RecoveryRollbackReport.BlockedRollbackCount;
        RecoveryRollbackReadinessScore = RecoveryRollbackReport.RollbackReadinessScore;
        ApplyReleaseFreezeCounters();
        ApplyCommercialWorkspaceCounters();
        ApplyGuidedRecoveryAssistantCounters();
        ApplyCommercialUxOverviewCounters();
        ApplyRecoveryCommandCenterCounters();
        ApplyRecoveryWorkflowAutomationCounters();
        ApplyRecoveryPresetProfileCounters();
        ApplyRecoveryClientReportCounters();
        ApplyRecoveryQualityGateCounters();
        ApplyRecoveryReleaseReadinessCounters();
        Status = RecoveryReleaseReadiness.Summary;
    }

    public void ExportRecoveryPlatformJson(string filePath)
    {
        _recoveryPlatform.ExportJson(filePath, RecoveryReport);
    }

    public void SaveRecoverySession(string filePath)
    {
        if (RecoverySession == RecoverySessionSnapshot.Empty || RecoverySession.RecoveryReport.MissingCount == 0)
        {
            RecoverySession = _recoverySessionManager.CreateSession(RecoveryReport, RecoverySessionHistory);
        }
        _recoverySessionManager.Save(filePath, RecoverySession);
        Status = "RC11.1 recovery session saved: " + filePath;
    }

    public void LoadRecoverySession(string filePath)
    {
        var session = _recoverySessionManager.Load(filePath);
        ApplyRecoverySession(session);
        Status = session.Summary;
    }

    private void ApplyRecoverySession(RecoverySessionSnapshot session)
    {
        RecoverySession = session;
        var result = session.RecoveryReport ?? IntelligentAssetRecoveryReport.Empty;
        RecoveryReport = result;
        RecoveryValidationReport = result.ValidationReport ?? RecoveryValidationReport.Empty;
        RecoveryIntegrityReport = result.IntegrityReport ?? RecoveryIntegrityReport.Empty;
        if (RecoveryIntegrityReport.TotalChecks == 0) RecoveryIntegrityReport = _recoveryIntegrityGuard.Audit(result, session);
        RecoveryRollbackReport = result.RollbackReport ?? session.RollbackReport ?? RecoveryRollbackReport.Empty;
        if (RecoveryRollbackReport.RollbackPointCount == 0) RecoveryRollbackReport = _recoveryRollbackManager.BuildRollbackPlan(result);
        RecoveryReleaseFreezeReport = result.ReleaseFreezeReport ?? session.ReleaseFreezeReport ?? RecoveryReleaseFreezeReport.Empty;
        if (RecoveryReleaseFreezeReport.ModuleCount == 0) RecoveryReleaseFreezeReport = _releaseFreeze.BuildFreezeReport(result, session);
        CommercialRecoveryWorkspace = _commercialRecoveryWorkspace.Build(result, session, RecoveryReleaseFreezeReport);
        GuidedRecoveryAssistant = _guidedRecoveryAssistant.Build(CommercialRecoveryWorkspace, result);
        CommercialUxOverview = _commercialUxOverview.Build(CommercialRecoveryWorkspace, GuidedRecoveryAssistant, result);
        RecoveryCommandCenter = _recoveryCommandCenter.Build(CommercialUxOverview, CommercialRecoveryWorkspace, GuidedRecoveryAssistant, result);
        RecoveryWorkflowAutomation = _workflowAutomation.Build(RecoveryCommandCenter, CommercialUxOverview, GuidedRecoveryAssistant, result);
        RecoveryPresetProfiles = _presetProfiles.Build(RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialRecoveryWorkspace, result);
        RecoveryClientReport = _clientReportExport.Build(RecoveryPresetProfiles, RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialRecoveryWorkspace, result);
        RecoveryQualityGateAudit = _qualityGateAudit.Build(RecoveryClientReport, RecoveryPresetProfiles, RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialUxOverview, result);
        RecoveryReleaseReadiness = _releaseReadinessCenter.Build(RecoveryQualityGateAudit, RecoveryClientReport, RecoveryPresetProfiles, RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialRecoveryWorkspace, result);

        RecoveryAssetCards.Clear();
        RecoveryPackagePlans.Clear();
        RecoveryActionSteps.Clear();
        RecoveryCandidateMatches.Clear();
        RecoveryExecutionPlan.Clear();
        RecoveryRisks.Clear();
        AutomaticRecoveryOperations.Clear();
        AutomaticRecoveryLog.Clear();
        RecoveryValidationChecks.Clear();
        RecoveryReportItems.Clear();
        RecoverySessionCheckpoints.Clear();
        RecoverySessionHistory.Clear();
        RecoveryIntegrityAudit.Clear();
        RecoveryRollbackPoints.Clear();
        RecoveryRollbackActions.Clear();
        RecoveryRollbackAuditLog.Clear();
        RecoveryReleaseFreezeModules.Clear();
        RecoveryReleaseFreezeChecklist.Clear();
        CommercialRecoveryWizardSteps.Clear();
        CommercialRecoveryProblemCards.Clear();
        CommercialRecoveryRecommendations.Clear();
        GuidedRecoveryNextActions.Clear();
        GuidedRecoveryDecisionItems.Clear();
        GuidedRecoveryHints.Clear();
        CommercialUxHealthCards.Clear();
        CommercialUxNavigationItems.Clear();
        CommercialUxFunnelSteps.Clear();
        RecoveryCommandCenterCommands.Clear();
        RecoveryCommandCenterPriorityQueue.Clear();
        RecoveryCommandCenterQuickActions.Clear();
        RecoveryAutomationWorkflows.Clear();
        RecoveryAutomationGates.Clear();
        RecoveryAutomationQueue.Clear();
        RecoveryPresets.Clear();
        RecoveryUserProfiles.Clear();
        RecoveryProfileRules.Clear();
        RecoveryClientSummaryItems.Clear();
        RecoveryExportArtifacts.Clear();
        RecoveryReportFindings.Clear();
        RecoveryReportRecommendations.Clear();
        RecoveryReleaseReadinessAreas.Clear();
        RecoveryReleaseReadinessMilestones.Clear();
        RecoveryReleasePackageItems.Clear();
        AiRecoveryFingerprints.Clear();
        AiRecoveryOriginGroups.Clear();
        AiRecoveryCandidates.Clear();
        AiRecoverySuggestions.Clear();
        AiRecoveryKnowledgeRecords.Clear();
        AiRecoveryPatterns.Clear();
        AiRecoveryPatternActions.Clear();
        AiRecoverySimilarMatchGroups.Clear();
        AiRecoverySimilarMatchMembers.Clear();
        AiRecoveryAutoRecommendations.Clear();
        AiRecoveryAutoActionPlans.Clear();
        AiRecoveryCommercialDecisions.Clear();
        AiRecoveryCommercialPackages.Clear();
        AiRecoveryCommercialRisks.Clear();
        AiRecoveryValidationResults.Clear();
        AiRecoveryValidationAuditLog.Clear();
        AiRecoveryExplainabilityReport.Clear();
        AiRecoveryExecutionPlans.Clear();
        AiRecoveryExecutionSteps.Clear();
        AiRecoverySafetyEvents.Clear();

        foreach (var item in result.RecoveryCards) RecoveryAssetCards.Add(item);
        foreach (var item in result.PackagePlans) RecoveryPackagePlans.Add(item);
        foreach (var item in result.ActionSteps) RecoveryActionSteps.Add(item);
        foreach (var item in result.CandidateMatches) RecoveryCandidateMatches.Add(item);
        foreach (var item in result.ExecutionPlan) RecoveryExecutionPlan.Add(item);
        foreach (var item in result.Risks) RecoveryRisks.Add(item);
        foreach (var item in result.AutomaticRecovery.Operations) AutomaticRecoveryOperations.Add(item);
        foreach (var item in result.AutomaticRecovery.TransactionLog) AutomaticRecoveryLog.Add(item);
        foreach (var item in RecoveryValidationReport.Checks) RecoveryValidationChecks.Add(item);
        foreach (var item in RecoveryValidationReport.ReportItems) RecoveryReportItems.Add(item);
        foreach (var item in session.Checkpoints) RecoverySessionCheckpoints.Add(item);
        foreach (var item in session.History) RecoverySessionHistory.Add(item);
        foreach (var item in RecoveryIntegrityReport.Items) RecoveryIntegrityAudit.Add(item);
        foreach (var item in RecoveryRollbackReport.RollbackPoints) RecoveryRollbackPoints.Add(item);
        foreach (var item in RecoveryRollbackReport.Actions) RecoveryRollbackActions.Add(item);
        foreach (var item in RecoveryRollbackReport.AuditLog) RecoveryRollbackAuditLog.Add(item);
        foreach (var item in RecoveryReleaseFreezeReport.Modules) RecoveryReleaseFreezeModules.Add(item);
        foreach (var item in RecoveryReleaseFreezeReport.Checklist) RecoveryReleaseFreezeChecklist.Add(item);
        foreach (var item in CommercialRecoveryWorkspace.WizardSteps) CommercialRecoveryWizardSteps.Add(item);
        foreach (var item in CommercialRecoveryWorkspace.ProblemCards) CommercialRecoveryProblemCards.Add(item);
        foreach (var item in CommercialRecoveryWorkspace.Recommendations) CommercialRecoveryRecommendations.Add(item);
        foreach (var item in GuidedRecoveryAssistant.NextActions) GuidedRecoveryNextActions.Add(item);
        foreach (var item in GuidedRecoveryAssistant.DecisionItems) GuidedRecoveryDecisionItems.Add(item);
        foreach (var item in GuidedRecoveryAssistant.UserHints) GuidedRecoveryHints.Add(item);
        foreach (var item in CommercialUxOverview.HealthCards) CommercialUxHealthCards.Add(item);
        foreach (var item in CommercialUxOverview.NavigationItems) CommercialUxNavigationItems.Add(item);
        foreach (var item in CommercialUxOverview.FunnelSteps) CommercialUxFunnelSteps.Add(item);
        foreach (var item in RecoveryCommandCenter.Commands) RecoveryCommandCenterCommands.Add(item);
        foreach (var item in RecoveryCommandCenter.PriorityQueue) RecoveryCommandCenterPriorityQueue.Add(item);
        foreach (var item in RecoveryCommandCenter.QuickActions) RecoveryCommandCenterQuickActions.Add(item);
        foreach (var item in RecoveryWorkflowAutomation.Workflows) RecoveryAutomationWorkflows.Add(item);
        foreach (var item in RecoveryWorkflowAutomation.Gates) RecoveryAutomationGates.Add(item);
        foreach (var item in RecoveryWorkflowAutomation.Queue) RecoveryAutomationQueue.Add(item);
        foreach (var item in RecoveryPresetProfiles.Presets) RecoveryPresets.Add(item);
        foreach (var item in RecoveryPresetProfiles.UserProfiles) RecoveryUserProfiles.Add(item);
        foreach (var item in RecoveryPresetProfiles.ProfileRules) RecoveryProfileRules.Add(item);
        foreach (var item in RecoveryClientReport.ClientSummaryItems) RecoveryClientSummaryItems.Add(item);
        foreach (var item in RecoveryClientReport.ExportArtifacts) RecoveryExportArtifacts.Add(item);
        foreach (var item in RecoveryClientReport.Findings) RecoveryReportFindings.Add(item);
        foreach (var item in RecoveryClientReport.Recommendations) RecoveryReportRecommendations.Add(item);
        RecoveryQualityGateAudit = _qualityGateAudit.Build(RecoveryClientReport, RecoveryPresetProfiles, RecoveryWorkflowAutomation, RecoveryCommandCenter, CommercialUxOverview, result);
        RecoveryQualityGates.Clear();
        RecoveryQualityFindings.Clear();
        RecoveryQualityActions.Clear();
        foreach (var item in RecoveryQualityGateAudit.Gates) RecoveryQualityGates.Add(item);
        foreach (var item in RecoveryQualityGateAudit.Findings) RecoveryQualityFindings.Add(item);
        foreach (var item in RecoveryQualityGateAudit.Actions) RecoveryQualityActions.Add(item);
        foreach (var item in RecoveryReleaseReadiness.Areas) RecoveryReleaseReadinessAreas.Add(item);
        foreach (var item in RecoveryReleaseReadiness.Milestones) RecoveryReleaseReadinessMilestones.Add(item);
        foreach (var item in RecoveryReleaseReadiness.PackageItems) RecoveryReleasePackageItems.Add(item);

        RecoveryMissingCount = result.MissingCount;
        RecoveryPackagePlanCount = result.PackagePlanCount;
        RecoveryHighConfidenceCount = result.HighConfidenceCount;
        RecoveryMediumConfidenceCount = result.MediumConfidenceCount;
        RecoveryLowConfidenceCount = result.LowConfidenceCount;
        RecoveryOverallConfidence = result.OverallConfidence;
        RecoveryExecutionPlanCount = result.ExecutionPlanCount;
        RecoveryReadyToRecoverCount = result.ReadyToRecoverCount;
        RecoveryBlockedByRiskCount = result.BlockedByRiskCount;
        AutomaticRecoveryOperationCount = result.AutomaticRecoveryOperationCount;
        AutomaticRecoveryReadyCount = result.AutomaticRecoveryReadyCount;
        AutomaticRecoveryBlockedCount = result.AutomaticRecoveryBlockedCount;
        RecoveryValidationCheckCount = RecoveryValidationReport.TotalChecks;
        RecoveryValidationWarningCount = RecoveryValidationReport.WarningChecks;
        RecoveryValidationFailedCount = RecoveryValidationReport.FailedChecks;
        RecoveryReleaseScore = RecoveryValidationReport.ReleaseScore;
        RecoverySessionStatus = session.SessionStatus;
        RecoverySessionHistoryCount = RecoverySessionHistory.Count;
        RecoverySessionCheckpointCount = RecoverySessionCheckpoints.Count;
        RecoveryIntegrityStatus = RecoveryIntegrityReport.Status;
        RecoveryIntegrityScore = RecoveryIntegrityReport.IntegrityScore;
        RecoveryIntegrityBlockedCount = RecoveryIntegrityReport.BlockedChecks;
        RecoveryIntegrityWarningCount = RecoveryIntegrityReport.WarningChecks;
        RecoveryRollbackStatus = RecoveryRollbackReport.Status;
        RecoveryRollbackPointCount = RecoveryRollbackReport.RollbackPointCount;
        RecoveryRollbackAvailableCount = RecoveryRollbackReport.AvailableRollbackCount;
        RecoveryRollbackBlockedCount = RecoveryRollbackReport.BlockedRollbackCount;
        RecoveryRollbackReadinessScore = RecoveryRollbackReport.RollbackReadinessScore;
        ApplyReleaseFreezeCounters();
        ApplyCommercialWorkspaceCounters();
        ApplyGuidedRecoveryAssistantCounters();
        ApplyCommercialUxOverviewCounters();
        ApplyRecoveryCommandCenterCounters();
        ApplyRecoveryWorkflowAutomationCounters();
        ApplyRecoveryPresetProfileCounters();
        ApplyRecoveryClientReportCounters();
        ApplyRecoveryQualityGateCounters();
        ApplyRecoveryReleaseReadinessCounters();
    }

    public void ExportRecoveryQualityGateJson(string filePath)
    {
        _qualityGateAudit.ExportJson(filePath, RecoveryQualityGateAudit);
    }

    public void ExportRecoveryReleaseReadinessJson(string filePath)
    {
        _releaseReadinessCenter.ExportJson(filePath, RecoveryReleaseReadiness);
    }

    public void ExportRecoveryClientReportJson(string filePath)
    {
        _clientReportExport.ExportJson(filePath, RecoveryClientReport);
    }

    public void ExportRecoveryClientReportText(string filePath)
    {
        _clientReportExport.ExportClientText(filePath, RecoveryClientReport);
    }

    public void ExportCommercialRecoveryWorkspaceJson(string filePath)
    {
        _commercialRecoveryWorkspace.ExportJson(filePath, CommercialRecoveryWorkspace);
    }

    public void ExportGuidedRecoveryAssistantJson(string filePath)
    {
        _guidedRecoveryAssistant.ExportJson(filePath, GuidedRecoveryAssistant);
    }

    public void ExportCommercialUxOverviewJson(string filePath)
    {
        _commercialUxOverview.ExportJson(filePath, CommercialUxOverview);
    }

    public void ExportRecoveryCommandCenterJson(string filePath)
    {
        _recoveryCommandCenter.ExportJson(filePath, RecoveryCommandCenter);
    }

    public void ExportRecoveryWorkflowAutomationJson(string filePath)
    {
        _workflowAutomation.ExportJson(filePath, RecoveryWorkflowAutomation);
    }

    public void ExportRecoveryPresetProfilesJson(string filePath)
    {
        _presetProfiles.ExportJson(filePath, RecoveryPresetProfiles);
    }

    public void ExportRecoveryReleaseFreezeJson(string filePath)
    {
        _releaseFreeze.ExportJson(filePath, RecoveryReleaseFreezeReport);
    }

    private void ApplyReleaseFreezeCounters()
    {
        RecoveryReleaseFreezeStatus = RecoveryReleaseFreezeReport.Status;
        RecoveryReleaseFreezeScore = RecoveryReleaseFreezeReport.FreezeScore;
        RecoveryReleaseReadyModuleCount = RecoveryReleaseFreezeReport.ReadyModuleCount;
        RecoveryReleaseReviewModuleCount = RecoveryReleaseFreezeReport.ReviewModuleCount;
        RecoveryReleaseBlockedModuleCount = RecoveryReleaseFreezeReport.BlockedModuleCount;
        RecoveryReleaseBlockingIssueCount = RecoveryReleaseFreezeReport.BlockingIssueCount;
    }

    private void ApplyCommercialWorkspaceCounters()
    {
        CommercialWorkspaceStatus = CommercialRecoveryWorkspace.WorkspaceStatus;
        CommercialWorkspaceScore = CommercialRecoveryWorkspace.WorkspaceScore;
        CommercialWorkspaceWizardStepCount = CommercialRecoveryWorkspace.WizardStepCount;
        CommercialWorkspaceReadyCardCount = CommercialRecoveryWorkspace.ReadyProblemCardCount;
        CommercialWorkspaceReviewCardCount = CommercialRecoveryWorkspace.ReviewProblemCardCount;
        CommercialWorkspaceBlockedCardCount = CommercialRecoveryWorkspace.BlockedProblemCardCount;
    }

    private void ApplyGuidedRecoveryAssistantCounters()
    {
        GuidedAssistantStatus = GuidedRecoveryAssistant.AssistantStatus;
        GuidedAssistantScore = GuidedRecoveryAssistant.AssistantScore;
        GuidedAssistantNextActionCount = GuidedRecoveryAssistant.NextActionCount;
        GuidedAssistantHighPriorityCount = GuidedRecoveryAssistant.HighPriorityActionCount;
        GuidedAssistantManualReviewCount = GuidedRecoveryAssistant.ManualReviewCount;
    }

    private void ApplyCommercialUxOverviewCounters()
    {
        CommercialUxOverviewStatus = CommercialUxOverview.OverviewStatus;
        CommercialUxOverviewScore = CommercialUxOverview.OverviewScore;
        CommercialUxHealthCardCount = CommercialUxOverview.HealthCardCount;
        CommercialUxNavigationItemCount = CommercialUxOverview.NavigationItemCount;
        CommercialUxFunnelStepCount = CommercialUxOverview.FunnelStepCount;
        CommercialUxReviewActionCount = CommercialUxOverview.ReviewActionCount;
        CommercialUxBlockedActionCount = CommercialUxOverview.BlockedActionCount;
    }

    private void ApplyRecoveryCommandCenterCounters()
    {
        RecoveryCommandCenterStatus = RecoveryCommandCenter.CommandStatus;
        RecoveryCommandCenterScore = RecoveryCommandCenter.CommandScore;
        RecoveryCommandCenterCommandCount = RecoveryCommandCenter.CommandCount;
        RecoveryCommandCenterReadyCount = RecoveryCommandCenter.ReadyCommandCount;
        RecoveryCommandCenterReviewCount = RecoveryCommandCenter.ReviewCommandCount;
        RecoveryCommandCenterBlockedCount = RecoveryCommandCenter.BlockedCommandCount;
    }

    private void ApplyRecoveryWorkflowAutomationCounters()
    {
        RecoveryAutomationStatus = RecoveryWorkflowAutomation.AutomationStatus;
        RecoveryAutomationScore = RecoveryWorkflowAutomation.AutomationScore;
        RecoveryAutomationWorkflowCount = RecoveryWorkflowAutomation.WorkflowCount;
        RecoveryAutomationReadyCount = RecoveryWorkflowAutomation.ReadyWorkflowCount;
        RecoveryAutomationReviewCount = RecoveryWorkflowAutomation.ReviewWorkflowCount;
        RecoveryAutomationBlockedCount = RecoveryWorkflowAutomation.BlockedWorkflowCount;
        RecoveryAutomationGateCount = RecoveryWorkflowAutomation.GateCount;
        RecoveryAutomationQueueCount = RecoveryWorkflowAutomation.QueueItemCount;
    }

    private void ApplyRecoveryPresetProfileCounters()
    {
        RecoveryPresetProfileStatus = RecoveryPresetProfiles.ProfileStatus;
        RecoveryPresetProfileScore = RecoveryPresetProfiles.ProfileScore;
        RecoveryPresetCount = RecoveryPresetProfiles.PresetCount;
        RecoveryRecommendedPresetCount = RecoveryPresetProfiles.RecommendedPresetCount;
        RecoveryUserProfileCount = RecoveryPresetProfiles.UserProfileCount;
        RecoveryProfileRuleCount = RecoveryPresetProfiles.ProfileRuleCount;
        RecoverySelectedPresetName = RecoveryPresetProfiles.SelectedPresetName;
    }

    private void ApplyRecoveryClientReportCounters()
    {
        RecoveryClientReportStatus = RecoveryClientReport.ReportStatus;
        RecoveryClientReportScore = RecoveryClientReport.ReportScore;
        RecoveryClientSummaryCount = RecoveryClientReport.ClientSummaryCount;
        RecoveryExportArtifactCount = RecoveryClientReport.ExportArtifactCount;
        RecoveryReportFindingCount = RecoveryClientReport.FindingCount;
        RecoveryReportRecommendationCount = RecoveryClientReport.RecommendationCount;
    }

    private void ApplyRecoveryQualityGateCounters()
    {
        RecoveryQualityGateStatus = RecoveryQualityGateAudit.QualityStatus;
        RecoveryQualityGateScore = RecoveryQualityGateAudit.QualityScore;
        RecoveryQualityGateCount = RecoveryQualityGateAudit.GateCount;
        RecoveryQualityReadyGateCount = RecoveryQualityGateAudit.ReadyGateCount;
        RecoveryQualityReviewGateCount = RecoveryQualityGateAudit.ReviewGateCount;
        RecoveryQualityBlockedGateCount = RecoveryQualityGateAudit.BlockedGateCount;
    }

    private void ApplyRecoveryReleaseReadinessCounters()
    {
        RecoveryReleaseReadinessStatus = RecoveryReleaseReadiness.ReadinessStatus;
        RecoveryReleaseReadinessScore = RecoveryReleaseReadiness.ReadinessScore;
        RecoveryReleaseReadinessAreaCount = RecoveryReleaseReadiness.AreaCount;
        RecoveryReleaseReadinessReadyCount = RecoveryReleaseReadiness.ReadyAreaCount;
        RecoveryReleaseReadinessReviewCount = RecoveryReleaseReadiness.ReviewAreaCount;
        RecoveryReleaseReadinessBlockedCount = RecoveryReleaseReadiness.BlockedAreaCount;
        RecoveryReleaseMilestoneCount = RecoveryReleaseReadiness.MilestoneCount;
        RecoveryReleasePackageItemCount = RecoveryReleaseReadiness.PackageItemCount;
    }

    public void ExportRecoveryRollbackJson(string filePath)
    {
        _recoveryRollbackManager.ExportJson(filePath, RecoveryRollbackReport);
    }

    public void ExportRecoveryIntegrityJson(string filePath)
    {
        _recoveryIntegrityGuard.ExportJson(filePath, RecoveryIntegrityReport);
    }

    public void ExportAutomaticRecoveryJson(string filePath)
    {
        _automaticRecoveryEngine.ExportJson(filePath, RecoveryReport.AutomaticRecovery);
    }

    public void ExportRecoveryValidationJson(string filePath)
    {
        _recoveryValidation.ExportJson(filePath, RecoveryValidationReport);
    }

    public void ExportLibraryManagementJson(string filePath)
    {
        _libraryManagement.ExportJson(filePath, LibraryManagementReport);
    }

    public void ExportLibraryRegistryJson(string filePath)
    {
        _libraryManagement.ExportRegistry(filePath, LibraryManagementReport);
    }


    public async Task BuildAssetPackageBuilder(string routePath, string assetsPath, CancellationToken token)
    {
        AssetPackageFiles.Clear();
        AssetPackageMissingFiles.Clear();
        AssetPackageGroups.Clear();
        AssetPackageManifest.Clear();
        AssetPackageCopyPlan.Clear();
        AssetPackageBuilderReport = AssetPackageBuilderReport.Empty;
        AssetPackageRouteFileCount = 0;
        AssetPackageRequiredBlueprintCount = 0;
        AssetPackageFileCount = 0;
        AssetPackageMissingFileCount = 0;
        AssetPackageTotalMegabytes = 0;
        AssetPackageScore = 0;

        var optimizer = RouteOptimizerReport;
        var intelligence = AssetIntelligenceReport;
        var result = await Task.Run(() => _assetPackageBuilder.Build(routePath, assetsPath, optimizer, intelligence), token);
        AssetPackageBuilderReport = result;

        foreach (var item in result.Files) AssetPackageFiles.Add(item);
        foreach (var item in result.MissingFiles) AssetPackageMissingFiles.Add(item);
        foreach (var item in result.Groups) AssetPackageGroups.Add(item);
        foreach (var item in result.Manifest) AssetPackageManifest.Add(item);
        foreach (var item in result.CopyPlan) AssetPackageCopyPlan.Add(item);

        AssetPackageRouteFileCount = result.RouteFileCount;
        AssetPackageRequiredBlueprintCount = result.RequiredBlueprintCount;
        AssetPackageFileCount = result.PackageFileCount;
        AssetPackageMissingFileCount = result.MissingFileCount;
        AssetPackageTotalMegabytes = result.TotalMegabytes;
        AssetPackageScore = result.PackageScore;
        Status = result.Summary;
    }

    public void ExportAssetPackageBuilderJson(string filePath)
    {
        _assetPackageBuilder.ExportJson(filePath, AssetPackageBuilderReport);
    }

    public void ExportAssetPackageBuilderCsv(string filePath)
    {
        _assetPackageBuilder.ExportCsv(filePath, AssetPackageBuilderReport);
    }


    public async Task BuildRouteOptimizer(string routePath, string assetsPath, CancellationToken token)
    {
        RouteOptimizerUsage.Clear();
        RouteOptimizerCandidates.Clear();
        RouteOptimizerImpact.Clear();
        RouteOptimizerPackagePlan.Clear();
        RouteOptimizerSafetyPlan.Clear();
        RouteOptimizerReport = RouteOptimizerReport.Empty;
        RouteOptimizerRouteFileCount = 0;
        RouteOptimizerDirectReferenceCount = 0;
        RouteOptimizerRequiredAssetCount = 0;
        RouteOptimizerCandidateCount = 0;
        RouteOptimizerRecoverableMegabytes = 0;
        RouteOptimizerScore = 0;

        var missing = MissingAssets.ToList();
        var intelligence = AssetIntelligenceReport;
        var result = await Task.Run(() => _routeOptimizer.Analyze(routePath, assetsPath, intelligence, missing), token);
        RouteOptimizerReport = result;

        foreach (var item in result.RouteUsage) RouteOptimizerUsage.Add(item);
        foreach (var item in result.Candidates) RouteOptimizerCandidates.Add(item);
        foreach (var item in result.Impact) RouteOptimizerImpact.Add(item);
        foreach (var item in result.PackagePlan) RouteOptimizerPackagePlan.Add(item);
        foreach (var item in result.SafetyPlan) RouteOptimizerSafetyPlan.Add(item);

        RouteOptimizerRouteFileCount = result.RouteFileCount;
        RouteOptimizerDirectReferenceCount = result.DirectReferenceCount;
        RouteOptimizerRequiredAssetCount = result.RequiredAssetCount;
        RouteOptimizerCandidateCount = result.Candidates.Count;
        RouteOptimizerRecoverableMegabytes = result.EstimatedRecoverableMegabytes;
        RouteOptimizerScore = result.OptimizationScore;
        Status = result.Summary;
    }

    public void ExportRouteOptimizerJson(string filePath)
    {
        _routeOptimizer.ExportJson(filePath, RouteOptimizerReport);
    }

    public void ExportRouteOptimizerCsv(string filePath)
    {
        _routeOptimizer.ExportCsv(filePath, RouteOptimizerReport);
    }


    public async Task BuildAutoRepairAiPlan(string routePath, string assetsPath, CancellationToken token)
    {
        AutoRepairAiActions.Clear();
        AutoRepairAiPackagePlans.Clear();
        AutoRepairAiRisks.Clear();
        AutoRepairAiReport = AutoRepairAiReport.Empty;
        RouteOptimizerReport = RouteOptimizerReport.Empty;
        AutoRepairAiActionCount = 0;
        AutoRepairAiSafeCount = 0;
        AutoRepairAiBackupCount = 0;
        AutoRepairAiManualCount = 0;
        AutoRepairAiConfidence = 0;

        var missing = MissingAssets.ToList();
        var repairs = AssetRepairs.ToList();
        var conflicts = AssetConflicts.ToList();
        var intelligence = AssetIntelligenceReport;
        var result = await Task.Run(() => _autoRepairAi.BuildPlan(routePath, assetsPath, missing, repairs, conflicts, intelligence), token);
        AutoRepairAiReport = result;

        foreach (var item in result.Actions) AutoRepairAiActions.Add(item);
        foreach (var item in result.PackagePlans) AutoRepairAiPackagePlans.Add(item);
        foreach (var item in result.Risks) AutoRepairAiRisks.Add(item);

        AutoRepairAiActionCount = result.ActionCount;
        AutoRepairAiSafeCount = result.AutoSafeCount;
        AutoRepairAiBackupCount = result.BackupRequiredCount;
        AutoRepairAiManualCount = result.ManualReviewCount;
        AutoRepairAiConfidence = result.ConfidenceScore;
        Status = result.Summary;
    }

    public void ExportAutoRepairAiJson(string filePath)
    {
        _autoRepairAi.ExportJson(filePath, AutoRepairAiReport);
    }

    public void ExportAutoRepairAiCsv(string filePath)
    {
        _autoRepairAi.ExportCsv(filePath, AutoRepairAiReport);
    }


    public async Task BuildAssetIntelligenceEngine(string routePath, string assetsPath, CancellationToken token)
    {
        AssetGraphNodes.Clear();
        AssetDependencyTree.Clear();
        BrokenChains.Clear();
        OrphanAssets.Clear();
        PackageIntegrityItems.Clear();
        SmartSearchItems.Clear();
        AssetIntelligenceReport = AssetIntelligenceReport.Empty;
        IntelligenceNodeCount = 0;
        IntelligenceEdgeCount = 0;
        IntelligenceBrokenChainCount = 0;
        IntelligenceOrphanCount = 0;
        IntelligencePackageIssueCount = 0;
        IntelligenceScore = 0;

        var missing = MissingAssets.ToList();
        var conflicts = AssetConflicts.ToList();
        var result = await Task.Run(() => _assetIntelligence.Analyze(routePath, assetsPath, missing, conflicts), token);
        AssetIntelligenceReport = result;

        foreach (var item in result.GraphNodes) AssetGraphNodes.Add(item);
        foreach (var item in result.DependencyTree) AssetDependencyTree.Add(item);
        foreach (var item in result.BrokenChains) BrokenChains.Add(item);
        foreach (var item in result.OrphanAssets) OrphanAssets.Add(item);
        foreach (var item in result.PackageIntegrity) PackageIntegrityItems.Add(item);
        foreach (var item in result.SmartSearch) SmartSearchItems.Add(item);

        IntelligenceNodeCount = result.GraphNodeCount;
        IntelligenceEdgeCount = result.GraphEdgeCount;
        IntelligenceBrokenChainCount = result.BrokenChainCount;
        IntelligenceOrphanCount = result.OrphanAssetCount;
        IntelligencePackageIssueCount = result.PackageIssueCount;
        IntelligenceScore = result.IntelligenceScore;
        Status = result.Summary;
    }

    public void ExportAssetIntelligenceJson(string filePath)
    {
        _assetIntelligence.ExportJson(filePath, AssetIntelligenceReport);
    }


    public async Task BuildAssetManagerPlatform(string routePath, string assetsPath, CancellationToken token)
    {
        LibraryProviders.Clear();
        BlueprintInspectorItems.Clear();
        DuplicateCleanerItems.Clear();
        AssetUsageItems.Clear();
        AssetManagerReport = AssetManagerReport.Empty;

        var missing = MissingAssets.ToList();
        var conflicts = AssetConflicts.ToList();
        var result = await Task.Run(() => _assetManager.Build(routePath, assetsPath, missing, conflicts), token);
        AssetManagerReport = result;

        foreach (var provider in result.LibraryProviders) LibraryProviders.Add(provider);
        foreach (var blueprint in result.Blueprints) BlueprintInspectorItems.Add(blueprint);
        foreach (var duplicate in result.Duplicates.Concat(result.EmptyFolders)) DuplicateCleanerItems.Add(duplicate);
        foreach (var usage in result.Usage) AssetUsageItems.Add(usage);

        HealthMissingCount = result.Health.MissingCount;
        HealthBrokenCount = result.Health.BrokenCount;
        HealthDuplicateCount = result.Health.DuplicateCount;
        HealthUnusedCount = result.Health.UnusedCount;
        HealthIntegrityScore = result.Health.IntegrityScore;
        Status = result.Summary;
    }

    public void ExportAssetManagerJson(string filePath)
    {
        _assetManager.ExportJson(filePath, AssetManagerReport);
    }


    public async Task RunRepairAnalysis(string routePath, string assetsPath, CancellationToken token)
    {
        AssetRepairs.Clear();
        RepairReport = AssetRepairReport.Empty;
        RepairCount = 0;
        RepairSafeCount = 0;
        RepairMediumRiskCount = 0;
        RepairHighRiskCount = 0;

        var missing = MissingAssets.ToList();
        var conflicts = AssetConflicts.ToList();
        var result = await Task.Run(() => _repairEngine.Analyze(routePath, assetsPath, missing, conflicts), token);
        RepairReport = result;

        foreach (var item in result.Items)
        {
            AssetRepairs.Add(item);
        }

        RepairCount = result.RepairCount;
        RepairSafeCount = result.SafeCount;
        RepairMediumRiskCount = result.MediumRiskCount;
        RepairHighRiskCount = result.HighRiskCount;
        Status = result.Summary;
    }

    public void ExportAssetRepairsJson(string filePath)
    {
        _repairEngine.ExportJson(filePath, RepairReport);
    }

    public void ExportAssetRepairsCsv(string filePath)
    {
        _repairEngine.ExportCsv(filePath, RepairReport);
    }


    public async Task DetectAssetConflicts(string assetsPath, CancellationToken token)
    {
        AssetConflicts.Clear();
        ConflictReport = AssetConflictReport.Empty;
        ConflictCount = 0;
        ConflictCriticalCount = 0;
        ConflictWarningCount = 0;

        var result = await Task.Run(() => _conflictDetector.Analyze(assetsPath), token);
        ConflictReport = result;

        foreach (var item in result.Items)
        {
            AssetConflicts.Add(item);
        }

        ConflictCount = result.ConflictCount;
        ConflictCriticalCount = result.CriticalCount;
        ConflictWarningCount = result.WarningCount;
        Status = result.Summary;
    }

    public void ExportAssetConflictsJson(string filePath)
    {
        _conflictDetector.ExportJson(filePath, ConflictReport);
    }

    public void ExportAssetConflictsCsv(string filePath)
    {
        _conflictDetector.ExportCsv(filePath, ConflictReport);
    }


    public async Task InstallMissingAssetsFromPackage(string packagePath, string assetsPath, CancellationToken token)
    {
        InstallSessionItems.Clear();
        AssetConflicts.Clear();
        ConflictCount = 0;
        ConflictCriticalCount = 0;
        ConflictWarningCount = 0;
        InstalledFileCount = 0;
        InstallMatchedCount = 0;
        InstallNotFoundCount = 0;
        InstallSession = AssetInstallSessionResult.Empty;

        var missing = MissingAssets.ToList();
        var result = await Task.Run(() => _oneClickInstaller.InstallMissingAssets(packagePath, assetsPath, missing), token);
        InstallSession = result;

        foreach (var item in result.Items)
        {
            InstallSessionItems.Add(item);
        }

        InstalledFileCount = result.InstalledCount;
        InstallMatchedCount = result.MatchedCount;
        InstallNotFoundCount = result.NotFoundInPackageCount;
        Status = result.Summary;
    }

    public void ExportInstallSessionJson(string filePath)
    {
        _oneClickInstaller.ExportJson(filePath, InstallSession);
    }

    public void ExportInstallSessionCsv(string filePath)
    {
        _oneClickInstaller.ExportCsv(filePath, InstallSession);
    }


    public async Task RecognizePackage(string packagePath, CancellationToken token)
    {
        RecognizedPackageProducts.Clear();
        RecognizedProductCount = 0;
        RecognizedBlueprintCount = 0;
        PackageConfidence = 0;
        PackageRecognition = PackageRecognitionResult.Empty;

        var result = await Task.Run(() => _packageRecognition.Recognize(packagePath), token);
        PackageRecognition = result;

        foreach (var product in result.Products)
        {
            RecognizedPackageProducts.Add(product);
        }

        RecognizedProductCount = result.ProductCount;
        RecognizedBlueprintCount = result.BlueprintCount;
        PackageConfidence = result.Confidence;
        Status = result.Summary;
    }

    public void ExportPackagePassportJson(string filePath)
    {
        _packageRecognition.ExportJson(filePath, PackageRecognition);
    }

    public void ExportPackagePassportCsv(string filePath)
    {
        _packageRecognition.ExportCsv(filePath, PackageRecognition);
    }

    public void ExportCsvReport(string filePath, string routePath, string assetsPath)
    {
        _reportEngine.ExportCsv(filePath, CreateReportData(routePath, assetsPath));
    }

    public void ExportHtmlReport(string filePath, string routePath, string assetsPath)
    {
        _reportEngine.ExportHtml(filePath, CreateReportData(routePath, assetsPath));
    }


    public void CreateMissingAssetPackage(string filePath, string routePath, string assetsPath)
    {
        _packageEngine.CreatePackage(filePath, CreatePackageData(routePath, assetsPath));
    }

    public void ExportInstallPlanJson(string filePath, string routePath, string assetsPath)
    {
        _packageEngine.ExportInstallPlanJson(filePath, CreatePackageData(routePath, assetsPath));
    }

    private MissingAssetPackageData CreatePackageData(string routePath, string assetsPath)
    {
        return new MissingAssetPackageData
        {
            RoutePath = routePath,
            AssetsPath = assetsPath,
            IndexSummary = AssetIndexSummary,
            MissingAssets = MissingAssets.ToList(),
            FixSuggestions = Fixes.ToList(),
            InstallPlanItems = InstallPlanItems.ToList()
        };
    }

    private static async Task AddRangeResponsiveAsync<T>(ObservableCollection<T> target, IEnumerable<T> source, CancellationToken token)
    {
        var count = 0;
        foreach (var item in source)
        {
            token.ThrowIfCancellationRequested();
            target.Add(item);

            if (++count % UiBatchSize == 0)
            {
                await Task.Yield();
            }
        }
    }

    private CommercialReportData CreateReportData(string routePath, string assetsPath)
    {
        return new CommercialReportData
        {
            RoutePath = routePath,
            AssetsPath = assetsPath,
            IndexSummary = AssetIndexSummary,
            MissingAssets = MissingAssets.ToList(),
            FixSuggestions = Fixes.ToList(),
            InstallPlanItems = InstallPlanItems.ToList()
        };
    }

    public async Task Scan(string routePath, string assetsPath, CancellationToken token, IProgress<ScanOperationProgress>? progress = null)
    {
        void ReportProgress(int percent, string step, string stage, int processedItems = 0, int totalItems = 0)
        {
            token.ThrowIfCancellationRequested();
            progress?.Report(new ScanOperationProgress(percent, step, stage, processedItems, totalItems));
        }

        ReportProgress(1, "Preparing scan workspace", "Stage 1 / 10");
        MissingAssets.Clear();
        Fixes.Clear();
        AiRecoveryFingerprints.Clear();
        AiRecoveryOriginGroups.Clear();
        AiRecoveryCandidates.Clear();
        AiRecoverySuggestions.Clear();
        AiRecoveryKnowledgeRecords.Clear();
        AiRecoveryPatterns.Clear();
        AiRecoveryPatternActions.Clear();
        AiRecoverySimilarMatchGroups.Clear();
        AiRecoverySimilarMatchMembers.Clear();
        AiRecoveryAutoRecommendations.Clear();
        AiRecoveryAutoActionPlans.Clear();
        AiRecoveryCommercialDecisions.Clear();
        AiRecoveryCommercialPackages.Clear();
        AiRecoveryCommercialRisks.Clear();
        AiRecoveryValidationResults.Clear();
        AiRecoveryValidationAuditLog.Clear();
        AiRecoveryExplainabilityReport.Clear();
        AiRecoveryExecutionPlans.Clear();
        AiRecoveryExecutionSteps.Clear();
        AiRecoverySafetyEvents.Clear();
        AiRecoveryCoreReport = AiAssetRecoveryReport.Empty;
        AiRecoveryConfidenceScore = 0;
        AiRecoveryStrongCandidateCount = 0;
        AiRecoveryReviewCandidateCount = 0;
        AiRecoveryNoCandidateCount = 0;
        AiRecoveryPatternCount = 0;
        AiRecoveryStrongPatternCount = 0;
        AiRecoveryReviewPatternCount = 0;
        AiRecoverySimilarMatchGroupCount = 0;
        AiRecoveryStrongSimilarMatchCount = 0;
        AiRecoveryReviewSimilarMatchCount = 0;
        AiRecoveryAutoRecommendationCount = 0;
        AiRecoverySafeAutoRecommendationCount = 0;
        AiRecoveryReviewAutoRecommendationCount = 0;
        AiRecoveryCommercialDecisionCount = 0;
        AiRecoveryClientReadyCount = 0;
        AiRecoveryOperatorApprovalCount = 0;
        AiRecoveryKnowledgeRequiredCount = 0;
        AiRecoveryCommercialReadinessScore = 0;
        AiRecoveryValidationDecisionCount = 0;
        AiRecoveryValidatedCount = 0;
        AiRecoveryValidationReviewCount = 0;
        AiRecoveryValidationBlockedCount = 0;
        AiRecoveryExecutionPlanCount = 0;
        AiRecoveryDryRunActionCount = 0;
        AiRecoveryExecutableActionCount = 0;
        AiRecoverySkippedActionCount = 0;
        AiRecoverySafetyEventCount = 0;
        AiRecoveryAutoReadinessScore = 0;
        AiRecoveryTrustedPercent = 0;
        AiRecoveryAverageValidationScore = 0;
        DependencyRoots.Clear();
        DependencyGraphNodes.Clear();
        DependencyGraphEdges.Clear();
        DependencyGraphKindSummary.Clear();
        DependencyGraphProviderSummary.Clear();
        DependencyGraphVisualizationNodes.Clear();
        DependencyGraphMissingReview.Clear();
        DependencyBlockedPaths.Clear();
        DependencySourceCoverage.Clear();
        DependencyEdgeFlow.Clear();
        DependencyResolutionPlanItems.Clear();
        DependencyProviderResolutionActions.Clear();
        DependencyProductResolutionActions.Clear();
        DependencyValidationGateItems.Clear();
        DependencyValidationQueueItems.Clear();
        DependencyProviderValidationGateItems.Clear();
        DependencyOperatorBriefingItems.Clear();
        DependencyProviderOperatorBriefingItems.Clear();
        DependencyOperatorHandoffChecklist.Clear();
        DependencyIntelligenceModuleReadiness.Clear();
        DependencyIntelligenceReleaseChecklist.Clear();
        DependencyIntelligenceFreezeRisks.Clear();
        DependencyIntelligenceHandoffPackage.Clear();
        DependencyProviderImpact.Clear();
        DependencyCriticalNodes.Clear();
        DependencyBlockers.Clear();
        DependencyNodeCount = 0;
        DependencyMaxDepth = 0;
        DependencyGraphNodeCount = 0;
        DependencyGraphEdgeCount = 0;
        DependencyGraphProviderCount = 0;
        DependencyGraphProductCount = 0;
        DependencyGraphScenarioCount = 0;
        DependencyGraphMissingNodeCount = 0;
        DependencyGraphSummary = "Not built";
        DependencyGraph = DependencyGraphResult.Empty;
        DependencyGraphWorkspace = DependencyGraphWorkspaceSummary.Empty;
        DependencyGraphReadinessScore = 0;
        DependencyGraphCommercialStatus = "Waiting for route scan";
        DependencyImpactAnalysis = DependencyImpactAnalysisSummary.Empty;
        DependencyPathExplorer = DependencyPathExplorerSummary.Empty;
        DependencyResolutionPlan = DependencyResolutionPlanSummary.Empty;
        DependencyValidationGate = DependencyValidationGateSummary.Empty;
        DependencyImpactReadinessScore = 0;
        DependencyImpactBlockerCount = 0;
        DependencyImpactHighRiskProviderCount = 0;
        DependencyImpactHighRiskNodeCount = 0;
        DependencyImpactSummary = "Not prepared";
        DependencyImpactCommercialStatus = "Waiting for Dependency Graph";
        DependencyPathBlockedPathCount = 0;
        DependencyPathBlockedSourceCount = 0;
        DependencyPathAverageCoverageScore = 100;
        DependencyPathSummary = "Not prepared";
        DependencyPathCommercialStatus = "Waiting for Dependency Graph";
        DependencyResolutionCriticalPlanCount = 0;
        DependencyResolutionHighPlanCount = 0;
        DependencyResolutionAutoResolvableCount = 0;
        DependencyResolutionManualReviewCount = 0;
        DependencyResolutionReadinessAfterPlanScore = 0;
        DependencyResolutionSummary = "Not prepared";
        DependencyResolutionCommercialStatus = "Waiting for Dependency Graph";
        DependencyValidationPassedGateCount = 0;
        DependencyValidationWarningGateCount = 0;
        DependencyValidationBlockedGateCount = 0;
        DependencyValidationOverallScore = 0;
        DependencyValidationSummary = "Not prepared";
        DependencyValidationCommercialStatus = "Waiting for Dependency Graph";
        DependencyOperatorBriefing = DependencyOperatorBriefingSummary.Empty;
        DependencyOperatorBriefingReadinessScore = 0;
        DependencyOperatorBriefingCriticalCount = 0;
        DependencyOperatorBriefingHighCount = 0;
        DependencyOperatorBriefingText = "Not prepared";
        DependencyOperatorBriefingCommercialStatus = "Waiting for Dependency Graph";
        DependencyIntelligenceFreeze = DependencyIntelligenceFreezeSummary.Empty;
        DependencyIntelligenceFreezeScore = 0;
        DependencyIntelligenceFreezeCriticalRiskCount = 0;
        DependencyIntelligenceFreezeHighRiskCount = 0;
        DependencyIntelligenceFreezeBlockedChecklistCount = 0;
        DependencyIntelligenceFreezeSummaryText = "Not prepared";
        DependencyIntelligenceFreezeCommercialStatus = "Waiting for Dependency Graph";
        InstallPackageCount = 0;
        InstallCriticalCount = 0;
        InstallRequiredCount = 0;
        InstallRecommendedCount = 0;
        InstallOptionalCount = 0;
        InstallPlanItems.Clear();
        InstallSessionItems.Clear();
        AssetRepairs.Clear();
        LibraryProviders.Clear();
        BlueprintInspectorItems.Clear();
        DuplicateCleanerItems.Clear();
        AssetUsageItems.Clear();
        AssetManagerReport = AssetManagerReport.Empty;
        LibraryPackageRegistry.Clear();
        InstalledPackages.Clear();
        LibraryBackups.Clear();
        LibraryRestorePoints.Clear();
        LibraryIntegrityIssues.Clear();
        LibraryDuplicateGroups.Clear();
        LibraryAssetUsage.Clear();
        LibraryUnusedAssetCandidates.Clear();
        LibraryRouteUsageFiles.Clear();
        LibraryCleanupPlan.Clear();
        LibraryBrowserProviders.Clear();
        LibraryBrowserProducts.Clear();
        LibraryBrowserBlueprints.Clear();
        LibraryStatisticsItems.Clear();
        LibraryLargestPackages.Clear();
        CommercialMetrics.Clear();
        LibraryManagementReport = AssetLibraryManagementReport.Empty;
        LibraryRegistryPackageCount = 0;
        LibraryInstalledPackageCount = 0;
        LibraryBackupCount = 0;
        LibraryRestorePointCount = 0;
        LibraryIntegrityIssueCount = 0;
        LibraryDuplicateGroupCount = 0;
        LibraryDuplicateFileCount = 0;
        LibraryDuplicateRecoverableMegabytes = 0;
        LibraryUsedAssetCount = 0;
        LibraryUnusedAssetCount = 0;
        LibraryRouteReferenceCount = 0;
        LibraryRouteFileScanCount = 0;
        LibraryUnusedCandidateMegabytes = 0;
        LibraryCleanupProtectedCount = 0;
        LibraryCleanupReviewCount = 0;
        LibraryCleanupReadyCount = 0;
        LibraryCleanupPotentialMegabytes = 0;
        LibraryBrowserProviderCount = 0;
        LibraryBrowserProductCount = 0;
        LibraryBrowserBlueprintCount = 0;
        LibraryStatisticsMetricCount = 0;
        LibraryStatisticsTotalMegabytes = 0;
        LibraryStatisticsFileCount = 0;
        LibraryStatisticsModelCount = 0;
        LibraryStatisticsTextureCount = 0;
        LibraryCommercialScore = 0;
        HealthMissingCount = 0;
        HealthBrokenCount = 0;
        HealthDuplicateCount = 0;
        HealthUnusedCount = 0;
        HealthIntegrityScore = 0;
        RepairCount = 0;
        RepairSafeCount = 0;
        RepairMediumRiskCount = 0;
        RepairHighRiskCount = 0;
        InstalledFileCount = 0;
        InstallMatchedCount = 0;
        InstallNotFoundCount = 0;
        ReplacementRecommendationSummary = new IntelligentReplacementRecommendationSummary();
        ReplacementRecommendedCount = 0;
        ReplacementStrongCandidateCount = 0;
        ReplacementProbableCandidateCount = 0;
        ReplacementReviewCandidateCount = 0;
        ReplacementNoCandidateCount = 0;
        ReplacementReadinessScore = 0;
        ReplacementCommercialStatus = string.Empty;
        ReplacementSummaryText = string.Empty;

        ReportProgress(8, "Building or loading Assets index", "Stage 2 / 10");
        var index = await Task.Run(() => AssetDatabaseIndex.LoadOrBuild(assetsPath), token);
        AssetIndexSummary = index.Summary;
        ReportProgress(18, $"Assets index ready: {AssetIndexSummary.IndexedBlueprints:N0} blueprints", "Stage 2 / 10", AssetIndexSummary.IndexedBlueprints);

        ReportProgress(22, "Building recursive blueprint references", "Stage 3 / 10");
        var referenceResult = await Task.Run(() => _referenceEngine.Build(routePath, index), token);
        ReportProgress(34, $"Dependency references found: {referenceResult.TotalNodes:N0}", "Stage 3 / 10", referenceResult.TotalNodes);
        ReportProgress(38, "Scanning route for missing assets", "Stage 4 / 10");
        var missing = await Task.Run(() => _scanner.Scan(routePath, index, token), token);
        MergeRecursiveMissing(missing, referenceResult.MissingReferences);
        ReportProgress(48, $"Missing assets detected: {missing.Count:N0}", "Stage 4 / 10", missing.Count);
        ReportProgress(52, "Building AI recovery knowledge report", "Stage 5 / 10", missing.Count);
        AiRecoveryCoreReport = await Task.Run(() => _aiRecoveryCore.Build(missing, index), token);
        var fixes = await Task.Run(() => _aiRecoveryCore.ToFixSuggestions(AiRecoveryCoreReport), token);
        if (fixes.Count == 0)
        {
            fixes = await Task.Run(() => _resolver.Resolve(missing, index), token);
        }
        _resolver.ApplySuggestionStatus(missing, fixes);
        ReportProgress(58, "Preparing fix suggestions and install plan", "Stage 6 / 10", fixes.Count);
        var installPlan = await Task.Run(() => _installPlanner.Build(missing, index), token);

        ReportProgress(60, "Building replacement recommendations", "Stage 6 / 10", missing.Count);
        ReplacementRecommendationSummary = await Task.Run(() => _replacementRecommendationEngine.Build(missing, index), token);
        ReplacementRecommendedCount = ReplacementRecommendationSummary.RecommendedCount;
        ReplacementStrongCandidateCount = ReplacementRecommendationSummary.StrongCandidateCount;
        ReplacementProbableCandidateCount = ReplacementRecommendationSummary.ProbableCandidateCount;
        ReplacementReviewCandidateCount = ReplacementRecommendationSummary.ReviewCandidateCount;
        ReplacementNoCandidateCount = ReplacementRecommendationSummary.NoCandidateCount;
        ReplacementReadinessScore = ReplacementRecommendationSummary.ReadinessScore;
        ReplacementCommercialStatus = ReplacementRecommendationSummary.CommercialStatus;
        ReplacementSummaryText = ReplacementRecommendationSummary.Summary;

        ReportProgress(62, "Publishing missing assets to UI", "Stage 7 / 10", missing.Count);
        await AddRangeResponsiveAsync(MissingAssets, missing, token);

        DependencyRoots.Add(referenceResult.Root);
        DependencyNodeCount = referenceResult.TotalNodes;
        DependencyMaxDepth = referenceResult.MaxDepth;

        ReportProgress(68, "Building dependency graph", "Stage 8 / 10", missing.Count);
        DependencyGraph = await Task.Run(() => _dependencyGraphEngine.Build(routePath, index, missing), token);
        await AddRangeResponsiveAsync(DependencyGraphNodes, DependencyGraph.Nodes, token);
        await AddRangeResponsiveAsync(DependencyGraphEdges, DependencyGraph.Edges, token);

        DependencyGraphNodeCount = DependencyGraph.NodeCount;
        DependencyGraphEdgeCount = DependencyGraph.EdgeCount;
        DependencyGraphProviderCount = DependencyGraph.ProviderCount;
        DependencyGraphProductCount = DependencyGraph.ProductCount;
        DependencyGraphScenarioCount = DependencyGraph.ScenarioCount;
        DependencyGraphMissingNodeCount = DependencyGraph.MissingNodeCount;
        DependencyGraphSummary = DependencyGraph.Summary;

        DependencyGraphWorkspace = await Task.Run(() => _dependencyGraphWorkspaceService.Build(DependencyGraph), token);
        await AddRangeResponsiveAsync(DependencyGraphKindSummary, DependencyGraphWorkspace.KindSummary, token);
        await AddRangeResponsiveAsync(DependencyGraphProviderSummary, DependencyGraphWorkspace.ProviderSummary, token);
        await AddRangeResponsiveAsync(DependencyGraphVisualizationNodes, DependencyGraphWorkspace.VisualizationNodes, token);
        await AddRangeResponsiveAsync(DependencyGraphMissingReview, DependencyGraphWorkspace.MissingDependencyReview, token);

        DependencyGraphReadinessScore = DependencyGraphWorkspace.ReadinessScore;
        DependencyGraphCommercialStatus = DependencyGraphWorkspace.CommercialStatus;

        DependencyImpactAnalysis = await Task.Run(() => _dependencyImpactAnalysisService.Build(DependencyGraph), token);
        await AddRangeResponsiveAsync(DependencyProviderImpact, DependencyImpactAnalysis.ProviderImpact, token);
        await AddRangeResponsiveAsync(DependencyCriticalNodes, DependencyImpactAnalysis.CriticalNodes, token);
        await AddRangeResponsiveAsync(DependencyBlockers, DependencyImpactAnalysis.Blockers, token);

        DependencyImpactReadinessScore = DependencyImpactAnalysis.ReadinessScore;
        DependencyImpactBlockerCount = DependencyImpactAnalysis.BlockerCount;
        DependencyImpactHighRiskProviderCount = DependencyImpactAnalysis.HighRiskProviderCount;
        DependencyImpactHighRiskNodeCount = DependencyImpactAnalysis.HighRiskNodeCount;
        DependencyImpactSummary = DependencyImpactAnalysis.Summary;
        DependencyImpactCommercialStatus = DependencyImpactAnalysis.CommercialStatus;

        DependencyPathExplorer = await Task.Run(() => _dependencyPathExplorerService.Build(DependencyGraph), token);
        await AddRangeResponsiveAsync(DependencyBlockedPaths, DependencyPathExplorer.BlockedPaths, token);

        await AddRangeResponsiveAsync(DependencySourceCoverage, DependencyPathExplorer.SourceCoverage, token);

        await AddRangeResponsiveAsync(DependencyEdgeFlow, DependencyPathExplorer.EdgeFlow, token);

        DependencyPathBlockedPathCount = DependencyPathExplorer.BlockedPathCount;
        DependencyPathBlockedSourceCount = DependencyPathExplorer.BlockedSourceCount;
        DependencyPathAverageCoverageScore = DependencyPathExplorer.AverageCoverageScore;
        DependencyPathSummary = DependencyPathExplorer.Summary;
        DependencyPathCommercialStatus = DependencyPathExplorer.CommercialStatus;

        DependencyResolutionPlan = await Task.Run(() => _dependencyResolutionPlanService.Build(DependencyGraph, DependencyImpactAnalysis, DependencyPathExplorer), token);
        await AddRangeResponsiveAsync(DependencyResolutionPlanItems, DependencyResolutionPlan.PlanItems, token);

        await AddRangeResponsiveAsync(DependencyProviderResolutionActions, DependencyResolutionPlan.ProviderActions, token);

        await AddRangeResponsiveAsync(DependencyProductResolutionActions, DependencyResolutionPlan.ProductActions, token);

        DependencyResolutionCriticalPlanCount = DependencyResolutionPlan.CriticalPlanCount;
        DependencyResolutionHighPlanCount = DependencyResolutionPlan.HighPlanCount;
        DependencyResolutionAutoResolvableCount = DependencyResolutionPlan.AutoResolvableCount;
        DependencyResolutionManualReviewCount = DependencyResolutionPlan.ManualReviewCount;
        DependencyResolutionReadinessAfterPlanScore = DependencyResolutionPlan.ReadinessAfterPlanScore;
        DependencyResolutionSummary = DependencyResolutionPlan.Summary;
        DependencyResolutionCommercialStatus = DependencyResolutionPlan.CommercialStatus;

        ReportProgress(78, "Validating dependency resolution gates", "Stage 9 / 10", DependencyGraphNodeCount, Math.Max(DependencyGraphNodeCount, 1));
        DependencyValidationGate = await Task.Run(() => _dependencyValidationGateService.Build(DependencyGraph, DependencyGraphWorkspace, DependencyImpactAnalysis, DependencyPathExplorer, DependencyResolutionPlan), token);
        await AddRangeResponsiveAsync(DependencyValidationGateItems, DependencyValidationGate.Gates, token);

        await AddRangeResponsiveAsync(DependencyValidationQueueItems, DependencyValidationGate.ValidationQueue, token);

        await AddRangeResponsiveAsync(DependencyProviderValidationGateItems, DependencyValidationGate.ProviderGateItems, token);

        DependencyValidationPassedGateCount = DependencyValidationGate.PassedGateCount;
        DependencyValidationWarningGateCount = DependencyValidationGate.WarningGateCount;
        DependencyValidationBlockedGateCount = DependencyValidationGate.BlockedGateCount;
        DependencyValidationOverallScore = DependencyValidationGate.OverallScore;
        DependencyValidationSummary = DependencyValidationGate.Summary;
        DependencyValidationCommercialStatus = DependencyValidationGate.CommercialStatus;

        DependencyOperatorBriefing = await Task.Run(() => _dependencyOperatorBriefingService.Build(DependencyGraph, DependencyGraphWorkspace, DependencyImpactAnalysis, DependencyPathExplorer, DependencyResolutionPlan, DependencyValidationGate), token);
        await AddRangeResponsiveAsync(DependencyOperatorBriefingItems, DependencyOperatorBriefing.BriefingItems, token);

        await AddRangeResponsiveAsync(DependencyProviderOperatorBriefingItems, DependencyOperatorBriefing.ProviderBriefing, token);

        await AddRangeResponsiveAsync(DependencyOperatorHandoffChecklist, DependencyOperatorBriefing.HandoffChecklist, token);

        DependencyOperatorBriefingReadinessScore = DependencyOperatorBriefing.ReadinessScore;
        DependencyOperatorBriefingCriticalCount = DependencyOperatorBriefing.CriticalBriefingCount;
        DependencyOperatorBriefingHighCount = DependencyOperatorBriefing.HighBriefingCount;
        DependencyOperatorBriefingText = DependencyOperatorBriefing.Summary;
        DependencyOperatorBriefingCommercialStatus = DependencyOperatorBriefing.CommercialStatus;

        DependencyIntelligenceFreeze = await Task.Run(() => _dependencyIntelligenceFreezeService.Build(DependencyGraph, DependencyGraphWorkspace, DependencyImpactAnalysis, DependencyPathExplorer, DependencyResolutionPlan, DependencyValidationGate, DependencyOperatorBriefing), token);
        await AddRangeResponsiveAsync(DependencyIntelligenceModuleReadiness, DependencyIntelligenceFreeze.ModuleReadiness, token);

        await AddRangeResponsiveAsync(DependencyIntelligenceReleaseChecklist, DependencyIntelligenceFreeze.ReleaseChecklist, token);

        await AddRangeResponsiveAsync(DependencyIntelligenceFreezeRisks, DependencyIntelligenceFreeze.FreezeRisks, token);

        await AddRangeResponsiveAsync(DependencyIntelligenceHandoffPackage, DependencyIntelligenceFreeze.HandoffPackage, token);

        DependencyIntelligenceFreezeScore = DependencyIntelligenceFreeze.CommercialFreezeScore;
        DependencyIntelligenceFreezeCriticalRiskCount = DependencyIntelligenceFreeze.CriticalRiskCount;
        DependencyIntelligenceFreezeHighRiskCount = DependencyIntelligenceFreeze.HighRiskCount;
        DependencyIntelligenceFreezeBlockedChecklistCount = DependencyIntelligenceFreeze.ReleaseBlockedItemCount;
        DependencyIntelligenceFreezeSummaryText = DependencyIntelligenceFreeze.ExecutiveSummary;
        DependencyIntelligenceFreezeCommercialStatus = DependencyIntelligenceFreeze.CommercialStatus;

        ReportProgress(86, "Publishing AI recovery workspace", "Stage 10 / 10", AiRecoveryCoreReport.Fingerprints.Count);
        await AddRangeResponsiveAsync(AiRecoveryFingerprints, AiRecoveryCoreReport.Fingerprints, token);

        await AddRangeResponsiveAsync(AiRecoveryOriginGroups, AiRecoveryCoreReport.OriginGroups, token);

        await AddRangeResponsiveAsync(AiRecoveryCandidates, AiRecoveryCoreReport.Candidates, token);

        await AddRangeResponsiveAsync(AiRecoverySuggestions, AiRecoveryCoreReport.Suggestions, token);

        await AddRangeResponsiveAsync(AiRecoveryKnowledgeRecords, AiRecoveryCoreReport.KnowledgeRecords, token);

        await AddRangeResponsiveAsync(AiRecoveryPatterns, AiRecoveryCoreReport.Patterns, token);

        await AddRangeResponsiveAsync(AiRecoveryPatternActions, AiRecoveryCoreReport.PatternActions, token);

        await AddRangeResponsiveAsync(AiRecoverySimilarMatchGroups, AiRecoveryCoreReport.SimilarMatchGroups, token);

        await AddRangeResponsiveAsync(AiRecoverySimilarMatchMembers, AiRecoveryCoreReport.SimilarMatchMembers, token);

        await AddRangeResponsiveAsync(AiRecoveryAutoRecommendations, AiRecoveryCoreReport.AutoRecommendations, token);

        await AddRangeResponsiveAsync(AiRecoveryAutoActionPlans, AiRecoveryCoreReport.AutoActionPlans, token);

        await AddRangeResponsiveAsync(AiRecoveryCommercialDecisions, AiRecoveryCoreReport.CommercialRecoveryDecisions, token);

        await AddRangeResponsiveAsync(AiRecoveryCommercialPackages, AiRecoveryCoreReport.CommercialRecoveryPackages, token);

        await AddRangeResponsiveAsync(AiRecoveryCommercialRisks, AiRecoveryCoreReport.CommercialRecoveryRisks, token);

        await AddRangeResponsiveAsync(AiRecoveryValidationResults, AiRecoveryCoreReport.ValidationResults, token);

        await AddRangeResponsiveAsync(AiRecoveryValidationAuditLog, AiRecoveryCoreReport.ValidationAuditLog, token);

        await AddRangeResponsiveAsync(AiRecoveryExplainabilityReport, AiRecoveryCoreReport.ExplainabilityReport, token);

        await AddRangeResponsiveAsync(AiRecoveryExecutionPlans, AiRecoveryCoreReport.AutoRecoveryExecutionPlans, token);

        await AddRangeResponsiveAsync(AiRecoveryExecutionSteps, AiRecoveryCoreReport.AutoRecoveryExecutionSteps, token);

        await AddRangeResponsiveAsync(AiRecoverySafetyEvents, AiRecoveryCoreReport.AutoRecoverySafetyEvents, token);

        AiRecoveryConfidenceScore = AiRecoveryCoreReport.ConfidenceScore;
        AiRecoveryStrongCandidateCount = AiRecoveryCoreReport.StrongCandidateCount;
        AiRecoveryReviewCandidateCount = AiRecoveryCoreReport.ReviewCandidateCount;
        AiRecoveryNoCandidateCount = AiRecoveryCoreReport.NoCandidateCount;
        AiRecoveryPatternCount = AiRecoveryCoreReport.PatternCount;
        AiRecoveryStrongPatternCount = AiRecoveryCoreReport.StrongPatternCount;
        AiRecoveryReviewPatternCount = AiRecoveryCoreReport.ReviewPatternCount;
        AiRecoverySimilarMatchGroupCount = AiRecoveryCoreReport.SimilarMatchGroupCount;
        AiRecoveryStrongSimilarMatchCount = AiRecoveryCoreReport.StrongSimilarMatchCount;
        AiRecoveryReviewSimilarMatchCount = AiRecoveryCoreReport.ReviewSimilarMatchCount;
        AiRecoveryAutoRecommendationCount = AiRecoveryCoreReport.AutoRecommendationCount;
        AiRecoverySafeAutoRecommendationCount = AiRecoveryCoreReport.SafeAutoRecommendationCount;
        AiRecoveryReviewAutoRecommendationCount = AiRecoveryCoreReport.ReviewAutoRecommendationCount;
        AiRecoveryCommercialDecisionCount = AiRecoveryCoreReport.CommercialDecisionCount;
        AiRecoveryClientReadyCount = AiRecoveryCoreReport.ClientReadyRecoveryCount;
        AiRecoveryOperatorApprovalCount = AiRecoveryCoreReport.OperatorApprovalRecoveryCount;
        AiRecoveryKnowledgeRequiredCount = AiRecoveryCoreReport.KnowledgeRequiredRecoveryCount;
        AiRecoveryCommercialReadinessScore = AiRecoveryCoreReport.CommercialReadinessScore;
        AiRecoveryValidationDecisionCount = AiRecoveryCoreReport.ValidationDecisionCount;
        AiRecoveryValidatedCount = AiRecoveryCoreReport.ValidatedRecoveryCount;
        AiRecoveryValidationReviewCount = AiRecoveryCoreReport.ValidationReviewRequiredCount;
        AiRecoveryValidationBlockedCount = AiRecoveryCoreReport.ValidationBlockedCount;
        AiRecoveryTrustedPercent = AiRecoveryCoreReport.TrustedRecoveryPercent;
        AiRecoveryAverageValidationScore = AiRecoveryCoreReport.AverageValidationScore;
        AiRecoveryExecutionPlanCount = AiRecoveryCoreReport.AutoRecoveryExecutionPlanCount;
        AiRecoveryDryRunActionCount = AiRecoveryCoreReport.AutoRecoveryDryRunActionCount;
        AiRecoveryExecutableActionCount = AiRecoveryCoreReport.AutoRecoveryExecutableActionCount;
        AiRecoverySkippedActionCount = AiRecoveryCoreReport.AutoRecoverySkippedActionCount;
        AiRecoverySafetyEventCount = AiRecoveryCoreReport.AutoRecoverySafetyEventCount;
        AiRecoveryAutoReadinessScore = AiRecoveryCoreReport.AutoRecoveryReadinessScore;

        await AddRangeResponsiveAsync(Fixes, fixes, token);

        await AddRangeResponsiveAsync(InstallPlanItems, installPlan.Items, token);

        InstallPackageCount = installPlan.PackageCount;
        InstallCriticalCount = installPlan.CriticalCount;
        InstallRequiredCount = installPlan.RequiredCount;
        InstallRecommendedCount = installPlan.RecommendedCount;
        InstallOptionalCount = installPlan.OptionalCount;

        ReportProgress(98, "Finalizing scan summary", "Stage 10 / 10", MissingAssets.Count);
        Status = $"Index: {AssetIndexSummary.IndexedBlueprints:N0} blueprints | Missing: {MissingAssets.Count} | Fixes: {Fixes.Count} | AI confidence: {AiRecoveryConfidenceScore:N0}/100 | Patterns: {AiRecoveryPatternCount:N0} | Similar groups: {AiRecoverySimilarMatchGroupCount:N0} | Auto recs: {AiRecoveryAutoRecommendationCount:N0} | Validation: {AiRecoveryAverageValidationScore:N0}/100 | Origins: {AiRecoveryOriginGroups.Count:N0} | Packages: {InstallPackageCount} | Critical: {InstallCriticalCount} | Dependency nodes: {DependencyNodeCount:N0} | Depth: {DependencyMaxDepth} | Graph: {DependencyGraphNodeCount:N0}/{DependencyGraphEdgeCount:N0} | Dependency readiness: {DependencyGraphReadinessScore:N0}/100 | Resolution plan: {DependencyResolutionCriticalPlanCount:N0} critical | Replacement recs: {ReplacementRecommendedCount:N0} | Replacement readiness: {ReplacementReadinessScore:N0}/100";
        ReportProgress(100, "Scan summary ready", "Complete", MissingAssets.Count);
    }
    public async Task BuildIntelligentAssetResolverPlanAsync(string targetAssetsPath, string libraryRootsText, CancellationToken cancellationToken)
    {
        var roots = SplitLibraryRoots(libraryRootsText).ToList();
        var missing = MissingAssets.ToList();
        IntelligentAssetResolverPlan = await Task.Run(() => _intelligentAssetResolver.BuildPlan(missing, targetAssetsPath, roots, cancellationToken), cancellationToken);

        AssetResolverPlanItems.Clear();
        AssetResolverCandidates.Clear();

        foreach (var item in IntelligentAssetResolverPlan.Items)
        {
            AssetResolverPlanItems.Add(item);
        }

        foreach (var candidate in IntelligentAssetResolverPlan.Candidates)
        {
            AssetResolverCandidates.Add(candidate);
        }

        AssetRecoveryExecutionPlan = _intelligentAssetResolver.BuildRecoveryExecutionPlan(IntelligentAssetResolverPlan);
        AssetRecoveryOperations.Clear();
        foreach (var operation in AssetRecoveryExecutionPlan.Operations)
        {
            AssetRecoveryOperations.Add(operation);
        }

        AssetRecoveryConflictReview.Clear();
        foreach (var reviewItem in _intelligentAssetResolver.BuildConflictReview(AssetRecoveryExecutionPlan))
        {
            AssetRecoveryConflictReview.Add(reviewItem);
        }

        RebuildSmartRestoreRecommendations();
        Status = IntelligentAssetResolverPlan.Summary + " " + AssetRecoveryExecutionPlan.Summary + $" RC13.3 review: {AssetRecoveryConflictReview.Count:N0} operations checked, {AssetRecoveryHighRiskReviewCount:N0} high-risk or blocked. " + AssetRestoreRecommendationReport.Summary;
    }

    public void ExportIntelligentAssetResolverPlanJson(string outputPath)
    {
        _intelligentAssetResolver.ExportPlanJson(IntelligentAssetResolverPlan, outputPath);
    }

    public void ExportAssetRecoveryPreviewCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportRecoveryPreviewCsv(AssetRecoveryExecutionPlan, AssetRecoveryConflictReview.ToList(), outputPath);
    }

    public async Task ExecuteAssetRestorePlanAsync(CancellationToken cancellationToken)
    {
        AssetRestoreExecutionResult = await Task.Run(() => _intelligentAssetResolver.ExecuteReadyOperations(AssetRecoveryExecutionPlan, cancellationToken), cancellationToken);
        AssetRestoreExecutionLog.Clear();
        foreach (var item in AssetRestoreExecutionResult.LogItems)
        {
            AssetRestoreExecutionLog.Add(item);
        }
        AssetRestoreVerificationReport = _intelligentAssetResolver.VerifyRestoreExecution(AssetRestoreExecutionResult, cancellationToken);
        AssetRestoreVerificationItems.Clear();
        foreach (var item in AssetRestoreVerificationReport.Items)
        {
            AssetRestoreVerificationItems.Add(item);
        }
        RebuildSmartRestoreRecommendations();
        AddAssetRestoreAuditSession("SafeRestore");
        Status = AssetRestoreExecutionResult.Summary + " " + AssetRestoreVerificationReport.Summary + $" RC13.4 audit trail: {AssetRestoreSessionCount:N0} sessions, {AssetRestoreAuditEventCount:N0} events. " + AssetRestoreRecommendationReport.Summary;
    }

    public async Task RollbackAssetRestoreExecutionAsync(CancellationToken cancellationToken)
    {
        AssetRestoreExecutionResult = await Task.Run(() => _intelligentAssetResolver.RollbackExecution(AssetRestoreExecutionResult, cancellationToken), cancellationToken);
        AssetRestoreExecutionLog.Clear();
        foreach (var item in AssetRestoreExecutionResult.LogItems)
        {
            AssetRestoreExecutionLog.Add(item);
        }
        AssetRestoreVerificationReport = AssetRestoreVerificationReport.Empty;
        AssetRestoreVerificationItems.Clear();
        RebuildSmartRestoreRecommendations();
        AddAssetRestoreAuditSession("Rollback");
        Status = AssetRestoreExecutionResult.Summary + $" RC13.4 audit trail: {AssetRestoreSessionCount:N0} sessions, {AssetRestoreAuditEventCount:N0} events. RC13.5 verification cleared after rollback. " + AssetRestoreRecommendationReport.Summary;
    }

    public void ExportAssetRestoreAuditTrailCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportRestoreAuditTrailCsv(AssetRestoreSessionHistory.ToList(), AssetRestoreAuditTrail.ToList(), outputPath);
    }

    public void ExportAssetRestoreVerificationCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportRestoreVerificationCsv(AssetRestoreVerificationReport, outputPath);
    }

    public void ExportAssetRestoreRecommendationsCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportSmartRestoreRecommendationsCsv(AssetRestoreRecommendationReport, outputPath);
    }

    public void ExportGuidedAssetRestoreWizardCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportGuidedRestoreWizardCsv(GuidedAssetRestoreWizardReport, outputPath);
    }

    public void ExportAssetResolverQualityDashboardCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportResolverQualityDashboardCsv(AssetResolverQualityDashboardReport, outputPath);
    }

    public void ExportOneClickRestoreReadinessGateCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportOneClickRestoreReadinessGateCsv(OneClickRestoreReadinessGateReport, outputPath);
    }

    public void ExportCommercialRestoreCenterCsv(string outputPath)
    {
        _intelligentAssetResolver.ExportCommercialRestoreCenterCsv(CommercialRestoreCenterReport, outputPath);
    }

    private void RebuildSmartRestoreRecommendations()
    {
        AssetRestoreRecommendationReport = _intelligentAssetResolver.BuildSmartRestoreRecommendations(IntelligentAssetResolverPlan, AssetRecoveryExecutionPlan, AssetRestoreVerificationReport);
        AssetRestoreRecommendations.Clear();
        foreach (var item in AssetRestoreRecommendationReport.Items)
        {
            AssetRestoreRecommendations.Add(item);
        }

        GuidedAssetRestoreWizardReport = _intelligentAssetResolver.BuildGuidedRestoreWizard(IntelligentAssetResolverPlan, AssetRecoveryExecutionPlan, AssetRestoreRecommendationReport, AssetRestoreVerificationReport);
        GuidedAssetRestoreWizardSteps.Clear();
        foreach (var step in GuidedAssetRestoreWizardReport.Steps)
        {
            GuidedAssetRestoreWizardSteps.Add(step);
        }

        AssetResolverQualityDashboardReport = _intelligentAssetResolver.BuildResolverQualityDashboard(IntelligentAssetResolverPlan, AssetRecoveryExecutionPlan, AssetRestoreRecommendationReport, GuidedAssetRestoreWizardReport, AssetRestoreVerificationReport);
        AssetResolverQualityMetrics.Clear();
        foreach (var metric in AssetResolverQualityDashboardReport.Metrics)
        {
            AssetResolverQualityMetrics.Add(metric);
        }

        OneClickRestoreReadinessGateReport = _intelligentAssetResolver.BuildOneClickRestoreReadinessGate(AssetResolverQualityDashboardReport, AssetRecoveryExecutionPlan, AssetRestoreRecommendationReport, AssetRestoreVerificationReport);
        OneClickRestoreReadinessGateChecks.Clear();
        foreach (var check in OneClickRestoreReadinessGateReport.Checks)
        {
            OneClickRestoreReadinessGateChecks.Add(check);
        }

        CommercialRestoreCenterReport = _intelligentAssetResolver.BuildCommercialRestoreCenter(IntelligentAssetResolverPlan, AssetRecoveryExecutionPlan, AssetRestoreRecommendationReport, GuidedAssetRestoreWizardReport, AssetResolverQualityDashboardReport, OneClickRestoreReadinessGateReport, AssetRestoreVerificationReport);
        CommercialRestoreCenterDecisions.Clear();
        foreach (var decision in CommercialRestoreCenterReport.Decisions)
        {
            CommercialRestoreCenterDecisions.Add(decision);
        }
    }

    private void AddAssetRestoreAuditSession(string sessionType)
    {
        var session = _intelligentAssetResolver.BuildSessionHistoryItem(AssetRestoreExecutionResult, ++_assetRestoreSessionNumber, sessionType);
        AssetRestoreSessionHistory.Insert(0, session);
        foreach (var item in _intelligentAssetResolver.BuildAuditTrailItems(AssetRestoreExecutionResult, session))
        {
            AssetRestoreAuditTrail.Insert(0, item);
        }
    }


    private static IEnumerable<string> SplitLibraryRoots(string value)
    {
        return (value ?? string.Empty)
            .Split(new[] { '\r', '\n', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x));
    }

    private static void MergeRecursiveMissing(List<AssetItem> primary, IReadOnlyList<AssetItem> recursiveMissing)
    {
        var seen = new HashSet<string>(primary.Select(BuildAssetKey), StringComparer.OrdinalIgnoreCase);

        foreach (var item in recursiveMissing)
        {
            if (seen.Add(BuildAssetKey(item)))
            {
                primary.Add(item);
            }
        }
    }

    private static string BuildAssetKey(AssetItem item)
    {
        return string.Join('|', item.Provider, item.Product, item.Blueprint);
    }

}
