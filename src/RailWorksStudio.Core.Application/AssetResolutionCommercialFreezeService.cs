using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.8 Commercial Freeze for the Intelligent Asset Resolution Platform.
/// Aggregates the read-only RC24.1-RC24.7 resolution pipeline into a stable commercial release
/// readiness snapshot. This service does not modify Train Simulator files and uses only classic
/// .NET 8/WPF-compatible DTOs for future UI binding.
/// </summary>
public sealed class AssetResolutionCommercialFreezeService
{
    public AssetResolutionCommercialFreezeSummary Build(
        MissingAssetResolutionSummary? missingResolution,
        ProviderProductMatchingSummary? providerProductMatching,
        BlueprintCandidateSummary? blueprintCandidates,
        RollingStockReplacementSummary? rollingStockReplacement,
        CommercialResolutionWorkspaceSummary? commercialWorkspace,
        OneClickRecoveryPreparationSummary? oneClickPreparation,
        ResolutionValidationSummary? resolutionValidation)
    {
        var summary = new AssetResolutionCommercialFreezeSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = FirstNonEmpty(
                resolutionValidation?.RoutePath,
                oneClickPreparation?.RoutePath,
                commercialWorkspace?.RoutePath,
                rollingStockReplacement?.RoutePath,
                blueprintCandidates?.RoutePath,
                providerProductMatching?.RoutePath,
                missingResolution?.RoutePath),
            MissingAssetCount = MaxValue(
                resolutionValidation?.MissingAssetCount,
                oneClickPreparation?.MissingAssetCount,
                commercialWorkspace?.MissingAssetCount,
                rollingStockReplacement?.MissingAssetCount,
                blueprintCandidates?.MissingAssetCount,
                providerProductMatching?.MissingAssetCount,
                missingResolution?.MissingAssetCount),
            CriticalMissingCount = MaxValue(oneClickPreparation?.CriticalMissingCount, commercialWorkspace?.CriticalMissingCount, missingResolution?.CriticalCount),
            ManualReviewCount = MaxValue(oneClickPreparation?.ManualReviewCount, commercialWorkspace?.ManualReviewCount, missingResolution?.ManualReviewCount),
            BlockedCount = MaxValue(resolutionValidation?.RejectedOperationCount, oneClickPreparation?.BlockedOperationCount, commercialWorkspace?.BlockedCount, missingResolution?.UnresolvedCount),
            UnsafeReplacementCount = MaxValue(resolutionValidation?.UnsafeReplacementCount, oneClickPreparation?.UnsafeReplacementCount, commercialWorkspace?.UnsafeReplacementCount, rollingStockReplacement?.UnsafeReplacementCount),
            AutomaticOperationCount = oneClickPreparation?.AutomaticOperationCount ?? 0,
            SafeOperationCount = oneClickPreparation?.SafeOperationCount ?? 0,
            ValidatedOperationCount = resolutionValidation?.ValidatedOperationCount ?? 0,
            WarningOperationCount = resolutionValidation?.WarningOperationCount ?? 0,
            RejectedOperationCount = resolutionValidation?.RejectedOperationCount ?? 0,
            GraphNodeCount = MaxValue(resolutionValidation?.GraphNodeCount, oneClickPreparation?.GraphNodeCount, commercialWorkspace?.GraphNodeCount, providerProductMatching?.GraphNodeCount, blueprintCandidates?.GraphNodeCount),
            GraphEdgeCount = MaxValue(resolutionValidation?.GraphEdgeCount, oneClickPreparation?.GraphEdgeCount, commercialWorkspace?.GraphEdgeCount, providerProductMatching?.GraphEdgeCount, blueprintCandidates?.GraphEdgeCount)
        };

        AddModule(summary, "RC24.1 Missing Asset Resolution Engine", missingResolution?.ReadinessScore ?? 0, missingResolution?.CommercialStatus, missingResolution?.Summary);
        AddModule(summary, "RC24.2 Provider/Product Matching", providerProductMatching?.ReadinessScore ?? 0, providerProductMatching?.CommercialStatus, providerProductMatching?.Summary);
        AddModule(summary, "RC24.3 Blueprint Candidate Engine", blueprintCandidates?.ReadinessScore ?? 0, blueprintCandidates?.CommercialStatus, blueprintCandidates?.Summary);
        AddModule(summary, "RC24.4 Rolling Stock Replacement Engine", rollingStockReplacement?.ReadinessScore ?? 0, rollingStockReplacement?.CommercialStatus, rollingStockReplacement?.Summary);
        AddModule(summary, "RC24.5 Commercial Resolution Workspace", commercialWorkspace?.ReadinessScore ?? 0, commercialWorkspace?.CommercialStatus, commercialWorkspace?.Summary);
        AddModule(summary, "RC24.6 One Click Recovery Preparation", oneClickPreparation?.RecoveryPreparationScore ?? 0, oneClickPreparation?.RecoveryStatus, oneClickPreparation?.Summary);
        AddModule(summary, "RC24.7 Resolution Validation", resolutionValidation?.ValidationScore ?? 0, resolutionValidation?.CommercialStatus, resolutionValidation?.Summary);

