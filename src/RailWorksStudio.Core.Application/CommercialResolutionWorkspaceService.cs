using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.5 Commercial Resolution Workspace for the Intelligent Asset Resolution Platform.
/// Aggregates RC24.1-RC24.4 outputs into a single read-only commercial decision surface.
/// This service does not rescan routes, does not edit route/scenario files and remains WPF/.NET 8 compatible.
/// </summary>
public sealed class CommercialResolutionWorkspaceService
{
    public CommercialResolutionWorkspaceSummary Build(
        MissingAssetResolutionSummary missingResolution,
        ProviderProductMatchingSummary providerProductMatching,
        BlueprintCandidateSummary blueprintCandidates,
        RollingStockReplacementSummary rollingStockReplacements,
        DependencyValidationGateSummary? dependencyValidation = null)
    {
        if (missingResolution is null || missingResolution.Items.Count == 0)
        {
            return CommercialResolutionWorkspaceSummary.Empty;
        }

        var safeProviderMatching = providerProductMatching ?? ProviderProductMatchingSummary.Empty;
        var safeBlueprintCandidates = blueprintCandidates ?? BlueprintCandidateSummary.Empty;
        var safeRollingStock = rollingStockReplacements ?? RollingStockReplacementSummary.Empty;

        var summary = new CommercialResolutionWorkspaceSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = missingResolution.RoutePath,
            MissingAssetCount = missingResolution.MissingAssetCount,
            MissingResolutionReadinessScore = missingResolution.ReadinessScore,
            ProviderProductReadinessScore = safeProviderMatching.ReadinessScore,
            BlueprintCandidateReadinessScore = safeBlueprintCandidates.ReadinessScore,
            RollingStockReadinessScore = safeRollingStock.ReadinessScore,
            ValidationReadinessScore = dependencyValidation?.OverallScore ?? 0,
            CriticalMissingCount = missingResolution.CriticalCount,
            HighMissingCount = missingResolution.HighCount,
            ProviderPackageCount = safeProviderMatching.Matches.Count,
            BlueprintCandidateCount = safeBlueprintCandidates.Items.Count,
            RollingStockReplacementCount = safeRollingStock.Items.Count,
            StrongProviderProductMatchCount = safeProviderMatching.StrongMatchCount,
            StrongBlueprintCandidateCount = safeBlueprintCandidates.StrongCandidateCount,
            StrongRollingStockReplacementCount = safeRollingStock.StrongReplacementCount,
            ManualReviewCount = missingResolution.ManualReviewCount + safeRollingStock.ManualReviewCount,
            BlockedCount = missingResolution.UnresolvedCount + safeProviderMatching.BlockedMatchCount + safeBlueprintCandidates.BlockedCandidateCount + safeRollingStock.BlockedReplacementCount,
            UnsafeReplacementCount = safeRollingStock.UnsafeReplacementCount,
            GraphNodeCount = missingResolution.TotalGraphNodes,
            GraphEdgeCount = missingResolution.TotalGraphEdges
        };

        AddKpis(summary, missingResolution, safeProviderMatching, safeBlueprintCandidates, safeRollingStock, dependencyValidation);
        AddProviderResolutionRows(summary, missingResolution, safeProviderMatching, safeBlueprintCandidates, safeRollingStock);
        AddBlueprintResolutionRows(summary, missingResolution, safeBlueprintCandidates, safeRollingStock);
        AddRollingStockRows(summary, safeRollingStock);
        AddOperatorQueue(summary, missingResolution, safeProviderMatching, safeBlueprintCandidates, safeRollingStock);

        summary.OneClickPreparationScore = BuildOneClickPreparationScore(summary);
        summary.ReadinessScore = BuildReadinessScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.PrimaryAction = BuildPrimaryAction(summary);
        summary.Summary = BuildSummary(summary);

