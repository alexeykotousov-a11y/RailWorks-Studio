namespace RailWorksStudio.Core.Domain;

public class InstallItem
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Type { get; set; } = "";
}

public class InstallPlan
{
    public List<InstallItem> Items { get; set; } = new();
}

public class InstallRecord
{
    public string AssetName { get; set; } = "";
    public bool Installed { get; set; }
}

public class AssetItem
{
    public string Name { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Product { get; set; } = "";
    public string Blueprint { get; set; } = "";
    public string Type { get; set; } = "Unknown";
    public string SourceFile { get; set; } = "";
    public string Status { get; set; } = "Missing";

    // RC34.3: поля рабочей области «Недостающие объекты».
    // Они заполняются UI-слоем из уже найденных результатов сканирования и не ломают старые отчеты.
    public int UseCount { get; set; }
    public string UsageSummary { get; set; } = "";
    public string RecoveryAction { get; set; } = "";

    // RC34.4: данные движка «Где используется» и графа зависимостей.
    public int UsageLocationCount { get; set; }
    public string UsageLocations { get; set; } = "";
    public string UsageCategory { get; set; } = "Маршрут";
    public string DependencyChain { get; set; } = "";
    public string DependencyImpact { get; set; } = "";

    // RC34.5: интеллектуальный подбор возможной замены.
    public string ReplacementProvider { get; set; } = "";
    public string ReplacementProduct { get; set; } = "";
    public string ReplacementBlueprint { get; set; } = "";
    public string ReplacementPath { get; set; } = "";
    public int ReplacementScore { get; set; }
    public string ReplacementConfidence { get; set; } = "";
    public string ReplacementReason { get; set; } = "";
    public string ReplacementCandidates { get; set; } = "";
    public string ReplacementAction { get; set; } = "";

    // RC34.6: результаты восстановления в один клик.
    public string RecoveryStatus { get; set; } = "Ожидание";
    public string RecoveryMessage { get; set; } = "";
    public string RecoveryJournalPath { get; set; } = "";
    public string RecoveryBackupPath { get; set; } = "";
    public string RecoveredAtUtc { get; set; } = "";

    public string RecoverySummary => string.IsNullOrWhiteSpace(RecoveryMessage)
        ? RecoveryStatus
        : RecoveryStatus + " • " + RecoveryMessage;

    public string ReplacementSummary => string.IsNullOrWhiteSpace(ReplacementBlueprint)
        ? "Кандидат не найден"
        : $"{ReplacementProvider} / {ReplacementProduct} → {ReplacementBlueprint}";
}


public class AssetIndexEntry
{
    public string Provider { get; set; } = "";
    public string Product { get; set; } = "";
    public string Blueprint { get; set; } = "";
    public string Type { get; set; } = "Blueprint";
    public string Path { get; set; } = "";
    public long Length { get; set; }
    public long LastWriteUtcTicks { get; set; }
}

public sealed record AssetIndexSummary
{
    public string AssetsPath { get; init; } = "";
    public string DatabasePath { get; init; } = "";
    public int IndexedBlueprints { get; init; }
    public int ProviderCount { get; init; }
    public int ProductCount { get; init; }
    public DateTime BuiltAtUtc { get; init; }
    public int FileCount { get; init; }
    public long TotalLength { get; init; }
    public long LatestWriteUtcTicks { get; init; }
    public bool LoadedFromCache { get; init; }

    public static AssetIndexSummary Empty { get; } = new();
}

public sealed class MissingAssetPackageManifest
{
    public string RoutePath { get; init; } = string.Empty;
    public string AssetsPath { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    public int MissingAssetCount { get; init; }
    public int FixSuggestionCount { get; init; }
    public int IndexedBlueprintCount { get; init; }
}

public sealed class BlueprintReferenceNode
{
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string SourceFile { get; set; } = string.Empty;
    public string ResolvedPath { get; set; } = string.Empty;
    public string Status { get; set; } = "Unknown";
    public int Depth { get; set; }
    public List<BlueprintReferenceNode> Children { get; set; } = new();

    public string DisplayName
    {
        get
        {
            var title = string.IsNullOrWhiteSpace(Blueprint) ? Name : Blueprint;
            return $"[{Status}] {Type} • {title}";
        }
    }