        AddKpis(summary, missingResolution, providerProductMatching, blueprintCandidates, rollingStockReplacement, commercialWorkspace, oneClickPreparation, resolutionValidation);
        AddFreezeGates(summary, missingResolution, providerProductMatching, blueprintCandidates, rollingStockReplacement, commercialWorkspace, oneClickPreparation, resolutionValidation);
        AddHandoffItems(summary, commercialWorkspace, oneClickPreparation, resolutionValidation);
        AddKnownLimitations(summary, missingResolution, rollingStockReplacement, oneClickPreparation, resolutionValidation);

        summary.CommercialFreezeScore = BuildCommercialFreezeScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.PrimaryAction = BuildPrimaryAction(summary);
        summary.ExecutiveSummary = BuildExecutiveSummary(summary);

        return summary;
    }

    private static void AddKpis(
        AssetResolutionCommercialFreezeSummary summary,
        MissingAssetResolutionSummary? missingResolution,
        ProviderProductMatchingSummary? providerProductMatching,
        BlueprintCandidateSummary? blueprintCandidates,
        RollingStockReplacementSummary? rollingStockReplacement,
        CommercialResolutionWorkspaceSummary? commercialWorkspace,
        OneClickRecoveryPreparationSummary? oneClickPreparation,
        ResolutionValidationSummary? resolutionValidation)
    {
        summary.Kpis.Add(new AssetResolutionFreezeKpi
        {
            Title = "Commercial freeze score",
            Value = "Calculated",
            Status = "Pending final gate calculation",
            Detail = "RC24.8 computes the final score after all module and validation gates are assembled."
        });

        summary.Kpis.Add(new AssetResolutionFreezeKpi
        {
            Title = "Missing assets",
            Value = summary.MissingAssetCount.ToString("N0"),
            Status = summary.MissingAssetCount == 0 ? "No missing assets" : "Resolution required",
            Detail = missingResolution?.Summary ?? "Missing asset resolution input was not provided."
        });

        summary.Kpis.Add(new AssetResolutionFreezeKpi
        {
            Title = "Provider/Product matches",
            Value = (providerProductMatching?.StrongMatchCount ?? 0).ToString("N0") + " strong",
            Status = NormalizeStatus(providerProductMatching?.CommercialStatus),
            Detail = providerProductMatching?.Summary ?? "Provider/product matching input was not provided."
        });

        summary.Kpis.Add(new AssetResolutionFreezeKpi
        {
            Title = "Blueprint candidates",
            Value = (blueprintCandidates?.StrongCandidateCount ?? 0).ToString("N0") + " strong",
            Status = NormalizeStatus(blueprintCandidates?.CommercialStatus),
            Detail = blueprintCandidates?.Summary ?? "Blueprint candidate input was not provided."
        });

        summary.Kpis.Add(new AssetResolutionFreezeKpi
        {
            Title = "Rolling stock replacements",
            Value = (rollingStockReplacement?.StrongReplacementCount ?? 0).ToString("N0") + " strong",
            Status = NormalizeStatus(rollingStockReplacement?.CommercialStatus),
            Detail = rollingStockReplacement?.Summary ?? "Rolling stock replacement input was not provided."
        });

        summary.Kpis.Add(new AssetResolutionFreezeKpi
        {
            Title = "One Click preparation",
            Value = (oneClickPreparation?.RecoveryPreparationScore ?? 0).ToString("N0") + "/100",
            Status = NormalizeStatus(oneClickPreparation?.RecoveryStatus),
            Detail = oneClickPreparation?.Summary ?? "One Click preparation input was not provided."
        });

        summary.Kpis.Add(new AssetResolutionFreezeKpi
        {
            Title = "Resolution validation",
            Value = (resolutionValidation?.ValidationScore ?? 0).ToString("N0") + "/100",
            Status = NormalizeStatus(resolutionValidation?.CommercialStatus),
            Detail = resolutionValidation?.Summary ?? "Resolution validation input was not provided."
        });

        if (commercialWorkspace is not null)
        {
            summary.Kpis.Add(new AssetResolutionFreezeKpi
            {
                Title = "Workspace readiness",
                Value = commercialWorkspace.ReadinessScore.ToString("N0") + "/100",
                Status = NormalizeStatus(commercialWorkspace.CommercialStatus),
                Detail = NormalizeText(commercialWorkspace.PrimaryAction)
            });
        }
    }

    private static void AddFreezeGates(
        AssetResolutionCommercialFreezeSummary summary,
        MissingAssetResolutionSummary? missingResolution,
        ProviderProductMatchingSummary? providerProductMatching,
        BlueprintCandidateSummary? blueprintCandidates,
        RollingStockReplacementSummary? rollingStockReplacement,
        CommercialResolutionWorkspaceSummary? commercialWorkspace,
        OneClickRecoveryPreparationSummary? oneClickPreparation,
        ResolutionValidationSummary? resolutionValidation)
    {
        AddGate(summary, "Missing asset resolution present", missingResolution is not null, false,
            missingResolution?.ReadinessScore ?? 0,
            "RC24.1 must be present before RC24 can be frozen.");

        AddGate(summary, "Provider/Product matching present", providerProductMatching is not null, false,
            providerProductMatching?.ReadinessScore ?? 0,
            "RC24.2 must be present before RC24 can be frozen.");

        AddGate(summary, "Blueprint candidate engine present", blueprintCandidates is not null, false,
            blueprintCandidates?.ReadinessScore ?? 0,
            "RC24.3 must be present before RC24 can be frozen.");

        AddGate(summary, "Rolling stock replacement present", rollingStockReplacement is not null, false,
            rollingStockReplacement?.ReadinessScore ?? 0,
            "RC24.4 must be present before RC24 can be frozen.");

        AddGate(summary, "Commercial workspace present", commercialWorkspace is not null, false,
            commercialWorkspace?.ReadinessScore ?? 0,
            "RC24.5 workspace must aggregate all resolution recommendations.");

        AddGate(summary, "One Click preparation present", oneClickPreparation is not null, false,
            oneClickPreparation?.RecoveryPreparationScore ?? 0,
            "RC24.6 must produce a read-only package before RC24.8 freeze.");

        AddGate(summary, "Resolution validation present", resolutionValidation is not null, false,
            resolutionValidation?.ValidationScore ?? 0,
            "RC24.7 must validate the package before commercial freeze.");

        AddGate(summary, "No rejected operations", summary.RejectedOperationCount == 0, summary.RejectedOperationCount <= 3,
            100 - Math.Min(100, summary.RejectedOperationCount * 20),
            "Rejected operations should be removed from the future recovery package.");

        AddGate(summary, "No unsafe replacements", summary.UnsafeReplacementCount == 0, false,
            100 - Math.Min(100, summary.UnsafeReplacementCount * 30),
            "Unsafe rolling stock replacement candidates block unattended recovery.");

        AddGate(summary, "Commercial workspace score", (commercialWorkspace?.ReadinessScore ?? 0) >= 75, (commercialWorkspace?.ReadinessScore ?? 0) >= 60,
            commercialWorkspace?.ReadinessScore ?? 0,
            "Commercial Resolution Workspace should be 75/100 or higher for RC24 freeze.");

        AddGate(summary, "One Click preparation score", (oneClickPreparation?.RecoveryPreparationScore ?? 0) >= 75, (oneClickPreparation?.RecoveryPreparationScore ?? 0) >= 60,
            oneClickPreparation?.RecoveryPreparationScore ?? 0,
            "One Click Recovery Preparation should be 75/100 or higher for RC24 freeze.");

        AddGate(summary, "Validation score", (resolutionValidation?.ValidationScore ?? 0) >= 75, (resolutionValidation?.ValidationScore ?? 0) >= 60,
            resolutionValidation?.ValidationScore ?? 0,
            "Resolution Validation should be 75/100 or higher for RC24 freeze.");
    }

    private static void AddHandoffItems(
        AssetResolutionCommercialFreezeSummary summary,
        CommercialResolutionWorkspaceSummary? commercialWorkspace,
        OneClickRecoveryPreparationSummary? oneClickPreparation,
        ResolutionValidationSummary? resolutionValidation)
    {
        AddHandoff(summary, 1, "RC24 commercial status", "Use this RC24.8 summary as the final Asset Resolution Platform freeze checkpoint.", "Product owner");
        AddHandoff(summary, 2, "Operator queue", commercialWorkspace?.PrimaryAction ?? "Review the commercial workspace once RC24.5 data is available.", "Route repair operator");
        AddHandoff(summary, 3, "One Click dry-run package", oneClickPreparation?.PrimaryAction ?? "Generate RC24.6 package before attempting any dry-run flow.", "Recovery operator");
        AddHandoff(summary, 4, "Validation gate", resolutionValidation?.PrimaryAction ?? "Run RC24.7 validation before enabling future execution.", "Release reviewer");
        AddHandoff(summary, 5, "Future execution boundary", "RC24.8 is still read-only. It prepares commercial readiness; it must not modify route/scenario files.", "Developer");
    }

    private static void AddKnownLimitations(
        AssetResolutionCommercialFreezeSummary summary,
        MissingAssetResolutionSummary? missingResolution,
        RollingStockReplacementSummary? rollingStockReplacement,
        OneClickRecoveryPreparationSummary? oneClickPreparation,
        ResolutionValidationSummary? resolutionValidation)
    {
        if ((missingResolution?.UnresolvedCount ?? 0) > 0)
        {
            summary.KnownLimitations.Add(new AssetResolutionFreezeLimitation
            {
                Severity = "Warning",
                Area = "Missing assets",
                Detail = "There are still unresolved assets: " + missingResolution!.UnresolvedCount.ToString("N0") + ".",
                RequiredAction = "Review unresolved provider/product/blueprint rows manually."
            });
        }

        if ((rollingStockReplacement?.UnsafeReplacementCount ?? 0) > 0)
        {
            summary.KnownLimitations.Add(new AssetResolutionFreezeLimitation
            {
                Severity = "Blocker",
                Area = "Rolling stock",
                Detail = "Unsafe rolling stock replacements found: " + rollingStockReplacement!.UnsafeReplacementCount.ToString("N0") + ".",
                RequiredAction = "Remove unsafe replacements from automatic recovery preparation."
            });
        }

        if ((oneClickPreparation?.BlockedOperationCount ?? 0) > 0)
        {
            summary.KnownLimitations.Add(new AssetResolutionFreezeLimitation
            {
                Severity = "Blocker",
                Area = "One Click package",
                Detail = "Blocked operations found: " + oneClickPreparation!.BlockedOperationCount.ToString("N0") + ".",
                RequiredAction = "Resolve blocked operations before future execution."
            });
        }

        if ((resolutionValidation?.RejectedOperationCount ?? 0) > 0)
        {
            summary.KnownLimitations.Add(new AssetResolutionFreezeLimitation
            {
                Severity = "Blocker",
                Area = "Validation",
                Detail = "Rejected validation operations found: " + resolutionValidation!.RejectedOperationCount.ToString("N0") + ".",
                RequiredAction = "Remove or manually replace rejected candidates."
            });
        }

        if (summary.KnownLimitations.Count == 0)
        {
            summary.KnownLimitations.Add(new AssetResolutionFreezeLimitation
            {
                Severity = "Info",
                Area = "Freeze",
                Detail = "No RC24.8 blocker was detected from the provided summaries.",
                RequiredAction = "Proceed with Visual Studio validation and user acceptance testing."
            });
        }
    }

    private static void AddModule(AssetResolutionCommercialFreezeSummary summary, string name, int score, string? status, string? evidence)
    {
        summary.Modules.Add(new AssetResolutionFreezeModule
        {
            Order = summary.Modules.Count + 1,
            Name = name,
            Score = ClampScore(score),
            Status = NormalizeStatus(status),
            Evidence = NormalizeText(evidence),
            FreezeStatus = score >= 75 ? "Ready" : score >= 55 ? "Review" : "Blocked"
        });
    }

    private static void AddGate(AssetResolutionCommercialFreezeSummary summary, string title, bool passed, bool warning, int score, string detail)
    {
        summary.FreezeGates.Add(new AssetResolutionFreezeGate
        {
            Order = summary.FreezeGates.Count + 1,
            Title = title,
            Status = passed ? "Passed" : warning ? "Warning" : "Blocked",
            Score = ClampScore(score),
            Detail = detail
        });
    }

    private static void AddHandoff(AssetResolutionCommercialFreezeSummary summary, int order, string title, string detail, string owner)
    {
        summary.HandoffItems.Add(new AssetResolutionFreezeHandoffItem
        {
            Order = order,
            Title = title,
            Detail = NormalizeText(detail),
            Owner = owner
        });
    }

    private static int BuildCommercialFreezeScore(AssetResolutionCommercialFreezeSummary summary)
    {
        var score = 100;
        score -= Math.Min(45, summary.FreezeGates.Count(x => x.Status == "Blocked") * 9);
        score -= Math.Min(25, summary.FreezeGates.Count(x => x.Status == "Warning") * 4);
        score -= Math.Min(20, summary.Modules.Count(x => x.FreezeStatus == "Blocked") * 5);
        score -= Math.Min(15, summary.RejectedOperationCount * 3);
        score -= Math.Min(15, summary.UnsafeReplacementCount * 3);
        if (summary.AutomaticOperationCount == 0 && summary.MissingAssetCount > 0) score -= 8;
        return ClampScore(score);
    }

    private static string BuildCommercialStatus(AssetResolutionCommercialFreezeSummary summary)
    {
        if (summary.FreezeGates.Any(x => x.Status == "Blocked") || summary.KnownLimitations.Any(x => x.Severity == "Blocker")) return "Commercial freeze blocked";
        if (summary.CommercialFreezeScore >= 85) return "Commercial freeze ready";
        if (summary.CommercialFreezeScore >= 70) return "Freeze ready with review";
        return "Needs RC24 cleanup";
    }

    private static string BuildPrimaryAction(AssetResolutionCommercialFreezeSummary summary)
    {
        if (summary.CommercialStatus == "Commercial freeze blocked") return "Resolve blocked freeze gates before moving to the next RC stage.";
        if (summary.CommercialStatus == "Freeze ready with review") return "Review warning gates and then proceed to final RC24 acceptance testing.";
        if (summary.CommercialStatus == "Commercial freeze ready") return "Proceed to RC25 AI Learning & Knowledge Platform after Visual Studio validation.";
        return "Improve RC24 resolution readiness and re-run validation."
            ;
    }

    private static string BuildExecutiveSummary(AssetResolutionCommercialFreezeSummary summary)
    {
        return "RC24.8 Asset Resolution Commercial Freeze completed for "
            + summary.MissingAssetCount.ToString("N0")
            + " missing assets, "
            + summary.AutomaticOperationCount.ToString("N0")
            + " automatic operations and "
            + summary.ValidatedOperationCount.ToString("N0")
            + " validated operations. Status: "
            + summary.CommercialStatus
            + ".";
    }

    private static int MaxValue(params int?[] values)
    {
        return values.Where(x => x.HasValue).Select(x => x!.Value).DefaultIfEmpty(0).Max();
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        return string.Empty;
    }

    private static string NormalizeStatus(string? value) => string.IsNullOrWhiteSpace(value) ? "Not prepared" : value.Trim();
    private static string NormalizeText(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    private static int ClampScore(int value) => Math.Max(0, Math.Min(100, value));
}