        return summary;
    }

    private static void AddKpis(
        CommercialResolutionWorkspaceSummary summary,
        MissingAssetResolutionSummary missing,
        ProviderProductMatchingSummary provider,
        BlueprintCandidateSummary blueprint,
        RollingStockReplacementSummary rolling,
        DependencyValidationGateSummary? validation)
    {
        summary.Kpis.Add(new CommercialResolutionKpi { Title = "Missing assets", Value = missing.MissingAssetCount.ToString("N0"), Status = missing.MissingAssetCount == 0 ? "Ready" : "Needs resolution", Detail = missing.Summary });
        summary.Kpis.Add(new CommercialResolutionKpi { Title = "Provider/Product", Value = provider.ReadinessScore.ToString("N0") + "/100", Status = provider.CommercialStatus, Detail = provider.Summary });
        summary.Kpis.Add(new CommercialResolutionKpi { Title = "Blueprint candidates", Value = blueprint.ReadinessScore.ToString("N0") + "/100", Status = blueprint.CommercialStatus, Detail = blueprint.Summary });
        summary.Kpis.Add(new CommercialResolutionKpi { Title = "Rolling stock", Value = rolling.ReadinessScore.ToString("N0") + "/100", Status = rolling.CommercialStatus, Detail = rolling.Summary });

        if (validation is not null)
        {
            summary.Kpis.Add(new CommercialResolutionKpi { Title = "Dependency validation", Value = validation.OverallScore.ToString("N0") + "/100", Status = validation.CommercialStatus, Detail = validation.Summary });
        }
    }

    private static void AddProviderResolutionRows(
        CommercialResolutionWorkspaceSummary summary,
        MissingAssetResolutionSummary missing,
        ProviderProductMatchingSummary provider,
        BlueprintCandidateSummary blueprint,
        RollingStockReplacementSummary rolling)
    {
        var packageRows = missing.Packages
            .OrderByDescending(x => x.CriticalCount)
            .ThenByDescending(x => x.MissingCount)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .Take(100)
            .ToList();

        foreach (var package in packageRows)
        {
            var match = provider.Matches.FirstOrDefault(x => SamePackage(x.MissingProvider, x.MissingProduct, package.Provider, package.Product));
            var blueprintItems = blueprint.Items.Where(x => SamePackage(x.MissingProvider, x.MissingProduct, package.Provider, package.Product)).ToList();
            var rollingItems = rolling.Items.Where(x => SamePackage(x.MissingProvider, x.MissingProduct, package.Provider, package.Product)).ToList();

            var row = new CommercialResolutionProviderRow
            {
                MissingProvider = NormalizeText(package.Provider),
                MissingProduct = NormalizeText(package.Product),
                MissingCount = package.MissingCount,
                CriticalCount = package.CriticalCount,
                AutoResolvableCount = package.AutoResolvableCount,
                ManualReviewCount = package.ManualReviewCount,
                SuggestedProvider = NormalizeText(match?.SuggestedProvider),
                SuggestedProduct = NormalizeText(match?.SuggestedProduct),
                ProviderProductMatchLevel = match?.MatchLevel ?? "Blocked",
                ProviderProductMatchScore = Math.Round((double)(match?.MatchScore ?? 0), 1),
                BlueprintStrongCount = blueprintItems.Count(x => x.CandidateLevel == "Strong"),
                BlueprintProbableCount = blueprintItems.Count(x => x.CandidateLevel == "Probable"),
                RollingStockStrongCount = rollingItems.Count(x => x.ReplacementLevel == "Strong"),
                RollingStockManualReviewCount = rollingItems.Count(x => x.SafetyLevel != "Safe"),
                ResolutionStatus = BuildProviderResolutionStatus(package, match, blueprintItems, rollingItems),
                OperatorAction = BuildProviderOperatorAction(package, match, blueprintItems, rollingItems)
            };

            summary.ProviderRows.Add(row);
        }
    }

    private static void AddBlueprintResolutionRows(
        CommercialResolutionWorkspaceSummary summary,
        MissingAssetResolutionSummary missing,
        BlueprintCandidateSummary blueprint,
        RollingStockReplacementSummary rolling)
    {
        foreach (var item in missing.Items
            .OrderByDescending(x => x.Priority == "Critical")
            .ThenByDescending(x => x.Priority == "High")
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .Take(250))
        {
            var candidate = blueprint.Items.FirstOrDefault(x => SameAsset(x.MissingProvider, x.MissingProduct, x.MissingBlueprint, item.Provider, item.Product, item.Blueprint));
            var rollingItem = rolling.Items.FirstOrDefault(x => SameAsset(x.MissingProvider, x.MissingProduct, x.MissingBlueprint, item.Provider, item.Product, item.Blueprint));

            summary.BlueprintRows.Add(new CommercialResolutionBlueprintRow
            {
                MissingAsset = NormalizeText(item.MissingAsset),
                MissingProvider = NormalizeText(item.Provider),
                MissingProduct = NormalizeText(item.Product),
                MissingBlueprint = NormalizeBlueprint(item.Blueprint),
                MissingKind = NormalizeText(item.Kind),
                SourceFile = NormalizeText(item.SourceFile),
                Priority = NormalizeText(item.Priority),
                ResolutionMode = NormalizeText(item.ResolutionMode),
                SuggestedProvider = NormalizeText(candidate?.BestCandidateProvider ?? item.SuggestedProvider),
                SuggestedProduct = NormalizeText(candidate?.BestCandidateProduct ?? item.SuggestedProduct),
                SuggestedBlueprint = NormalizeBlueprint(candidate?.BestCandidateBlueprint ?? item.SuggestedBlueprint),
                SuggestedPath = NormalizeText(candidate?.BestCandidatePath ?? item.SuggestedPath),
                CandidateLevel = candidate?.CandidateLevel ?? item.ResolutionMode,
                CandidateScore = Math.Round((double)(candidate?.BestCandidateScore ?? item.Confidence), 1),
                SafetyLevel = rollingItem?.SafetyLevel ?? candidate?.SafetyLevel ?? "Manual review",
                WorkspaceStatus = BuildBlueprintWorkspaceStatus(item, candidate, rollingItem),
                OperatorAction = BuildBlueprintOperatorAction(item, candidate, rollingItem)
            });
        }
    }

    private static void AddRollingStockRows(CommercialResolutionWorkspaceSummary summary, RollingStockReplacementSummary rolling)
    {
        foreach (var item in rolling.Items
            .OrderByDescending(x => x.Priority == "Critical")
            .ThenByDescending(x => x.BestReplacementScore)
            .ThenBy(x => x.MissingProvider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingProduct, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingBlueprint, StringComparer.OrdinalIgnoreCase)
            .Take(160))
        {
            summary.RollingStockRows.Add(new CommercialResolutionRollingStockRow
            {
                MissingProvider = NormalizeText(item.MissingProvider),
                MissingProduct = NormalizeText(item.MissingProduct),
                MissingBlueprint = NormalizeBlueprint(item.MissingBlueprint),
                MissingKind = NormalizeText(item.MissingKind),
                Priority = NormalizeText(item.Priority),
                BestReplacementProvider = NormalizeText(item.BestReplacementProvider),
                BestReplacementProduct = NormalizeText(item.BestReplacementProduct),
                BestReplacementBlueprint = NormalizeBlueprint(item.BestReplacementBlueprint),
                BestReplacementPath = NormalizeText(item.BestReplacementPath),
                ReplacementLevel = NormalizeText(item.ReplacementLevel),
                SafetyLevel = NormalizeText(item.SafetyLevel),
                ReplacementMode = NormalizeText(item.ReplacementMode),
                ReplacementScore = Math.Round((double)item.BestReplacementScore, 1),
                OperatorAction = NormalizeText(item.OperatorAction)
            });
        }
    }

    private static void AddOperatorQueue(
        CommercialResolutionWorkspaceSummary summary,
        MissingAssetResolutionSummary missing,
        ProviderProductMatchingSummary provider,
        BlueprintCandidateSummary blueprint,
        RollingStockReplacementSummary rolling)
    {
        foreach (var row in summary.ProviderRows.Where(x => x.CriticalCount > 0 || x.ResolutionStatus != "Ready").Take(60))
        {
            summary.OperatorQueue.Add(new CommercialResolutionOperatorQueueItem
            {
                Area = "Provider/Product",
                Severity = row.CriticalCount > 0 ? "Critical" : "High",
                Target = row.MissingPackageName,
                RequiredAction = row.OperatorAction,
                BlockingReason = row.ResolutionStatus
            });
        }

        foreach (var row in summary.BlueprintRows.Where(x => x.Priority == "Critical" || x.WorkspaceStatus == "Blocked" || x.WorkspaceStatus == "Manual review").Take(100))
        {
            summary.OperatorQueue.Add(new CommercialResolutionOperatorQueueItem
            {
                Area = "Blueprint",
                Severity = row.Priority == "Critical" ? "Critical" : "Normal",
                Target = row.MissingAssetDisplay,
                RequiredAction = row.OperatorAction,
                BlockingReason = row.WorkspaceStatus
            });
        }

        foreach (var row in summary.RollingStockRows.Where(x => x.SafetyLevel != "Safe" || x.ReplacementLevel == "Blocked").Take(80))
        {
            summary.OperatorQueue.Add(new CommercialResolutionOperatorQueueItem
            {
                Area = "Rolling stock",
                Severity = row.Priority == "Critical" ? "Critical" : "High",
                Target = row.MissingDisplay,
                RequiredAction = row.OperatorAction,
                BlockingReason = row.SafetyLevel
            });
        }

        foreach (var queueItem in provider.ReviewQueue.Take(40))
        {
            summary.OperatorQueue.Add(new CommercialResolutionOperatorQueueItem
            {
                Area = "Package review",
                Severity = NormalizeText(queueItem.Severity),
                Target = NormalizeText(queueItem.MissingPackage),
                RequiredAction = NormalizeText(queueItem.RequiredCheck),
                BlockingReason = "Provider/Product review"
            });
        }

        summary.OperatorQueue.Sort((left, right) =>
        {
            var severity = SeverityRank(right.Severity).CompareTo(SeverityRank(left.Severity));
            if (severity != 0) return severity;
            return string.Compare(left.Target, right.Target, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static int BuildOneClickPreparationScore(CommercialResolutionWorkspaceSummary summary)
    {
        var weighted = (summary.MissingResolutionReadinessScore * 0.25) +
                       (summary.ProviderProductReadinessScore * 0.20) +
                       (summary.BlueprintCandidateReadinessScore * 0.25) +
                       (summary.RollingStockReadinessScore * 0.20) +
                       ((summary.ValidationReadinessScore > 0 ? summary.ValidationReadinessScore : 60) * 0.10);

        var penalty = Math.Min(35, summary.BlockedCount * 2 + summary.UnsafeReplacementCount * 4 + summary.ManualReviewCount);
        return ClampScore((int)Math.Round((double)weighted) - penalty);
    }

    private static int BuildReadinessScore(CommercialResolutionWorkspaceSummary summary)
    {
        if (summary.MissingAssetCount == 0)
        {
            return 100;
        }

        var resolved = summary.StrongProviderProductMatchCount + summary.StrongBlueprintCandidateCount + summary.StrongRollingStockReplacementCount;
        var denominator = Math.Max(1, summary.MissingAssetCount + summary.ProviderPackageCount + summary.RollingStockReplacementCount);
        var baseScore = (int)Math.Round((double)resolved / denominator * 100.0);
        var workspaceBonus = summary.OneClickPreparationScore / 4;
        var penalty = Math.Min(40, summary.BlockedCount + summary.UnsafeReplacementCount * 3);
        return ClampScore(baseScore + workspaceBonus - penalty);
    }

    private static string BuildCommercialStatus(CommercialResolutionWorkspaceSummary summary)
    {
        if (summary.MissingAssetCount == 0) return "Ready: no missing assets";
        if (summary.UnsafeReplacementCount > 0) return "Blocked: unsafe replacement candidates";
        if (summary.BlockedCount > summary.MissingAssetCount / 2) return "Blocked: missing resolution data";
        if (summary.OneClickPreparationScore >= 80 && summary.ManualReviewCount == 0) return "Ready for One Click preparation";
        if (summary.OneClickPreparationScore >= 65) return "Operator review required";
        return "Commercial resolution in progress";
    }

    private static string BuildPrimaryAction(CommercialResolutionWorkspaceSummary summary)
    {
        if (summary.MissingAssetCount == 0) return "No action required. Keep current route/scenario state.";
        if (summary.UnsafeReplacementCount > 0) return "Review unsafe rolling stock replacements before preparing automated recovery.";
        if (summary.BlockedCount > 0) return "Resolve blocked provider/product or blueprint candidates before One Click preparation.";
        if (summary.ManualReviewCount > 0) return "Complete operator review queue and then run RC24.6 One Click Recovery Preparation.";
        return "Proceed to RC24.6 One Click Recovery Preparation.";
    }

    private static string BuildSummary(CommercialResolutionWorkspaceSummary summary)
    {
        return $"RC24.5 workspace prepared: {summary.MissingAssetCount:N0} missing assets, {summary.ProviderPackageCount:N0} package rows, {summary.BlueprintCandidateCount:N0} blueprint decisions, {summary.RollingStockReplacementCount:N0} rolling stock recommendations, {summary.OneClickPreparationScore:N0}/100 One Click preparation score.";
    }

    private static string BuildProviderResolutionStatus(MissingAssetResolutionPackage package, ProviderProductMatchItem? match, List<BlueprintCandidateItem> blueprints, List<RollingStockReplacementItem> rolling)
    {
        if (package.UnresolvedCount > 0 && match is null) return "Blocked";
        if (match is null || match.MatchLevel == "Blocked") return "Blocked";
        if (rolling.Any(x => x.SafetyLevel == "Unsafe")) return "Unsafe";
        if (blueprints.Any(x => x.SafetyLevel != "Safe") || rolling.Any(x => x.SafetyLevel != "Safe")) return "Manual review";
        if (match.MatchLevel == "Strong" && blueprints.All(x => x.CandidateLevel is "Strong" or "Probable")) return "Ready";
        return "Candidate review";
    }

    private static string BuildProviderOperatorAction(MissingAssetResolutionPackage package, ProviderProductMatchItem? match, List<BlueprintCandidateItem> blueprints, List<RollingStockReplacementItem> rolling)
    {
        if (match is null || match.MatchLevel == "Blocked") return "Select or install provider/product package before blueprint-level recovery.";
        if (rolling.Any(x => x.SafetyLevel == "Unsafe")) return "Block automatic replacement and inspect rolling stock candidates manually.";
        if (blueprints.Any(x => x.SafetyLevel != "Safe")) return "Review blueprint candidate safety before accepting package recommendation.";
        if (package.UnresolvedCount > 0) return "Resolve remaining unresolved blueprint references in this package.";
        return "Package is ready for recovery preparation.";
    }

    private static string BuildBlueprintWorkspaceStatus(MissingAssetResolutionItem item, BlueprintCandidateItem? candidate, RollingStockReplacementItem? rolling)
    {
        if (rolling?.SafetyLevel == "Unsafe") return "Unsafe";
        if (candidate is null && string.IsNullOrWhiteSpace(item.SuggestedBlueprint)) return "Blocked";
        if (rolling is not null && rolling.SafetyLevel != "Safe") return "Manual review";
        if (candidate is not null && candidate.SafetyLevel != "Safe") return "Manual review";
        if (candidate is not null && candidate.CandidateLevel is "Strong" or "Probable") return "Ready";
        if (!string.IsNullOrWhiteSpace(item.SuggestedBlueprint)) return "Candidate review";
        return "Blocked";
    }

    private static string BuildBlueprintOperatorAction(MissingAssetResolutionItem item, BlueprintCandidateItem? candidate, RollingStockReplacementItem? rolling)
    {
        if (rolling?.SafetyLevel == "Unsafe") return "Do not automate this replacement. Validate rolling stock manually.";
        if (rolling is not null && rolling.SafetyLevel != "Safe") return rolling.OperatorAction;
        if (candidate is not null) return candidate.OperatorAction;
        if (!string.IsNullOrWhiteSpace(item.OperatorAction)) return item.OperatorAction;
        return "Review missing blueprint and select a safe candidate.";
    }

    private static bool SamePackage(string leftProvider, string leftProduct, string rightProvider, string rightProduct)
    {
        return string.Equals(NormalizeText(leftProvider), NormalizeText(rightProvider), StringComparison.OrdinalIgnoreCase)
            && string.Equals(NormalizeText(leftProduct), NormalizeText(rightProduct), StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameAsset(string leftProvider, string leftProduct, string leftBlueprint, string rightProvider, string rightProduct, string rightBlueprint)
    {
        return SamePackage(leftProvider, leftProduct, rightProvider, rightProduct)
            && string.Equals(NormalizeBlueprint(leftBlueprint), NormalizeBlueprint(rightBlueprint), StringComparison.OrdinalIgnoreCase);
    }

    private static int SeverityRank(string severity)
    {
        if (string.Equals(severity, "Critical", StringComparison.OrdinalIgnoreCase)) return 4;
        if (string.Equals(severity, "High", StringComparison.OrdinalIgnoreCase)) return 3;
        if (string.Equals(severity, "Normal", StringComparison.OrdinalIgnoreCase)) return 2;
        return 1;
    }

    private static int ClampScore(int value) => Math.Max(0, Math.Min(100, value));
    private static string NormalizeText(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    private static string NormalizeBlueprint(string? value) => NormalizeText(value).Replace('/', '\\');
}

public sealed class CommercialResolutionWorkspaceSummary
{
    public static CommercialResolutionWorkspaceSummary Empty { get; } = new()
    {
        GeneratedAtUtc = DateTime.UtcNow,
        CommercialStatus = "Waiting for missing asset resolution",
        PrimaryAction = "Run RC24.1-RC24.4 before opening the commercial resolution workspace.",
        Summary = "RC24.5 Commercial Resolution Workspace has no input data yet."
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int MissingAssetCount { get; set; }
    public int CriticalMissingCount { get; set; }
    public int HighMissingCount { get; set; }
    public int ProviderPackageCount { get; set; }
    public int BlueprintCandidateCount { get; set; }
    public int RollingStockReplacementCount { get; set; }
    public int StrongProviderProductMatchCount { get; set; }
    public int StrongBlueprintCandidateCount { get; set; }
    public int StrongRollingStockReplacementCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int BlockedCount { get; set; }
    public int UnsafeReplacementCount { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int MissingResolutionReadinessScore { get; set; }
    public int ProviderProductReadinessScore { get; set; }
    public int BlueprintCandidateReadinessScore { get; set; }
    public int RollingStockReadinessScore { get; set; }
    public int ValidationReadinessScore { get; set; }
    public int OneClickPreparationScore { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = "Not prepared";
    public string PrimaryAction { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<CommercialResolutionKpi> Kpis { get; } = new();
    public List<CommercialResolutionProviderRow> ProviderRows { get; } = new();
    public List<CommercialResolutionBlueprintRow> BlueprintRows { get; } = new();
    public List<CommercialResolutionRollingStockRow> RollingStockRows { get; } = new();
    public List<CommercialResolutionOperatorQueueItem> OperatorQueue { get; } = new();
}

public sealed class CommercialResolutionKpi
{
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class CommercialResolutionProviderRow
{
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int CriticalCount { get; set; }
    public int AutoResolvableCount { get; set; }
    public int ManualReviewCount { get; set; }
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string ProviderProductMatchLevel { get; set; } = string.Empty;
    public double ProviderProductMatchScore { get; set; }
    public int BlueprintStrongCount { get; set; }
    public int BlueprintProbableCount { get; set; }
    public int RollingStockStrongCount { get; set; }
    public int RollingStockManualReviewCount { get; set; }
    public string ResolutionStatus { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public string MissingPackageName => string.IsNullOrWhiteSpace(MissingProduct) ? MissingProvider : MissingProvider + " / " + MissingProduct;
    public string SuggestedPackageName => string.IsNullOrWhiteSpace(SuggestedProduct) ? SuggestedProvider : SuggestedProvider + " / " + SuggestedProduct;
}

public sealed class CommercialResolutionBlueprintRow
{
    public string MissingAsset { get; set; } = string.Empty;
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string MissingKind { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string ResolutionMode { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public string SuggestedPath { get; set; } = string.Empty;
    public string CandidateLevel { get; set; } = string.Empty;
    public double CandidateScore { get; set; }
    public string SafetyLevel { get; set; } = string.Empty;
    public string WorkspaceStatus { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public string MissingAssetDisplay => string.IsNullOrWhiteSpace(MissingAsset) ? MissingBlueprint : MissingAsset;
}

public sealed class CommercialResolutionRollingStockRow
{
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string MissingKind { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string BestReplacementProvider { get; set; } = string.Empty;
    public string BestReplacementProduct { get; set; } = string.Empty;
    public string BestReplacementBlueprint { get; set; } = string.Empty;
    public string BestReplacementPath { get; set; } = string.Empty;
    public string ReplacementLevel { get; set; } = string.Empty;
    public string SafetyLevel { get; set; } = string.Empty;
    public string ReplacementMode { get; set; } = string.Empty;
    public double ReplacementScore { get; set; }
    public string OperatorAction { get; set; } = string.Empty;
    public string MissingDisplay => string.IsNullOrWhiteSpace(MissingBlueprint) ? MissingProvider + " / " + MissingProduct : MissingBlueprint;
}

public sealed class CommercialResolutionOperatorQueueItem
{
    public string Area { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
    public string BlockingReason { get; set; } = string.Empty;
}