    public string Identity => string.Join('|', Provider, Product, Blueprint);
}

public sealed class BlueprintReferenceResult
{
    public BlueprintReferenceNode Root { get; set; } = new() { Name = "Route", Type = "Route", Status = "Ready" };
    public List<AssetItem> MissingReferences { get; set; } = new();
    public int TotalNodes { get; set; }
    public int MaxDepth { get; set; }
}

public sealed class InstallPlanItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int MissingBlueprints { get; set; }
    public int InstalledBlueprints { get; set; }
    public double CoveragePercent { get; set; }
    public string Priority { get; set; } = "Optional";
    public string Types { get; set; } = string.Empty;
    public string SourceFiles { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public int SortOrder { get; set; }

    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class InstallPlanResult
{
    public List<InstallPlanItem> Items { get; set; } = new();
    public int PackageCount { get; set; }
    public int CriticalCount { get; set; }
    public int RequiredCount { get; set; }
    public int RecommendedCount { get; set; }
    public int OptionalCount { get; set; }
    public int TotalMissingBlueprints { get; set; }
}

public sealed class RecognizedPackageProduct
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int BlueprintCount { get; set; }
    public int FileCount { get; set; }
    public long TotalBytes { get; set; }
    public string Types { get; set; } = string.Empty;
    public string SampleBlueprint { get; set; } = string.Empty;
    public string PackageType { get; set; } = "Unknown";
    public double CompletenessScore { get; set; }

    public double SizeMegabytes => Math.Round(TotalBytes / 1024.0 / 1024.0, 2);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class PackageRecognitionResult
{
    public string PackagePath { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public DateTime RecognizedAtUtc { get; set; } = DateTime.UtcNow;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int BlueprintCount { get; set; }
    public int FileCount { get; set; }
    public long TotalBytes { get; set; }
    public string PackageType { get; set; } = "Unknown";
    public double Confidence { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<RecognizedPackageProduct> Products { get; set; } = new();

    public double SizeMegabytes => Math.Round(TotalBytes / 1024.0 / 1024.0, 2);

    public static PackageRecognitionResult Empty { get; } = new()
    {
        SourceType = "None",
        PackageType = "Unknown",
        Summary = "No asset package recognized yet."
    };
}

public sealed class AssetInstallFileItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string Message { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public bool Installed { get; set; }

    public double SizeKilobytes => Math.Round(SizeBytes / 1024.0, 1);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AssetInstallSessionResult
{
    public string PackagePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int RequestedMissingCount { get; set; }
    public int MatchedCount { get; set; }
    public int InstalledCount { get; set; }
    public int SkippedExistingCount { get; set; }
    public int NotFoundInPackageCount { get; set; }
    public int FailedCount { get; set; }
    public long InstalledBytes { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<AssetInstallFileItem> Items { get; set; } = new();

    public double InstalledMegabytes => Math.Round(InstalledBytes / 1024.0 / 1024.0, 2);

    public static AssetInstallSessionResult Empty { get; } = new()
    {
        Summary = "No installation session yet."
    };
}

public sealed class AssetConflictItem
{
    public string Severity { get; set; } = "Info";
    public int SeverityRank { get; set; } = 2;
    public string ConflictType { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public int FileCount { get; set; }
    public long SizeBytes { get; set; }
    public string PrimaryPath { get; set; } = string.Empty;
    public string RelatedPaths { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;

    public double SizeKilobytes => Math.Round(SizeBytes / 1024.0, 1);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AssetConflictReport
{
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int ScannedFiles { get; set; }
    public int ConflictCount { get; set; }
    public int CriticalCount { get; set; }
    public int WarningCount { get; set; }
    public int InfoCount { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<AssetConflictItem> Items { get; set; } = new();

    public static AssetConflictReport Empty { get; } = new()
    {
        Summary = "No conflict scan has been run yet."
    };
}

public sealed class AssetRepairItem
{
    public string RiskLevel { get; set; } = "Safe";
    public int RiskRank { get; set; }
    public string RepairAction { get; set; } = "Manual Review";
    public int ActionRank { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Unknown";
    public string SourceFile { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;

    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AssetRepairReport
{
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int RepairCount { get; set; }
    public int SafeCount { get; set; }
    public int MediumRiskCount { get; set; }
    public int HighRiskCount { get; set; }
    public int RestoreFileCount { get; set; }
    public int ReinstallPackageCount { get; set; }
    public int ManualReviewCount { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<AssetRepairItem> Items { get; set; } = new();

    public static AssetRepairReport Empty { get; } = new()
    {
        Summary = "No repair analysis has been run yet."
    };
}

public sealed class AssetManagerReport
{
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string CacheMode { get; set; } = string.Empty;
    public int IndexedBlueprints { get; set; }
    public int ProviderCount { get; set; }
    public int ProductCount { get; set; }
    public string Summary { get; set; } = "No Asset Manager scan has been run yet.";
    public AssetHealthDashboard Health { get; set; } = new();
    public List<LibraryProviderNode> LibraryProviders { get; set; } = new();
    public List<BlueprintInspectorItem> Blueprints { get; set; } = new();
    public List<DuplicateCleanerItem> Duplicates { get; set; } = new();
    public List<DuplicateCleanerItem> EmptyFolders { get; set; } = new();
    public List<AssetUsageItem> Usage { get; set; } = new();

    public static AssetManagerReport Empty { get; } = new();
}

public sealed class AssetHealthDashboard
{
    public int MissingCount { get; set; }
    public int BrokenCount { get; set; }
    public int DuplicateCount { get; set; }
    public int UnusedCount { get; set; }
    public int EmptyFolderCount { get; set; }
    public int IntegrityIssueCount { get; set; }
    public int IntegrityScore { get; set; } = 100;
}

public sealed class LibraryProviderNode
{
    public string Provider { get; set; } = string.Empty;
    public int BlueprintCount { get; set; }
    public List<LibraryProductNode> Products { get; set; } = new();
    public string DisplayName => $"{Provider} ({BlueprintCount:N0})";
}

public sealed class LibraryProductNode
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int BlueprintCount { get; set; }
    public List<LibraryBlueprintNode> Blueprints { get; set; } = new();
    public string DisplayName => $"{Product} ({BlueprintCount:N0})";
}

public sealed class LibraryBlueprintNode
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string Path { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime ModifiedUtc { get; set; }
    public string DisplayName => $"{Type} • {Blueprint}";
}

public sealed class BlueprintInspectorItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string Path { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime ModifiedUtc { get; set; }
    public int DependencyCount { get; set; }
    public int MissingDependencyCount { get; set; }
    public int ReverseReferenceCount { get; set; }
    public int RouteUsageCount { get; set; }
    public string Dependencies { get; set; } = string.Empty;
    public string ReverseReferences { get; set; } = string.Empty;
    public string UsedByRoutes { get; set; } = string.Empty;
    public double SizeKilobytes => Math.Round(SizeBytes / 1024.0, 1);
}

public sealed class BlueprintDependencyItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string DisplayName => string.IsNullOrWhiteSpace(Provider) ? Blueprint : Provider + "/" + Product + "/" + Blueprint;
}

public sealed class DuplicateCleanerItem
{
    public string ItemType { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public int Count { get; set; }
    public long SizeBytes { get; set; }
    public string PrimaryPath { get; set; } = string.Empty;
    public string RelatedPaths { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public double SizeKilobytes => Math.Round(SizeBytes / 1024.0, 1);
}

public sealed class AssetUsageItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public int RouteUsageCount { get; set; }
    public string RequiredByRoutes { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class AssetIntelligenceReport
{
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string CacheMode { get; set; } = string.Empty;
    public int ProviderCount { get; set; }
    public int ProductCount { get; set; }
    public int BlueprintCount { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int ReverseLinkCount { get; set; }
    public int BrokenChainCount { get; set; }
    public int OrphanAssetCount { get; set; }
    public int PackageIssueCount { get; set; }
    public int IntelligenceScore { get; set; } = 100;
    public string Summary { get; set; } = "No Asset Intelligence analysis has been run yet.";
    public List<AssetGraphNode> GraphNodes { get; set; } = new();
    public List<AssetDependencyTreeNode> DependencyTree { get; set; } = new();
    public List<BrokenChainItem> BrokenChains { get; set; } = new();
    public List<OrphanAssetItem> OrphanAssets { get; set; } = new();
    public List<PackageIntegrityItem> PackageIntegrity { get; set; } = new();
    public List<SmartSearchItem> SmartSearch { get; set; } = new();

    public static AssetIntelligenceReport Empty { get; } = new();
}

public sealed class AssetGraphNode
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string Path { get; set; } = string.Empty;
    public int DependencyCount { get; set; }
    public int ReverseReferenceCount { get; set; }
    public int RouteUsageCount { get; set; }
    public int MissingDependencyCount { get; set; }
    public string Health { get; set; } = "Unknown";
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class AssetDependencyTreeNode
{
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Status { get; set; } = "Unknown";
    public int Depth { get; set; }
    public List<AssetDependencyTreeNode> Children { get; set; } = new();
    public string DisplayName => $"[{Status}] {Blueprint}";
}

public sealed class BrokenChainItem
{
    public string RootProvider { get; set; } = string.Empty;
    public string RootProduct { get; set; } = string.Empty;
    public string RootBlueprint { get; set; } = string.Empty;
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string Severity { get; set; } = "Warning";
    public string Chain { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public int SeverityRank => Severity.Equals("Critical", StringComparison.OrdinalIgnoreCase) ? 0 : Severity.Equals("High", StringComparison.OrdinalIgnoreCase) ? 1 : Severity.Equals("Medium", StringComparison.OrdinalIgnoreCase) ? 2 : 3;
}

public sealed class OrphanAssetItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string Path { get; set; } = string.Empty;
    public int Confidence { get; set; }
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class PackageIntegrityItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int BlueprintCount { get; set; }
    public int DependencyCount { get; set; }
    public int MissingDependencies { get; set; }
    public int ConflictCount { get; set; }
    public long TotalBytes { get; set; }
    public int IntegrityScore { get; set; }
    public string Status { get; set; } = "Unknown";
    public string Recommendation { get; set; } = string.Empty;
    public double SizeMegabytes => Math.Round(TotalBytes / 1024.0 / 1024.0, 2);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class SmartSearchItem
{
    public string Category { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Health { get; set; } = string.Empty;
    public string SearchText { get; set; } = string.Empty;
}

public sealed class AutoRepairAiReport
{
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int ActionCount { get; set; }
    public int AutoSafeCount { get; set; }
    public int BackupRequiredCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int ReinstallPackageCount { get; set; }
    public int RestoreFileCount { get; set; }
    public int VerifyOnlyCount { get; set; }
    public int ConfidenceScore { get; set; }
    public string Summary { get; set; } = "No Auto Repair AI plan has been built yet.";
    public List<AutoRepairAiAction> Actions { get; set; } = new();
    public List<AutoRepairAiPackagePlan> PackagePlans { get; set; } = new();
    public List<AutoRepairAiRiskItem> Risks { get; set; } = new();

    public static AutoRepairAiReport Empty { get; } = new();
}

public sealed class AutoRepairAiAction
{
    public string Stage { get; set; } = "Review";
    public int StageRank { get; set; }
    public string Safety { get; set; } = "Manual";
    public int SafetyRank { get; set; }
    public string Action { get; set; } = "Manual Review";
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Unknown";
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public int Confidence { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public bool RequiresBackup { get; set; }
    public bool CanAutoApply { get; set; }
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AutoRepairAiPackagePlan
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int MissingBlueprints { get; set; }
    public int BrokenLinks { get; set; }
    public int ConflictIssues { get; set; }
    public int Priority { get; set; }
    public int Confidence { get; set; }
    public string Action { get; set; } = "Reinstall Package";
    public string Reason { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AutoRepairAiRiskItem
{
    public string Severity { get; set; } = "Warning";
    public int SeverityRank { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string Mitigation { get; set; } = string.Empty;
}

public sealed class RouteOptimizerReport
{
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int RouteFileCount { get; set; }
    public int DirectReferenceCount { get; set; }
    public int RequiredAssetCount { get; set; }
    public int UnusedCandidateCount { get; set; }
    public int HeavyAssetCount { get; set; }
    public int CleanupCandidateCount { get; set; }
    public long EstimatedRecoverableBytes { get; set; }
    public double EstimatedRecoverableMegabytes { get; set; }
    public int OptimizationScore { get; set; } = 100;
    public string Summary { get; set; } = "No Route Optimizer analysis has been run yet.";
    public List<RouteOptimizerUsageItem> RouteUsage { get; set; } = new();
    public List<RouteOptimizerCandidate> Candidates { get; set; } = new();
    public List<RouteOptimizerImpactItem> Impact { get; set; } = new();
    public List<RouteOptimizerPackagePlanItem> PackagePlan { get; set; } = new();
    public List<RouteOptimizerSafetyStep> SafetyPlan { get; set; } = new();
    public static RouteOptimizerReport Empty { get; } = new();
}

public sealed class RouteOptimizerUsageItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public int UsageCount { get; set; }
    public int RouteFileCount { get; set; }
    public string RouteFiles { get; set; } = string.Empty;
    public string Importance { get; set; } = "Low";
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class RouteOptimizerCandidate
{
    public string Category { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string Path { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int RouteUsageCount { get; set; }
    public int Confidence { get; set; }
    public string SafeAction { get; set; } = string.Empty;
    public string Risk { get; set; } = "Medium";
    public string Reason { get; set; } = string.Empty;
    public double SizeMegabytes => Math.Round(SizeBytes / 1024.0 / 1024.0, 2);
    public int RiskRank => Risk.Equals("Low", StringComparison.OrdinalIgnoreCase) ? 0 : Risk.Equals("Medium", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class RouteOptimizerImpactItem
{
    public string Severity { get; set; } = "Medium";
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string Impact { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class RouteOptimizerPackagePlanItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int RequiredBlueprints { get; set; }
    public int TotalBlueprints { get; set; }
    public int IntegrityScore { get; set; }
    public int Priority { get; set; }
    public string Recommendation { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class RouteOptimizerSafetyStep
{
    public int Step { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class AssetPackageBuilderReport
{
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int RouteFileCount { get; set; }
    public int RequiredBlueprintCount { get; set; }
    public int PackageFileCount { get; set; }
    public int MissingFileCount { get; set; }
    public long TotalBytes { get; set; }
    public double TotalMegabytes { get; set; }
    public int PackageScore { get; set; } = 100;
    public string Summary { get; set; } = "No Asset Package Builder plan has been built yet.";
    public List<AssetPackageFileItem> Files { get; set; } = new();
    public List<AssetPackageMissingFile> MissingFiles { get; set; } = new();
    public List<AssetPackageGroupItem> Groups { get; set; } = new();
    public List<AssetPackageManifestItem> Manifest { get; set; } = new();
    public List<AssetPackageCopyStep> CopyPlan { get; set; } = new();
    public static AssetPackageBuilderReport Empty { get; } = new();
}

public sealed class AssetPackageFileItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Status { get; set; } = "Ready";
    public string Reason { get; set; } = string.Empty;
    public double SizeMegabytes => Math.Round(SizeBytes / 1024.0 / 1024.0, 2);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AssetPackageMissingFile
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string ExpectedPath { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AssetPackageGroupItem
{
    public string PackageName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public long TotalBytes { get; set; }
    public string Recommendation { get; set; } = string.Empty;
    public double TotalMegabytes => Math.Round(TotalBytes / 1024.0 / 1024.0, 2);
}

public sealed class AssetPackageManifestItem
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class AssetPackageCopyStep
{
    public int Step { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class AssetLibraryManagementReport
{
    public string AssetsPath { get; set; } = string.Empty;
    public string RegistryPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int ProviderCount { get; set; }
    public int PackageCount { get; set; }
    public int InstalledPackageCount { get; set; }
    public int BackupCount { get; set; }
    public int RestorePointCount { get; set; }
    public int IntegrityIssueCount { get; set; }
    public int DuplicateGroupCount { get; set; }
    public int DuplicateFileCount { get; set; }
    public long DuplicateWastedBytes { get; set; }
    public int UsedAssetCount { get; set; }
    public int UnusedAssetCount { get; set; }
    public int RouteReferenceCount { get; set; }
    public int RouteFileScanCount { get; set; }
    public long UnusedCandidateBytes { get; set; }
    public int CleanupProtectedCount { get; set; }
    public int CleanupReviewCount { get; set; }
    public int CleanupReadyCount { get; set; }
    public long CleanupPotentialBytes { get; set; }
    public int BrowserProviderCount { get; set; }
    public int BrowserProductCount { get; set; }
    public int BrowserBlueprintCount { get; set; }
    public int BrowserFileCount { get; set; }
    public int StatisticsTotalFileCount { get; set; }
    public long StatisticsTotalBytes { get; set; }
    public int StatisticsBlueprintLikeCount { get; set; }
    public int StatisticsModelCount { get; set; }
    public int StatisticsTextureCount { get; set; }
    public int StatisticsAudioCount { get; set; }
    public int StatisticsScenarioFileCount { get; set; }
    public int StatisticsLargestPackageCount { get; set; }
    public int CommercialScore { get; set; } = 100;
    public string Summary { get; set; } = "No RC9.0 Library Management analysis has been run yet.";
    public List<LibraryPackageRegistryItem> PackageRegistry { get; set; } = new();
    public List<InstalledPackageDetectorItem> InstalledPackages { get; set; } = new();
    public List<LibraryBackupItem> Backups { get; set; } = new();
    public List<LibraryRestorePointItem> RestorePoints { get; set; } = new();
    public List<LibraryIntegrityMonitorItem> IntegrityIssues { get; set; } = new();
    public List<LibraryDuplicateGroupItem> DuplicateGroups { get; set; } = new();
    public List<LibraryAssetUsageItem> AssetUsage { get; set; } = new();
    public List<LibraryUnusedAssetCandidate> UnusedAssetCandidates { get; set; } = new();
    public List<LibraryRouteUsageFileItem> RouteUsageFiles { get; set; } = new();
    public List<LibraryCleanupPlanItem> CleanupPlan { get; set; } = new();
    public List<LibraryProviderNode> BrowserProviders { get; set; } = new();
    public List<LibraryProductNode> BrowserProducts { get; set; } = new();
    public List<LibraryBlueprintNode> BrowserBlueprints { get; set; } = new();
    public List<LibraryStatisticsItem> StatisticsItems { get; set; } = new();
    public List<LibraryPackageSizeItem> LargestPackages { get; set; } = new();
    public List<CommercialDashboardMetric> CommercialMetrics { get; set; } = new();

    public static AssetLibraryManagementReport Empty { get; } = new();
}

public sealed class LibraryPackageRegistryItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int BlueprintCount { get; set; }
    public int FileCount { get; set; }
    public long TotalBytes { get; set; }
    public DateTime LastModifiedUtc { get; set; }
    public string RegistryStatus { get; set; } = "Registered";
    public string Recommendation { get; set; } = string.Empty;
    public double SizeMegabytes => Math.Round(TotalBytes / 1024.0 / 1024.0, 2);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class InstalledPackageDetectorItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string DetectionSource { get; set; } = "Assets folder";
    public int BlueprintCount { get; set; }
    public int CompletenessScore { get; set; }
    public string Status { get; set; } = "Installed";
    public string Evidence { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class LibraryBackupItem
{
    public string BackupName { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public int PackageCount { get; set; }
    public long EstimatedBytes { get; set; }
    public string TargetPath { get; set; } = string.Empty;
    public string Status { get; set; } = "Planned";
    public string Recommendation { get; set; } = string.Empty;
    public double EstimatedMegabytes => Math.Round(EstimatedBytes / 1024.0 / 1024.0, 2);
}

public sealed class LibraryRestorePointItem
{
    public string RestorePoint { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string RestoreMode { get; set; } = "Package restore";
    public string SourcePath { get; set; } = string.Empty;
    public string Status { get; set; } = "Ready plan";
    public string SafetyNote { get; set; } = string.Empty;
}

public sealed class LibraryIntegrityMonitorItem
{
    public string Severity { get; set; } = "Info";
    public string Area { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Issue { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public int SeverityRank => Severity.Equals("Critical", StringComparison.OrdinalIgnoreCase) ? 0 : Severity.Equals("Warning", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
}

public sealed class LibraryDuplicateGroupItem
{
    public string Hash { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public int Count { get; set; }
    public long FileBytes { get; set; }
    public long WastedBytes { get; set; }
    public string PrimaryPath { get; set; } = string.Empty;
    public string DuplicatePaths { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public double FileMegabytes => Math.Round(FileBytes / 1024.0 / 1024.0, 2);
    public double WastedMegabytes => Math.Round(WastedBytes / 1024.0 / 1024.0, 2);
}

public sealed class LibraryAssetUsageItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int RouteUsageCount { get; set; }
    public string UsedByRouteFiles { get; set; } = string.Empty;
    public string UsageStatus { get; set; } = "Unused candidate";
    public string Recommendation { get; set; } = string.Empty;
    public double SizeMegabytes => Math.Round(SizeBytes / 1024.0 / 1024.0, 2);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class LibraryUnusedAssetCandidate
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int Confidence { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public double SizeMegabytes => Math.Round(SizeBytes / 1024.0 / 1024.0, 2);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}


public sealed class LibraryCleanupPlanItem
{
    public string SafetyStatus { get; set; } = "Review";
    public string PackageName { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int Confidence { get; set; }
    public string PlannedAction { get; set; } = "Preview only";
    public string BlockingReason { get; set; } = string.Empty;
    public string BackupRequired { get; set; } = "Yes";
    public string RestorePlan { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public double SizeMegabytes => Math.Round(SizeBytes / 1024.0 / 1024.0, 2);
}

public sealed class LibraryRouteUsageFileItem
{
    public string RouteFile { get; set; } = string.Empty;
    public int ReferenceCount { get; set; }
    public string DetectedBlueprints { get; set; } = string.Empty;
    public string Status { get; set; } = "Scanned";
}

public sealed class LibraryStatisticsItem
{
    public string Category { get; set; } = string.Empty;
    public string Metric { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = "OK";
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class LibraryPackageSizeItem
{
    public string PackageName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public int BlueprintCount { get; set; }
    public long TotalBytes { get; set; }
    public double TotalMegabytes => Math.Round(TotalBytes / 1024.0 / 1024.0, 2);
    public string ShareOfLibrary { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class CommercialDashboardMetric
{
    public string Metric { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = "OK";
    public string BusinessMeaning { get; set; } = string.Empty;
}

public sealed class RecoveryCandidateMatch
{
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string CandidateProvider { get; set; } = string.Empty;
    public string CandidateProduct { get; set; } = string.Empty;
    public string CandidateBlueprint { get; set; } = string.Empty;
    public string CandidatePath { get; set; } = string.Empty;
    public string MatchType { get; set; } = string.Empty;
    public int MatchScore { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string RecommendedUse { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(CandidateProduct) || CandidateProduct == "Unknown" ? CandidateProvider : CandidateProvider + " / " + CandidateProduct;
}

public sealed class RecoveryAssetCard
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Unknown";
    public string SourceFile { get; set; } = string.Empty;
    public string CandidatePath { get; set; } = string.Empty;
    public string PackageStatus { get; set; } = string.Empty;
    public int ConfidenceScore { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string SafetyStatus { get; set; } = string.Empty;
    public string RecoveryKey { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) || Product == "Unknown" ? Provider : Provider + " / " + Product;
}

public sealed class RecoveryPackagePlanItem
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int HighConfidenceCount { get; set; }
    public int MediumConfidenceCount { get; set; }
    public int LowConfidenceCount { get; set; }
    public double AverageConfidence { get; set; }
    public string RecommendedAction { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) || Product == "Unknown" ? Provider : Provider + " / " + Product;
}

public sealed class RecoveryActionStep
{
    public int Step { get; set; }
    public string Stage { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Safety { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}

public sealed class RecoveryExecutionPlanItem
{
    public int Order { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string BackupFolder { get; set; } = string.Empty;
    public string Validation { get; set; } = string.Empty;
    public string Rollback { get; set; } = string.Empty;
    public string Readiness { get; set; } = string.Empty;
}

public sealed class RecoveryRiskItem
{
    public string PackageName { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = string.Empty;
    public string Issue { get; set; } = string.Empty;
    public string Mitigation { get; set; } = string.Empty;
    public bool BlocksAutomaticRecovery { get; set; }
}


public sealed class AutomaticRecoveryOperation
{
    public int Order { get; set; }
    public string Mode { get; set; } = "DryRun";
    public string Status { get; set; } = "Planned";
    public string PackageName { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string BackupPath { get; set; } = string.Empty;
    public string ValidationResult { get; set; } = string.Empty;
    public string RollbackAction { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsWriteOperation { get; set; }
    public bool CanExecute { get; set; }
}

public sealed class AutomaticRecoveryTransactionLogItem
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Level { get; set; } = "Info";
    public string Operation { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
}

public sealed class AutomaticRecoveryEngineResult
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Mode { get; set; } = "DryRun";
    public int PlannedOperationCount { get; set; }
    public int ReadyOperationCount { get; set; }
    public int BlockedOperationCount { get; set; }
    public int WriteOperationCount { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<AutomaticRecoveryOperation> Operations { get; set; } = new();
    public List<AutomaticRecoveryTransactionLogItem> TransactionLog { get; set; } = new();

    public static AutomaticRecoveryEngineResult Empty { get; } = new()
    {
        Summary = "No RC10.4 automatic recovery plan has been built yet."
    };
}


public sealed class RecoveryValidationCheckItem
{
    public string Severity { get; set; } = "Info";
    public string Area { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Check { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public bool BlocksRelease { get; set; }
}

public sealed class RecoveryReportExportItem
{
    public int Order { get; set; }
    public string Section { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = "OK";
    public string Notes { get; set; } = string.Empty;
}

public sealed class RecoveryValidationReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public int TotalChecks { get; set; }
    public int PassedChecks { get; set; }
    public int WarningChecks { get; set; }
    public int FailedChecks { get; set; }
    public int ReleaseScore { get; set; }
    public string ReleaseStatus { get; set; } = "Not built";
    public string Summary { get; set; } = "No RC10.5 validation report has been built yet.";
    public List<RecoveryValidationCheckItem> Checks { get; set; } = new();
    public List<RecoveryReportExportItem> ReportItems { get; set; } = new();

    public static RecoveryValidationReport Empty { get; } = new();
}


public sealed class RecoverySessionHistoryItem
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string SessionId { get; set; } = string.Empty;
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int PackagePlanCount { get; set; }
    public int ReadyOperationCount { get; set; }
    public int BlockedOperationCount { get; set; }
    public int ReleaseScore { get; set; }
    public string ReleaseStatus { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
}

public sealed class RecoverySessionCheckpoint
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class RecoverySessionSnapshot
{
    public string SessionId { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string AppVersion { get; set; } = "RC10.8";
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public string SessionStatus { get; set; } = "Not built";
    public string Summary { get; set; } = string.Empty;
    public IntelligentAssetRecoveryReport RecoveryReport { get; set; } = IntelligentAssetRecoveryReport.Empty;
    public List<RecoverySessionHistoryItem> History { get; set; } = new();
    public List<RecoverySessionCheckpoint> Checkpoints { get; set; } = new();
    public RecoveryIntegrityReport IntegrityReport { get; set; } = RecoveryIntegrityReport.Empty;
    public RecoveryRollbackReport RollbackReport { get; set; } = RecoveryRollbackReport.Empty;
    public RecoveryReleaseFreezeReport ReleaseFreezeReport { get; set; } = RecoveryReleaseFreezeReport.Empty;

    public static RecoverySessionSnapshot Empty { get; } = new()
    {
        SessionStatus = "Not built",
        Summary = "No RC10.8 recovery session has been saved yet."
    };
}



public sealed class RecoveryRollbackPoint
{
    public int Order { get; set; }
    public string Status { get; set; } = "Planned";
    public string PackageName { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string BackupPath { get; set; } = string.Empty;
    public bool BackupExists { get; set; }
    public bool TargetExists { get; set; }
    public bool CanRollback { get; set; }
    public string Verification { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
}

public sealed class RecoveryRollbackActionItem
{
    public int Step { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Safety { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}

public sealed class RecoveryRollbackReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Mode { get; set; } = "Plan";
    public string Status { get; set; } = "Not built";
    public int RollbackPointCount { get; set; }
    public int AvailableRollbackCount { get; set; }
    public int PlannedRollbackCount { get; set; }
    public int BlockedRollbackCount { get; set; }
    public int RollbackReadinessScore { get; set; }
    public string Summary { get; set; } = "No RC10.8 rollback report has been built yet.";
    public List<RecoveryRollbackPoint> RollbackPoints { get; set; } = new();
    public List<RecoveryRollbackActionItem> Actions { get; set; } = new();
    public List<AutomaticRecoveryTransactionLogItem> AuditLog { get; set; } = new();

    public static RecoveryRollbackReport Empty { get; } = new();
}

public sealed class RecoveryIntegrityAuditItem
{
    public int Order { get; set; }
    public string Severity { get; set; } = "Info";
    public string Area { get; set; } = string.Empty;
    public string Finding { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public bool BlocksAutomaticRecovery { get; set; }
}

public sealed class RecoveryIntegrityReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Not built";
    public int TotalChecks { get; set; }
    public int PassedChecks { get; set; }
    public int WarningChecks { get; set; }
    public int BlockedChecks { get; set; }
    public int IntegrityScore { get; set; }
    public string Summary { get; set; } = "No RC10.8 integrity audit has been built yet.";
    public List<RecoveryIntegrityAuditItem> Items { get; set; } = new();

    public static RecoveryIntegrityReport Empty { get; } = new();
}



public sealed class RecoveryReleaseFreezeModuleStatus
{
    public int Order { get; set; }
    public string Module { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public int Score { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class RecoveryReleaseFreezeChecklistItem
{
    public int Order { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Result { get; set; } = "Review";
    public bool BlocksRelease { get; set; }
    public string Details { get; set; } = string.Empty;
}

public sealed class RecoveryReleaseFreezeReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC10.9";
    public string Status { get; set; } = "Not built";
    public int ModuleCount { get; set; }
    public int ReadyModuleCount { get; set; }
    public int ReviewModuleCount { get; set; }
    public int BlockedModuleCount { get; set; }
    public int ChecklistCount { get; set; }
    public int BlockingIssueCount { get; set; }
    public int FreezeScore { get; set; }
    public string Summary { get; set; } = "No RC10.9 release freeze audit has been built yet.";
    public List<RecoveryReleaseFreezeModuleStatus> Modules { get; set; } = new();
    public List<RecoveryReleaseFreezeChecklistItem> Checklist { get; set; } = new();

    public static RecoveryReleaseFreezeReport Empty { get; } = new();
}

public sealed class IntelligentAssetRecoveryReport
{
    public string RoutePath { get; set; } = string.Empty;
    public string AssetsPath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int MissingCount { get; set; }
    public int PackagePlanCount { get; set; }
    public int HighConfidenceCount { get; set; }
    public int MediumConfidenceCount { get; set; }
    public int LowConfidenceCount { get; set; }
    public int OverallConfidence { get; set; }
    public int ExecutionPlanCount { get; set; }
    public int ReadyToRecoverCount { get; set; }
    public int BlockedByRiskCount { get; set; }
    public int AutomaticRecoveryOperationCount { get; set; }
    public int AutomaticRecoveryReadyCount { get; set; }
    public int AutomaticRecoveryBlockedCount { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<RecoveryAssetCard> RecoveryCards { get; set; } = new();
    public List<RecoveryPackagePlanItem> PackagePlans { get; set; } = new();
    public List<RecoveryActionStep> ActionSteps { get; set; } = new();
    public List<RecoveryCandidateMatch> CandidateMatches { get; set; } = new();
    public List<RecoveryExecutionPlanItem> ExecutionPlan { get; set; } = new();
    public List<RecoveryRiskItem> Risks { get; set; } = new();
    public AutomaticRecoveryEngineResult AutomaticRecovery { get; set; } = AutomaticRecoveryEngineResult.Empty;
    public RecoveryValidationReport ValidationReport { get; set; } = RecoveryValidationReport.Empty;
    public RecoveryIntegrityReport IntegrityReport { get; set; } = RecoveryIntegrityReport.Empty;
    public RecoveryRollbackReport RollbackReport { get; set; } = RecoveryRollbackReport.Empty;
    public RecoveryReleaseFreezeReport ReleaseFreezeReport { get; set; } = RecoveryReleaseFreezeReport.Empty;

    public static IntelligentAssetRecoveryReport Empty { get; } = new()
    {
        Summary = "No RC10.8 recovery analysis has been built yet."
    };
}


public sealed class CommercialRecoveryWorkspaceSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.1";
    public string WorkspaceStatus { get; set; } = "Not built";
    public int WorkspaceScore { get; set; }
    public int WizardStepCount { get; set; }
    public int ReadyWizardStepCount { get; set; }
    public int ReviewWizardStepCount { get; set; }
    public int BlockedWizardStepCount { get; set; }
    public int ProblemCardCount { get; set; }
    public int ReadyProblemCardCount { get; set; }
    public int ReviewProblemCardCount { get; set; }
    public int BlockedProblemCardCount { get; set; }
    public string PrimaryAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.1 commercial workspace has been built yet.";
    public List<CommercialRecoveryWizardStep> WizardSteps { get; set; } = new();
    public List<CommercialRecoveryProblemCard> ProblemCards { get; set; } = new();
    public List<CommercialRecoveryRecommendation> Recommendations { get; set; } = new();

    public static CommercialRecoveryWorkspaceSummary Empty { get; } = new();
}

public sealed class CommercialRecoveryWizardStep
{
    public int Order { get; set; }
    public string Step { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public int Score { get; set; }
    public string UserAction { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
}

public sealed class CommercialRecoveryProblemCard
{
    public int Order { get; set; }
    public string Status { get; set; } = "Review";
    public string MissingBlueprint { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string BestCandidate { get; set; } = string.Empty;
    public int Confidence { get; set; }
    public string RecommendedAction { get; set; } = string.Empty;
    public string UserMessage { get; set; } = string.Empty;
}

public sealed class CommercialRecoveryRecommendation
{
    public int Order { get; set; }
    public string Priority { get; set; } = "Normal";
    public string Area { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}


public sealed class GuidedRecoveryAssistantSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.1";
    public string AssistantStatus { get; set; } = "Not built";
    public int AssistantScore { get; set; }
    public int NextActionCount { get; set; }
    public int HighPriorityActionCount { get; set; }
    public int SafeActionCount { get; set; }
    public int ManualReviewCount { get; set; }
    public string PrimaryGuidance { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.1 guided recovery assistant has been built yet.";
    public List<GuidedRecoveryNextAction> NextActions { get; set; } = new();
    public List<GuidedRecoveryDecisionItem> DecisionItems { get; set; } = new();
    public List<GuidedRecoveryHint> UserHints { get; set; } = new();

    public static GuidedRecoveryAssistantSummary Empty { get; } = new();
}

public sealed class GuidedRecoveryNextAction
{
    public int Order { get; set; }
    public string Priority { get; set; } = "Normal";
    public string Status { get; set; } = "Review";
    public string Action { get; set; } = string.Empty;
    public string Why { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
}

public sealed class GuidedRecoveryDecisionItem
{
    public int Order { get; set; }
    public string Decision { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public int Confidence { get; set; }
}

public sealed class GuidedRecoveryHint
{
    public int Order { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Hint { get; set; } = string.Empty;
    public string UserBenefit { get; set; } = string.Empty;
}


public sealed class CommercialUxOverviewSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.2";
    public string OverviewStatus { get; set; } = "Not built";
    public int OverviewScore { get; set; }
    public int HealthCardCount { get; set; }
    public int NavigationItemCount { get; set; }
    public int FunnelStepCount { get; set; }
    public int ReadyActionCount { get; set; }
    public int ReviewActionCount { get; set; }
    public int BlockedActionCount { get; set; }
    public string PrimaryMessage { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.2 commercial overview has been built yet.";
    public List<CommercialUxHealthCard> HealthCards { get; set; } = new();
    public List<CommercialUxNavigationItem> NavigationItems { get; set; } = new();
    public List<CommercialUxFunnelStep> FunnelSteps { get; set; } = new();

    public static CommercialUxOverviewSummary Empty { get; } = new();
}

public sealed class CommercialUxHealthCard
{
    public int Order { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public int Score { get; set; }
    public string CustomerMessage { get; set; } = string.Empty;
    public string InternalEvidence { get; set; } = string.Empty;
}

public sealed class CommercialUxNavigationItem
{
    public int Order { get; set; }
    public string Destination { get; set; } = string.Empty;
    public string WhenToUse { get; set; } = string.Empty;
    public string UserBenefit { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
}

public sealed class CommercialUxFunnelStep
{
    public int Order { get; set; }
    public string Step { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public int Count { get; set; }
    public string NextAction { get; set; } = string.Empty;
}


public sealed class RecoveryCommandCenterSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.3";
    public string CommandStatus { get; set; } = "Not built";
    public int CommandScore { get; set; }
    public int CommandCount { get; set; }
    public int ReadyCommandCount { get; set; }
    public int ReviewCommandCount { get; set; }
    public int BlockedCommandCount { get; set; }
    public int PriorityItemCount { get; set; }
    public int QuickActionCount { get; set; }
    public string PrimaryCommand { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.3 command center has been built yet.";
    public List<RecoveryCommandCenterCommand> Commands { get; set; } = new();
    public List<RecoveryCommandCenterPriorityItem> PriorityQueue { get; set; } = new();
    public List<RecoveryCommandCenterQuickAction> QuickActions { get; set; } = new();

    public static RecoveryCommandCenterSummary Empty { get; } = new();
}

public sealed class RecoveryCommandCenterCommand
{
    public int Order { get; set; }
    public string Command { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public string Status { get; set; } = "Review";
    public string Evidence { get; set; } = string.Empty;
    public string NextStep { get; set; } = string.Empty;
}

public sealed class RecoveryCommandCenterPriorityItem
{
    public int Order { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Severity { get; set; } = "Normal";
    public int Count { get; set; }
    public string Action { get; set; } = string.Empty;
}

public sealed class RecoveryCommandCenterQuickAction
{
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}


public sealed class RecoveryWorkflowAutomationSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.4";
    public string AutomationStatus { get; set; } = "Not built";
    public int AutomationScore { get; set; }
    public int WorkflowCount { get; set; }
    public int ReadyWorkflowCount { get; set; }
    public int ReviewWorkflowCount { get; set; }
    public int BlockedWorkflowCount { get; set; }
    public int GateCount { get; set; }
    public int PassedGateCount { get; set; }
    public int FailedGateCount { get; set; }
    public int QueueItemCount { get; set; }
    public string PrimaryAutomationAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.4 workflow automation has been built yet.";
    public List<RecoveryWorkflowAutomationItem> Workflows { get; set; } = new();
    public List<RecoveryWorkflowGate> Gates { get; set; } = new();
    public List<RecoveryWorkflowQueueItem> Queue { get; set; } = new();

    public static RecoveryWorkflowAutomationSummary Empty { get; } = new();
}

public sealed class RecoveryWorkflowAutomationItem
{
    public int Order { get; set; }
    public string Workflow { get; set; } = string.Empty;
    public string Trigger { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public string SafetyMode { get; set; } = "Dry Run";
    public string ExpectedOutput { get; set; } = string.Empty;
    public string NextStep { get; set; } = string.Empty;
}

public sealed class RecoveryWorkflowGate
{
    public int Order { get; set; }
    public string Gate { get; set; } = string.Empty;
    public string Result { get; set; } = "Review";
    public int Score { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}

public sealed class RecoveryWorkflowQueueItem
{
    public int Order { get; set; }
    public string QueueAction { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public string Owner { get; set; } = "User";
    public string Status { get; set; } = "Review";
    public string Reason { get; set; } = string.Empty;
}


public sealed class RecoveryPresetProfileSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.5";
    public string ProfileStatus { get; set; } = "Not built";
    public int ProfileScore { get; set; }
    public int PresetCount { get; set; }
    public int RecommendedPresetCount { get; set; }
    public int SafePresetCount { get; set; }
    public int UserProfileCount { get; set; }
    public int ProfileRuleCount { get; set; }
    public string SelectedPresetName { get; set; } = string.Empty;
    public string PrimaryProfileAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.5 recovery presets and user profiles have been built yet.";
    public List<RecoveryPresetItem> Presets { get; set; } = new();
    public List<RecoveryUserProfileItem> UserProfiles { get; set; } = new();
    public List<RecoveryProfileRuleItem> ProfileRules { get; set; } = new();

    public static RecoveryPresetProfileSummary Empty { get; } = new();
}

public sealed class RecoveryPresetItem
{
    public int Order { get; set; }
    public string PresetName { get; set; } = string.Empty;
    public string IntendedUser { get; set; } = string.Empty;
    public string SafetyLevel { get; set; } = "Safe";
    public string Status { get; set; } = "Review";
    public int Score { get; set; }
    public string EnabledModules { get; set; } = string.Empty;
    public string RecommendedWhen { get; set; } = string.Empty;
    public string GuardRails { get; set; } = string.Empty;
}

public sealed class RecoveryUserProfileItem
{
    public int Order { get; set; }
    public string ProfileName { get; set; } = string.Empty;
    public string RecoveryMode { get; set; } = string.Empty;
    public string DefaultPreset { get; set; } = string.Empty;
    public string ExportFormat { get; set; } = "JSON";
    public string SessionPolicy { get; set; } = string.Empty;
    public string Benefit { get; set; } = string.Empty;
}

public sealed class RecoveryProfileRuleItem
{
    public int Order { get; set; }
    public string Rule { get; set; } = string.Empty;
    public string Condition { get; set; } = string.Empty;
    public string AppliedPreset { get; set; } = string.Empty;
    public string Result { get; set; } = "Review";
    public string UserMessage { get; set; } = string.Empty;
}



public sealed class RecoveryClientReportSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.6";
    public string ReportStatus { get; set; } = "Not built";
    public int ReportScore { get; set; }
    public int ClientSummaryCount { get; set; }
    public int ExportArtifactCount { get; set; }
    public int FindingCount { get; set; }
    public int RecommendationCount { get; set; }
    public string ClientHeadline { get; set; } = string.Empty;
    public string PrimaryReportAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.6 client recovery report has been built yet.";
    public List<RecoveryClientSummaryItem> ClientSummaryItems { get; set; } = new();
    public List<RecoveryExportArtifactItem> ExportArtifacts { get; set; } = new();
    public List<RecoveryReportFindingItem> Findings { get; set; } = new();
    public List<RecoveryReportRecommendationItem> Recommendations { get; set; } = new();

    public static RecoveryClientReportSummary Empty { get; } = new();
}

public sealed class RecoveryClientSummaryItem
{
    public int Order { get; set; }
    public string Section { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public string ClientMessage { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
}

public sealed class RecoveryExportArtifactItem
{
    public int Order { get; set; }
    public string ArtifactName { get; set; } = string.Empty;
    public string Format { get; set; } = "JSON";
    public string Purpose { get; set; } = string.Empty;
    public string SourceModule { get; set; } = string.Empty;
    public string Status { get; set; } = "Ready";
}

public sealed class RecoveryReportFindingItem
{
    public int Order { get; set; }
    public string Severity { get; set; } = "Info";
    public string Area { get; set; } = string.Empty;
    public string Finding { get; set; } = string.Empty;
    public string Impact { get; set; } = string.Empty;
}

public sealed class RecoveryReportRecommendationItem
{
    public int Order { get; set; }
    public string Priority { get; set; } = "Normal";
    public string Recommendation { get; set; } = string.Empty;
    public string Owner { get; set; } = "User";
    public string ExpectedResult { get; set; } = string.Empty;
}

public sealed class RecoveryQualityGateAuditSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.7";
    public string QualityStatus { get; set; } = "Not built";
    public int QualityScore { get; set; }
    public int GateCount { get; set; }
    public int ReadyGateCount { get; set; }
    public int ReviewGateCount { get; set; }
    public int BlockedGateCount { get; set; }
    public int FindingCount { get; set; }
    public int ActionCount { get; set; }
    public string SelectedPresetName { get; set; } = string.Empty;
    public string PrimaryQualityAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.7 quality gate audit has been built yet.";
    public List<RecoveryQualityGateItem> Gates { get; set; } = new();
    public List<RecoveryQualityFindingItem> Findings { get; set; } = new();
    public List<RecoveryQualityActionItem> Actions { get; set; } = new();

    public static RecoveryQualityGateAuditSummary Empty { get; } = new();
}

public sealed class RecoveryQualityGateItem
{
    public int Order { get; set; }
    public string Gate { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public string Evidence { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}

public sealed class RecoveryQualityFindingItem
{
    public int Order { get; set; }
    public string Severity { get; set; } = "Info";
    public string Area { get; set; } = string.Empty;
    public string Finding { get; set; } = string.Empty;
    public string Impact { get; set; } = string.Empty;
}

public sealed class RecoveryQualityActionItem
{
    public int Order { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public string Description { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
}


public sealed class RecoveryReleaseReadinessSummary
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC11.9";
    public string ReadinessStatus { get; set; } = "Not built";
    public int ReadinessScore { get; set; }
    public int AreaCount { get; set; }
    public int ReadyAreaCount { get; set; }
    public int ReviewAreaCount { get; set; }
    public int BlockedAreaCount { get; set; }
    public int MilestoneCount { get; set; }
    public int PackageItemCount { get; set; }
    public string PrimaryReleaseAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC11.9 release readiness center has been built yet.";
    public List<RecoveryReleaseReadinessArea> Areas { get; set; } = new();
    public List<RecoveryReleaseReadinessMilestone> Milestones { get; set; } = new();
    public List<RecoveryReleasePackageItem> PackageItems { get; set; } = new();

    public static RecoveryReleaseReadinessSummary Empty { get; } = new();
}

public sealed class RecoveryReleaseReadinessArea
{
    public int Order { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public int Score { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string NextAction { get; set; } = string.Empty;
}

public sealed class RecoveryReleaseReadinessMilestone
{
    public int Order { get; set; }
    public string Milestone { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public string Owner { get; set; } = "Product";
    public string Result { get; set; } = string.Empty;
}

public sealed class RecoveryReleasePackageItem
{
    public int Order { get; set; }
    public string Item { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = "Review";
    public string Purpose { get; set; } = string.Empty;
}

public sealed class AiAssetRecoveryReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "RC12.0";
    public string AnalysisStatus { get; set; } = "Not built";
    public int MissingAssetCount { get; set; }
    public int IndexedCandidateCount { get; set; }
    public int RecoveredOriginCount { get; set; }
    public int StrongCandidateCount { get; set; }
    public int ReviewCandidateCount { get; set; }
    public int WeakCandidateCount { get; set; }
    public int NoCandidateCount { get; set; }
    public int KnowledgeRecordCount { get; set; }
    public int KnownOriginCount { get; set; }
    public int PatternCount { get; set; }
    public int StrongPatternCount { get; set; }
    public int ReviewPatternCount { get; set; }
    public int SimilarMatchGroupCount { get; set; }
    public int StrongSimilarMatchCount { get; set; }
    public int ReviewSimilarMatchCount { get; set; }
    public int AutoRecommendationCount { get; set; }
    public int SafeAutoRecommendationCount { get; set; }
    public int ReviewAutoRecommendationCount { get; set; }
    public int CommercialDecisionCount { get; set; }
    public int ClientReadyRecoveryCount { get; set; }
    public int OperatorApprovalRecoveryCount { get; set; }
    public int KnowledgeRequiredRecoveryCount { get; set; }
    public int CommercialPackagePlanCount { get; set; }
    public int CommercialReadinessScore { get; set; }
    public string CommercialReadinessLabel { get; set; } = string.Empty;
    public string CommercialExecutiveSummary { get; set; } = string.Empty;
    public int ValidationDecisionCount { get; set; }
    public int ValidatedRecoveryCount { get; set; }
    public int ValidationReviewRequiredCount { get; set; }
    public int ValidationBlockedCount { get; set; }
    public int TrustedRecoveryPercent { get; set; }
    public int AverageValidationScore { get; set; }
    public string ValidationReadinessLabel { get; set; } = string.Empty;
    public string ValidationAuditSummary { get; set; } = string.Empty;
    public int AutoRecoveryExecutionPlanCount { get; set; }
    public int AutoRecoveryDryRunActionCount { get; set; }
    public int AutoRecoveryExecutableActionCount { get; set; }
    public int AutoRecoverySkippedActionCount { get; set; }
    public int AutoRecoverySafetyEventCount { get; set; }
    public int AutoRecoveryReadinessScore { get; set; }
    public string AutoRecoveryReadinessLabel { get; set; } = string.Empty;
    public string AutoRecoveryExecutionSummary { get; set; } = string.Empty;
    public int ConfidenceScore { get; set; }
    public string PrimaryRecoveryAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "No RC12.0 AI Asset Recovery Core analysis has been run yet.";
    public List<AiAssetFingerprint> Fingerprints { get; set; } = new();
    public List<AiAssetOriginGroup> OriginGroups { get; set; } = new();
    public List<AiAssetCandidate> Candidates { get; set; } = new();
    public List<AiRecoverySuggestion> Suggestions { get; set; } = new();
    public List<AiAssetKnowledgeRecord> KnowledgeRecords { get; set; } = new();
    public List<AiAssetPattern> Patterns { get; set; } = new();
    public List<AiPatternAction> PatternActions { get; set; } = new();
    public List<AiSimilarAssetMatchGroup> SimilarMatchGroups { get; set; } = new();
    public List<AiSimilarAssetMember> SimilarMatchMembers { get; set; } = new();
    public List<AiAutoRecoveryRecommendation> AutoRecommendations { get; set; } = new();
    public List<AiAutoRecoveryActionPlan> AutoActionPlans { get; set; } = new();
    public List<AiCommercialRecoveryDecision> CommercialRecoveryDecisions { get; set; } = new();
    public List<AiCommercialRecoveryPackagePlan> CommercialRecoveryPackages { get; set; } = new();
    public List<AiCommercialRecoveryRiskItem> CommercialRecoveryRisks { get; set; } = new();
    public List<AiRecoveryValidationResult> ValidationResults { get; set; } = new();
    public List<AiRecoveryAuditEntry> ValidationAuditLog { get; set; } = new();
    public List<AiRecoveryExplainabilityItem> ExplainabilityReport { get; set; } = new();
    public List<AiAutoRecoveryExecutionPlan> AutoRecoveryExecutionPlans { get; set; } = new();
    public List<AiAutoRecoveryExecutionStep> AutoRecoveryExecutionSteps { get; set; } = new();
    public List<AiAutoRecoverySafetyEvent> AutoRecoverySafetyEvents { get; set; } = new();

    public static AiAssetRecoveryReport Empty { get; } = new();
}

public sealed class AiAssetFingerprint
{
    public string MissingAsset { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Unknown";
    public string SemanticType { get; set; } = "Unknown";
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string FolderSignature { get; set; } = string.Empty;
    public string TokenSignature { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public string RecoveryKey { get; set; } = string.Empty;
}

public sealed class AiAssetKnowledgeRecord
{
    public string RecoveryKey { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string SemanticType { get; set; } = "Unknown";
    public int MissingCount { get; set; }
    public int CandidateCount { get; set; }
    public double BestConfidence { get; set; }
    public string BestCandidateOrigin { get; set; } = string.Empty;
    public string SampleBlueprints { get; set; } = string.Empty;
    public string LearningStatus { get; set; } = "Review";
    public string CommercialValue { get; set; } = string.Empty;
    public string RecommendedKnowledgeAction { get; set; } = string.Empty;
    public double BestConfidencePercent => Math.Round(BestConfidence * 100, 1);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}


public sealed class AiAssetPattern
{
    public int Rank { get; set; }
    public string PatternKind { get; set; } = string.Empty;
    public string PatternKey { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string SemanticType { get; set; } = "Unknown";
    public int MissingCount { get; set; }
    public int CandidateCount { get; set; }
    public double Confidence { get; set; }
    public string Strength { get; set; } = "Review";
    public string Evidence { get; set; } = string.Empty;
    public string SampleAssets { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public double ConfidencePercent => Math.Round(Confidence * 100, 1);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AiPatternAction
{
    public string Priority { get; set; } = "Review";
    public string Scope { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public int AffectedAssets { get; set; }
    public double Confidence { get; set; }
    public string SafetyLevel { get; set; } = "Manual review";
    public string Reason { get; set; } = string.Empty;
}


public sealed class AiSimilarAssetMatchGroup
{
    public int Rank { get; set; }
    public string MatchKey { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string SemanticType { get; set; } = "Unknown";
    public int MissingCount { get; set; }
    public int MemberCount { get; set; }
    public double SimilarityScore { get; set; }
    public string Strength { get; set; } = "Review";
    public string SharedEvidence { get; set; } = string.Empty;
    public string SampleAssets { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public double SimilarityPercent => Math.Round(SimilarityScore * 100, 1);
}

public sealed class AiSimilarAssetMember
{
    public int GroupRank { get; set; }
    public string MatchKey { get; set; } = string.Empty;
    public string MissingAsset { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string SemanticType { get; set; } = "Unknown";
    public string FileName { get; set; } = string.Empty;
    public string FolderSignature { get; set; } = string.Empty;
    public double SimilarityScore { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public double SimilarityPercent => Math.Round(SimilarityScore * 100, 1);
}


public sealed class AiAutoRecoveryRecommendation
{
    public int Rank { get; set; }
    public string Priority { get; set; } = "Review";
    public string MissingAsset { get; set; } = string.Empty;
    public string RecommendedOrigin { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string RecoveryMode { get; set; } = "Manual review";
    public string SafetyLevel { get; set; } = "Manual review";
    public double Confidence { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string SourceLayer { get; set; } = string.Empty;
    public string NextStep { get; set; } = string.Empty;
    public double ConfidencePercent => Math.Round(Confidence * 100, 1);
}

public sealed class AiAutoRecoveryActionPlan
{
    public int Order { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string ActionType { get; set; } = "Review";
    public int AffectedAssets { get; set; }
    public double AverageConfidence { get; set; }
    public string SafetyLevel { get; set; } = "Manual review";
    public string Instruction { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public double AverageConfidencePercent => Math.Round(AverageConfidence * 100, 1);
}


public sealed class AiCommercialRecoveryDecision
{
    public int Rank { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string SemanticType { get; set; } = "Unknown";
    public string RecommendedOrigin { get; set; } = string.Empty;
    public string CommercialDecision { get; set; } = "Operator approval";
    public string BusinessValue { get; set; } = string.Empty;
    public string SafetyRisk { get; set; } = "Medium";
    public double Confidence { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string ClientMessage { get; set; } = string.Empty;
    public string OperatorInstruction { get; set; } = string.Empty;
    public double ConfidencePercent => Math.Round(Confidence * 100, 1);
}

public sealed class AiCommercialRecoveryPackagePlan
{
    public int Order { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public int AffectedAssets { get; set; }
    public int ReadyCount { get; set; }
    public int ReviewCount { get; set; }
    public int BlockedCount { get; set; }
    public double AverageConfidence { get; set; }
    public string PackageRisk { get; set; } = "Medium";
    public string CommercialStage { get; set; } = string.Empty;
    public string RecommendedWorkflow { get; set; } = string.Empty;
    public string ClientReportText { get; set; } = string.Empty;
    public double AverageConfidencePercent => Math.Round(AverageConfidence * 100, 1);
}

public sealed class AiCommercialRecoveryRiskItem
{
    public string Risk { get; set; } = string.Empty;
    public int AffectedAssets { get; set; }
    public string Severity { get; set; } = "Medium";
    public string Status { get; set; } = "Review";
    public string Mitigation { get; set; } = string.Empty;
}


public sealed class AiRecoveryValidationResult
{
    public int Rank { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string RecommendedOrigin { get; set; } = string.Empty;
    public string FinalDecision { get; set; } = "Review Required";
    public string ValidationLevel { get; set; } = "Review";
    public string ProtectionLevel { get; set; } = "Review";
    public double ValidationScore { get; set; }
    public double CommercialConfidence { get; set; }
    public string ProviderCheck { get; set; } = "Unknown";
    public string ProductCheck { get; set; } = "Unknown";
    public string BlueprintCheck { get; set; } = "Unknown";
    public string RecoveryKeyCheck { get; set; } = "Unknown";
    public string PathStructureCheck { get; set; } = "Unknown";
    public string Explanation { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public double ValidationScorePercent => Math.Round(ValidationScore * 100, 1);
    public double CommercialConfidencePercent => Math.Round(CommercialConfidence * 100, 1);
}

public sealed class AiRecoveryAuditEntry
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int Order { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string RecommendedOrigin { get; set; } = string.Empty;
    public string Decision { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public double ValidationScore { get; set; }
    public string ProtectionLevel { get; set; } = string.Empty;
    public string Operator { get; set; } = "AI Recovery Validation";
    public string Explanation { get; set; } = string.Empty;
    public double ConfidencePercent => Math.Round(Confidence * 100, 1);
    public double ValidationScorePercent => Math.Round(ValidationScore * 100, 1);
}

public sealed class AiRecoveryExplainabilityItem
{
    public int Rank { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string DecisionChain { get; set; } = string.Empty;
    public string PatternEvidence { get; set; } = string.Empty;
    public string KnowledgeEvidence { get; set; } = string.Empty;
    public string SimilarityEvidence { get; set; } = string.Empty;
    public string CommercialEvidence { get; set; } = string.Empty;
    public string ValidationEvidence { get; set; } = string.Empty;
    public string FinalExplanation { get; set; } = string.Empty;
}

public sealed class AiAutoRecoveryExecutionPlan
{
    public int Order { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string ExecutionMode { get; set; } = "Dry Run";
    public string SafetyStatus { get; set; } = "Review";
    public int TrustedActions { get; set; }
    public int ReviewActions { get; set; }
    public int BlockedActions { get; set; }
    public double AverageValidationScore { get; set; }
    public string BackupRequirement { get; set; } = "Required";
    public string OperatorInstruction { get; set; } = string.Empty;
    public string ClientReadyMessage { get; set; } = string.Empty;
    public double AverageValidationScorePercent => Math.Round(AverageValidationScore * 100, 1);
}

public sealed class AiAutoRecoveryExecutionStep
{
    public int Order { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string MissingAsset { get; set; } = string.Empty;
    public string RecommendedOrigin { get; set; } = string.Empty;
    public string ExecutionState { get; set; } = "Skipped";
    public string Operation { get; set; } = "Dry run";
    public double ValidationScore { get; set; }
    public double Confidence { get; set; }
    public string GuardRail { get; set; } = string.Empty;
    public string DryRunResult { get; set; } = string.Empty;
    public string AuditMessage { get; set; } = string.Empty;
    public double ValidationScorePercent => Math.Round(ValidationScore * 100, 1);
    public double ConfidencePercent => Math.Round(Confidence * 100, 1);
}

public sealed class AiAutoRecoverySafetyEvent
{
    public int Order { get; set; }
    public string Severity { get; set; } = "Info";
    public string Scope { get; set; } = string.Empty;
    public string Event { get; set; } = string.Empty;
    public string GuardRail { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}

public sealed class AiAssetOriginGroup
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public string SemanticTypes { get; set; } = string.Empty;
    public string RecoveryPriority { get; set; } = "Normal";
    public string OriginEvidence { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AiAssetCandidate
{
    public int Rank { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Unknown";
    public string Path { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string ConfidenceLabel { get; set; } = "Review";
    public string Evidence { get; set; } = string.Empty;
    public string OriginHint { get; set; } = string.Empty;
    public double ConfidencePercent => Math.Round(Confidence * 100, 1);
    public string PackageName => string.IsNullOrWhiteSpace(Product) ? Provider : Provider + " / " + Product;
}

public sealed class AiRecoverySuggestion
{
    public string MissingAsset { get; set; } = string.Empty;
    public string Priority { get; set; } = "Review";
    public string SuggestedOrigin { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string SafetyLevel { get; set; } = "Manual review";
    public string Explanation { get; set; } = string.Empty;
}


public sealed class AssetResolverLibraryFile
{
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string SourcePath { get; set; } = string.Empty;
    public string SourceContainer { get; set; } = string.Empty;
    public string SourceKind { get; set; } = "Folder";
    public long Length { get; set; }
    public string FileName => System.IO.Path.GetFileName(Blueprint);
    public string Identity => string.Join("\\", Provider, Product, Blueprint).Trim('\\');
}

public sealed class AssetResolverCandidate
{
    public string MissingAsset { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string Type { get; set; } = "Blueprint";
    public string SourcePath { get; set; } = string.Empty;
    public string SourceContainer { get; set; } = string.Empty;
    public string SourceKind { get; set; } = "Folder";
    public string TargetPath { get; set; } = string.Empty;
    public double Score { get; set; }
    public string MatchLevel { get; set; } = "Review";
    public string Reason { get; set; } = string.Empty;
    public bool SourceExists { get; set; }
    public bool TargetExists { get; set; }
    public bool SafeToRestore { get; set; }
    public string SafetyStatus { get; set; } = "Review";
    public string RecommendedAction { get; set; } = "Operator review";
}

public sealed class AssetResolverPlanItem
{
    public string MissingAsset { get; set; } = string.Empty;
    public int CandidateCount { get; set; }
    public double BestScore { get; set; }
    public string BestCandidate { get; set; } = string.Empty;
    public string SafetyStatus { get; set; } = "NoCandidate";
    public string RecommendedAction { get; set; } = "Find manually";
    public string Explanation { get; set; } = string.Empty;
}

public sealed class AssetResolverPlan
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string TargetAssetsPath { get; set; } = string.Empty;
    public List<string> LibraryRoots { get; set; } = new();
    public int MissingAssetCount { get; set; }
    public int IndexedLibraryFileCount { get; set; }
    public int CandidateCount { get; set; }
    public int SafeRestoreCount { get; set; }
    public int ReviewRequiredCount { get; set; }
    public int NoCandidateCount { get; set; }
    public double AverageBestScore { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<AssetResolverPlanItem> Items { get; set; } = new();
    public List<AssetResolverCandidate> Candidates { get; set; } = new();

    public static AssetResolverPlan Empty { get; } = new()
    {
        Summary = "Intelligent Asset Resolver has not been run yet."
    };
}

public sealed class AssetRecoveryOperation
{
    public int Order { get; set; }
    public string MissingAsset { get; set; } = string.Empty;
    public string SourceKind { get; set; } = "Folder";
    public string SourcePath { get; set; } = string.Empty;
    public string SourceContainer { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public double Score { get; set; }
    public string OperationType { get; set; } = "CopyFileDryRun";
    public string Status { get; set; } = "ReviewRequired";
    public bool IsExecutable { get; set; }
    public bool SourceExists { get; set; }
    public bool TargetExists { get; set; }
    public bool TargetDirectoryExists { get; set; }
    public bool ConflictDetected { get; set; }
    public string SafetyMessage { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}

public sealed class AssetRecoveryExecutionPlan
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string TargetAssetsPath { get; set; } = string.Empty;
    public int OperationCount { get; set; }
    public int ReadyOperationCount { get; set; }
    public int ReviewOperationCount { get; set; }
    public int BlockedOperationCount { get; set; }
    public long EstimatedBytes { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<AssetRecoveryOperation> Operations { get; set; } = new();

    public static AssetRecoveryExecutionPlan Empty { get; } = new()
    {
        Summary = "RC13.1 Recovery Plan Builder has not been run yet."
    };
}



public sealed class AssetRecoveryConflictReviewItem
{
    public int Order { get; set; }
    public string Status { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = "Info";
    public string MissingAsset { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public bool SourceExists { get; set; }
    public bool TargetExists { get; set; }
    public bool ConflictDetected { get; set; }
    public string Decision { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class AssetRestoreExecutionLogItem
{
    public int Order { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string Operation { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public long Bytes { get; set; }
    public string Message { get; set; } = string.Empty;
}



public sealed class AssetRestoreSessionHistoryItem
{
    public int SessionNumber { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime FinishedAtUtc { get; set; } = DateTime.UtcNow;
    public string SessionType { get; set; } = "Restore";
    public string Status { get; set; } = "NotRun";
    public int RequestedOperationCount { get; set; }
    public int DoneCount { get; set; }
    public int SkippedCount { get; set; }
    public int FailedCount { get; set; }
    public long Bytes { get; set; }
    public string Summary { get; set; } = string.Empty;
}

public sealed class AssetRestoreAuditTrailItem
{
    public int SessionNumber { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public int OperationOrder { get; set; }
    public string Stage { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public long Bytes { get; set; }
    public string Message { get; set; } = string.Empty;
}




public sealed class AssetRestoreRecommendationItem
{
    public int Priority { get; set; }
    public string RecommendationType { get; set; } = "Review";
    public string Urgency { get; set; } = "Normal";
    public string MissingAsset { get; set; } = string.Empty;
    public string BestSource { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public double Score { get; set; }
    public string Confidence { get; set; } = "Low";
    public string OperatorAction { get; set; } = string.Empty;
    public string WhyRecommended { get; set; } = string.Empty;
    public string SafetyNote { get; set; } = string.Empty;
}

public sealed class AssetRestoreRecommendationReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int RecommendationCount { get; set; }
    public int AutoRestoreRecommendedCount { get; set; }
    public int ManualReviewRecommendedCount { get; set; }
    public int BlockedCount { get; set; }
    public double AverageScore { get; set; }
    public string Status { get; set; } = "NotRun";
    public string Summary { get; set; } = "RC13.6 Smart Restore Recommendations have not been built yet.";
    public List<AssetRestoreRecommendationItem> Items { get; set; } = new();

    public static AssetRestoreRecommendationReport Empty { get; } = new();
}



public sealed class GuidedAssetRestoreWizardStep
{
    public int StepNumber { get; set; }
    public string StepName { get; set; } = string.Empty;
    public string Stage { get; set; } = string.Empty;
    public string Status { get; set; } = "NotStarted";
    public int TotalItems { get; set; }
    public int ReadyItems { get; set; }
    public int ReviewItems { get; set; }
    public int BlockedItems { get; set; }
    public string UserAction { get; set; } = string.Empty;
    public string NextButtonHint { get; set; } = string.Empty;
    public string SafetyNote { get; set; } = string.Empty;
}

public sealed class GuidedAssetRestoreWizardReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string CurrentStage { get; set; } = "NotStarted";
    public string OverallStatus { get; set; } = "NotStarted";
    public int StepCount { get; set; }
    public int CompletedStepCount { get; set; }
    public int ReadyStepCount { get; set; }
    public int BlockedStepCount { get; set; }
    public string NextAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "RC13.7 Guided Restore Wizard has not been built yet.";
    public List<GuidedAssetRestoreWizardStep> Steps { get; set; } = new();

    public static GuidedAssetRestoreWizardReport Empty { get; } = new();
}



public sealed class AssetResolverQualityMetric
{
    public int Order { get; set; }
    public string MetricName { get; set; } = string.Empty;
    public string MetricValue { get; set; } = string.Empty;
    public string Status { get; set; } = "Unknown";
    public string RiskLevel { get; set; } = "Info";
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class AssetResolverQualityDashboardReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int OverallQualityScore { get; set; }
    public string OverallStatus { get; set; } = "NotRun";
    public string OneClickReadiness { get; set; } = "NotReady";
    public int MissingAssetCount { get; set; }
    public int CandidateCount { get; set; }
    public int ReadyOperationCount { get; set; }
    public int ReviewOperationCount { get; set; }
    public int BlockedOperationCount { get; set; }
    public int VerifiedCount { get; set; }
    public int VerificationWarningCount { get; set; }
    public int VerificationFailedCount { get; set; }
    public int AutoRecommendationCount { get; set; }
    public int ManualRecommendationCount { get; set; }
    public int BlockedRecommendationCount { get; set; }
    public double AverageCandidateScore { get; set; }
    public string Summary { get; set; } = "RC13.8 Resolver Quality Dashboard has not been built yet.";
    public List<AssetResolverQualityMetric> Metrics { get; set; } = new();

    public static AssetResolverQualityDashboardReport Empty { get; } = new();
}


public sealed class OneClickRestoreReadinessGateCheck
{
    public int Order { get; set; }
    public string GateName { get; set; } = string.Empty;
    public string Status { get; set; } = "Unknown";
    public string Severity { get; set; } = "Info";
    public string Evidence { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}

public sealed class OneClickRestoreReadinessGateReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string GateStatus { get; set; } = "NotRun";
    public bool IsOneClickAllowed { get; set; }
    public int RequiredQualityScore { get; set; } = 85;
    public int CurrentQualityScore { get; set; }
    public int PassedCheckCount { get; set; }
    public int WarningCheckCount { get; set; }
    public int FailedCheckCount { get; set; }
    public string OperatorDecision { get; set; } = "Run resolver first";
    public string Summary { get; set; } = "RC13.9 One-Click Restore Readiness Gate has not been built yet.";
    public List<OneClickRestoreReadinessGateCheck> Checks { get; set; } = new();

    public static OneClickRestoreReadinessGateReport Empty { get; } = new();
}


public sealed class CommercialRestoreCenterDecisionItem
{
    public int Order { get; set; }
    public string Area { get; set; } = string.Empty;
    public string Status { get; set; } = "Unknown";
    public string ScoreOrCount { get; set; } = string.Empty;
    public string Decision { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
}

public sealed class CommercialRestoreCenterReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string CenterStatus { get; set; } = "NotRun";
    public string FinalDecision { get; set; } = "Run resolver first";
    public int CommercialReadinessScore { get; set; }
    public int CriticalBlockerCount { get; set; }
    public int ReviewItemCount { get; set; }
    public int ReadyRestoreCount { get; set; }
    public int VerifiedRestoreCount { get; set; }
    public string PrimaryAction { get; set; } = string.Empty;
    public string Summary { get; set; } = "RC13.10 Commercial Restore Center has not been built yet.";
    public List<CommercialRestoreCenterDecisionItem> Decisions { get; set; } = new();

    public static CommercialRestoreCenterReport Empty { get; } = new();
}

public sealed class AssetRestoreVerificationItem
{
    public int Order { get; set; }
    public string VerificationStatus { get; set; } = "NotChecked";
    public string IntegrityStatus { get; set; } = "Unknown";
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public bool TargetExistsAfterRestore { get; set; }
    public bool SourceStillExists { get; set; }
    public long SourceBytes { get; set; }
    public long TargetBytes { get; set; }
    public bool SizeMatches { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class AssetRestoreVerificationReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int CheckedOperationCount { get; set; }
    public int VerifiedCount { get; set; }
    public int WarningCount { get; set; }
    public int FailedCount { get; set; }
    public long VerifiedBytes { get; set; }
    public string Status { get; set; } = "NotRun";
    public string Summary { get; set; } = "RC13.5 Restore Verification has not been run yet.";
    public List<AssetRestoreVerificationItem> Items { get; set; } = new();

    public static AssetRestoreVerificationReport Empty { get; } = new();
}

public sealed class AssetRestoreExecutionResult
{
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime FinishedAtUtc { get; set; } = DateTime.UtcNow;
    public int RequestedOperationCount { get; set; }
    public int ExecutedOperationCount { get; set; }
    public int SkippedOperationCount { get; set; }
    public int FailedOperationCount { get; set; }
    public int RolledBackOperationCount { get; set; }
    public long CopiedBytes { get; set; }
    public string Status { get; set; } = "NotRun";
    public string Summary { get; set; } = "RC13.2 Restore Execution Engine has not been run yet.";
    public int VerifiedOperationCount { get; set; }
    public int VerificationWarningCount { get; set; }
    public int VerificationFailedCount { get; set; }
    public List<AssetRestoreExecutionLogItem> LogItems { get; set; } = new();

    public static AssetRestoreExecutionResult Empty { get; } = new();
}