public sealed class AssetResolutionCommercialFreezeSummary
{
    public static AssetResolutionCommercialFreezeSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for RC24 inputs",
        PrimaryAction = "Run RC24.1-RC24.7 before RC24.8 Commercial Freeze.",
        ExecutiveSummary = "RC24.8 Asset Resolution Commercial Freeze has no input data yet."
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int MissingAssetCount { get; set; }
    public int CriticalMissingCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int BlockedCount { get; set; }
    public int UnsafeReplacementCount { get; set; }
    public int AutomaticOperationCount { get; set; }
    public int SafeOperationCount { get; set; }
    public int ValidatedOperationCount { get; set; }
    public int WarningOperationCount { get; set; }
    public int RejectedOperationCount { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int CommercialFreezeScore { get; set; }
    public string CommercialStatus { get; set; } = string.Empty;
    public string PrimaryAction { get; set; } = string.Empty;
    public string ExecutiveSummary { get; set; } = string.Empty;
    public List<AssetResolutionFreezeKpi> Kpis { get; } = new();
    public List<AssetResolutionFreezeModule> Modules { get; } = new();
    public List<AssetResolutionFreezeGate> FreezeGates { get; } = new();
    public List<AssetResolutionFreezeHandoffItem> HandoffItems { get; } = new();
    public List<AssetResolutionFreezeLimitation> KnownLimitations { get; } = new();
}

public sealed class AssetResolutionFreezeKpi
{
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class AssetResolutionFreezeModule
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Score { get; set; }
    public string Status { get; set; } = string.Empty;
    public string FreezeStatus { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string DisplayTitle => "#" + Order.ToString("N0") + " " + FreezeStatus + " • " + Name + " • " + Score.ToString("N0") + "/100";
}

public sealed class AssetResolutionFreezeGate
{
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Score { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string DisplayTitle => Status + " • " + Title + " • " + Score.ToString("N0") + "/100";
}

public sealed class AssetResolutionFreezeHandoffItem
{
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
}

public sealed class AssetResolutionFreezeLimitation
{
    public string Severity { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}
