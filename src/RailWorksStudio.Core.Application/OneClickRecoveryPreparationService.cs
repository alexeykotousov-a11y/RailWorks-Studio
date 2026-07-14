using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.6 One Click Recovery Preparation for the Intelligent Asset Resolution Platform.
/// Converts the RC24.5 Commercial Resolution Workspace into a read-only execution preparation plan.
/// This layer does not edit routes, scenarios or assets. It only prepares safe batches for a future
/// One Click Recovery execution engine and remains compatible with classic WPF/.NET 8.
/// </summary>
public sealed class OneClickRecoveryPreparationService
{
    public OneClickRecoveryPreparationSummary Build(
        CommercialResolutionWorkspaceSummary workspace,
        DependencyValidationGateSummary? dependencyValidation = null)
    {
        if (workspace is null || workspace == CommercialResolutionWorkspaceSummary.Empty)
        {
            return OneClickRecoveryPreparationSummary.Empty;
        }

        var summary = new OneClickRecoveryPreparationSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = NormalizeText(workspace.RoutePath),
            MissingAssetCount = workspace.MissingAssetCount,
            CriticalMissingCount = workspace.CriticalMissingCount,
            HighMissingCount = workspace.HighMissingCount,
            ProviderPackageCount = workspace.ProviderPackageCount,
            BlueprintCandidateCount = workspace.BlueprintCandidateCount,
            RollingStockReplacementCount = workspace.RollingStockReplacementCount,
            ManualReviewCount = workspace.ManualReviewCount,
            BlockedCount = workspace.BlockedCount,
            UnsafeReplacementCount = workspace.UnsafeReplacementCount,
            CommercialWorkspaceScore = workspace.ReadinessScore,
            WorkspaceOneClickScore = workspace.OneClickPreparationScore,
            ValidationScore = dependencyValidation?.OverallScore ?? workspace.ValidationReadinessScore,
            GraphNodeCount = workspace.GraphNodeCount,
            GraphEdgeCount = workspace.GraphEdgeCount
        };

        AddKpis(summary, workspace, dependencyValidation);
        AddPackageBatches(summary, workspace);
        AddBlueprintOperations(summary, workspace);
        AddRollingStockOperations(summary, workspace);
        AddPreflightChecks(summary, workspace, dependencyValidation);
        AddExecutionPhases(summary);

        summary.AutomaticOperationCount = summary.BlueprintOperations.Count(x => x.ExecutionMode == "Automatic")
            + summary.RollingStockOperations.Count(x => x.ExecutionMode == "Automatic");
        summary.ManualOperationCount = summary.BlueprintOperations.Count(x => x.ExecutionMode == "Manual review")
            + summary.RollingStockOperations.Count(x => x.ExecutionMode == "Manual review");
        summary.BlockedOperationCount = summary.BlueprintOperations.Count(x => x.ExecutionMode == "Blocked")
            + summary.RollingStockOperations.Count(x => x.ExecutionMode == "Blocked");
        summary.SafeOperationCount = summary.BlueprintOperations.Count(x => x.SafetyStatus == "Safe")
            + summary.RollingStockOperations.Count(x => x.SafetyStatus == "Safe");
        summary.RecoveryPreparationScore = BuildPreparationScore(summary);
        summary.RecoveryStatus = BuildRecoveryStatus(summary);
        summary.PrimaryAction = BuildPrimaryAction(summary);
        summary.Summary = BuildSummary(summary);

        return summary;
    }

    private static void AddKpis(
        OneClickRecoveryPreparationSummary summary,
        CommercialResolutionWorkspaceSummary workspace,
        DependencyValidationGateSummary? validation)
    {
        summary.Kpis.Add(new OneClickRecoveryPreparationKpi
        {
            Title = "Commercial workspace",
            Value = workspace.ReadinessScore.ToString("N0") + "/100",
            Status = NormalizeText(workspace.CommercialStatus),
            Detail = NormalizeText(workspace.Summary)
        });

        summary.Kpis.Add(new OneClickRecoveryPreparationKpi
        {
            Title = "One Click readiness",
            Value = workspace.OneClickPreparationScore.ToString("N0") + "/100",
            Status = workspace.OneClickPreparationScore >= 80 ? "Prepared" : workspace.OneClickPreparationScore >= 55 ? "Needs review" : "Blocked",
            Detail = NormalizeText(workspace.PrimaryAction)
        });

        summary.Kpis.Add(new OneClickRecoveryPreparationKpi
        {
            Title = "Blocked items",
            Value = workspace.BlockedCount.ToString("N0"),
            Status = workspace.BlockedCount == 0 ? "Clear" : "Attention required",
            Detail = workspace.BlockedCount == 0 ? "No blocked RC24.5 resolution rows." : "Blocked rows must be resolved before unattended recovery."
        });

        if (validation is not null)
        {
            summary.Kpis.Add(new OneClickRecoveryPreparationKpi
            {
                Title = "Dependency validation",
                Value = validation.OverallScore.ToString("N0") + "/100",
                Status = NormalizeText(validation.CommercialStatus),
                Detail = NormalizeText(validation.Summary)
            });
        }
    }

    private static void AddPackageBatches(OneClickRecoveryPreparationSummary summary, CommercialResolutionWorkspaceSummary workspace)
    {
        foreach (var row in workspace.ProviderRows
            .OrderByDescending(x => x.CriticalCount)
            .ThenByDescending(x => x.MissingCount)
            .ThenBy(x => x.MissingProvider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingProduct, StringComparer.OrdinalIgnoreCase)
            .Take(120))
        {
            var executionMode = BuildPackageExecutionMode(row);
            summary.PackageBatches.Add(new OneClickRecoveryPackageBatch
            {
                MissingProvider = NormalizeText(row.MissingProvider),
                MissingProduct = NormalizeText(row.MissingProduct),
                SuggestedProvider = NormalizeText(row.SuggestedProvider),
                SuggestedProduct = NormalizeText(row.SuggestedProduct),
                MissingCount = row.MissingCount,
                CriticalCount = row.CriticalCount,
                AutoResolvableCount = row.AutoResolvableCount,
                ManualReviewCount = row.ManualReviewCount,
                ProviderProductMatchLevel = NormalizeText(row.ProviderProductMatchLevel),
                ProviderProductMatchScore = row.ProviderProductMatchScore,
                ExecutionMode = executionMode,
                SafetyStatus = BuildPackageSafetyStatus(row),
                BatchStatus = BuildPackageBatchStatus(row, executionMode),
                OperatorAction = BuildPackageOperatorAction(row, executionMode)
            });
        }
    }

    private static void AddBlueprintOperations(OneClickRecoveryPreparationSummary summary, CommercialResolutionWorkspaceSummary workspace)
    {
        var order = 1;
        foreach (var row in workspace.BlueprintRows
            .OrderByDescending(x => x.Priority == "Critical")
            .ThenByDescending(x => x.Priority == "High")
            .ThenByDescending(x => x.CandidateScore)
            .ThenBy(x => x.MissingProvider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingProduct, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingBlueprint, StringComparer.OrdinalIgnoreCase)
            .Take(300))
        {
            var executionMode = BuildBlueprintExecutionMode(row);
            summary.BlueprintOperations.Add(new OneClickRecoveryOperation
            {
                Order = order++,
                OperationKind = "BlueprintCandidate",
                MissingProvider = NormalizeText(row.MissingProvider),
                MissingProduct = NormalizeText(row.MissingProduct),
                MissingBlueprint = NormalizeBlueprint(row.MissingBlueprint),
                SuggestedProvider = NormalizeText(row.SuggestedProvider),
                SuggestedProduct = NormalizeText(row.SuggestedProduct),
                SuggestedBlueprint = NormalizeBlueprint(row.SuggestedBlueprint),
                SourceFile = NormalizeText(row.SourceFile),
                Priority = NormalizeText(row.Priority),
                MatchLevel = NormalizeText(row.CandidateLevel),
                MatchScore = row.CandidateScore,
                ExecutionMode = executionMode,
                SafetyStatus = BuildBlueprintSafetyStatus(row),
                DryRunAction = BuildBlueprintDryRunAction(row, executionMode),
                RollbackHint = BuildRollbackHint(row.SourceFile),
                OperatorAction = BuildBlueprintOperatorAction(row, executionMode)
            });
        }
    }

    private static void AddRollingStockOperations(OneClickRecoveryPreparationSummary summary, CommercialResolutionWorkspaceSummary workspace)
    {
        var order = summary.BlueprintOperations.Count + 1;
        foreach (var row in workspace.RollingStockRows
            .OrderByDescending(x => x.Priority == "Critical")
            .ThenByDescending(x => x.Priority == "High")
            .ThenByDescending(x => x.ReplacementScore)
            .ThenBy(x => x.MissingProvider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingProduct, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingBlueprint, StringComparer.OrdinalIgnoreCase)
            .Take(250))
        {
            var executionMode = BuildRollingStockExecutionMode(row);
            summary.RollingStockOperations.Add(new OneClickRecoveryOperation
            {
                Order = order++,
                OperationKind = "RollingStockReplacement",
                MissingProvider = NormalizeText(row.MissingProvider),
                MissingProduct = NormalizeText(row.MissingProduct),
                MissingBlueprint = NormalizeBlueprint(row.MissingBlueprint),
                SuggestedProvider = NormalizeText(row.BestReplacementProvider),
                SuggestedProduct = NormalizeText(row.BestReplacementProduct),
                SuggestedBlueprint = NormalizeBlueprint(row.BestReplacementBlueprint),
                SuggestedPath = NormalizeText(row.BestReplacementPath),
                Priority = NormalizeText(row.Priority),
                MatchLevel = NormalizeText(row.ReplacementLevel),
                MatchScore = row.ReplacementScore,
                ExecutionMode = executionMode,
                SafetyStatus = BuildRollingStockSafetyStatus(row),
                DryRunAction = BuildRollingStockDryRunAction(row, executionMode),
                RollbackHint = "Create scenario backup before applying rolling stock replacement.",
                OperatorAction = BuildRollingStockOperatorAction(row, executionMode)
            });
        }
    }

    private static void AddPreflightChecks(
        OneClickRecoveryPreparationSummary summary,
        CommercialResolutionWorkspaceSummary workspace,
        DependencyValidationGateSummary? validation)
    {
        summary.PreflightChecks.Add(new OneClickRecoveryPreflightCheck
        {
            Title = "Resolution workspace is available",
            Status = workspace.MissingAssetCount > 0 ? "Passed" : "Warning",
            Detail = workspace.MissingAssetCount > 0 ? "RC24.5 workspace contains missing asset rows." : "No missing asset rows were supplied."
        });

        summary.PreflightChecks.Add(new OneClickRecoveryPreflightCheck
        {
            Title = "Blocked rows are cleared",
            Status = workspace.BlockedCount == 0 ? "Passed" : "Failed",
            Detail = workspace.BlockedCount == 0 ? "No blocked rows detected." : workspace.BlockedCount.ToString("N0") + " blocked rows require manual resolution."
        });

        summary.PreflightChecks.Add(new OneClickRecoveryPreflightCheck
        {
            Title = "Unsafe replacements are cleared",
            Status = workspace.UnsafeReplacementCount == 0 ? "Passed" : "Failed",
            Detail = workspace.UnsafeReplacementCount == 0 ? "No unsafe rolling stock replacements detected." : workspace.UnsafeReplacementCount.ToString("N0") + " unsafe replacements must be excluded."
        });

        summary.PreflightChecks.Add(new OneClickRecoveryPreflightCheck
        {
            Title = "Manual review queue is acceptable",
            Status = workspace.ManualReviewCount <= Math.Max(3, workspace.MissingAssetCount / 10) ? "Passed" : "Warning",
            Detail = workspace.ManualReviewCount.ToString("N0") + " manual review rows."
        });

        if (validation is not null)
        {
            summary.PreflightChecks.Add(new OneClickRecoveryPreflightCheck
            {
                Title = "Dependency validation score",
                Status = validation.OverallScore >= 70 ? "Passed" : validation.OverallScore >= 50 ? "Warning" : "Failed",
                Detail = NormalizeText(validation.Summary)
            });
        }
    }

    private static void AddExecutionPhases(OneClickRecoveryPreparationSummary summary)
    {
        var phaseOrder = 1;
        summary.ExecutionPhases.Add(new OneClickRecoveryExecutionPhase
        {
            Order = phaseOrder++,
            Title = "Preflight and backup",
            OperationCount = summary.PreflightChecks.Count,
            Status = summary.PreflightChecks.Any(x => x.Status == "Failed") ? "Blocked" : "Ready",
            Detail = "Validate RC24.5 workspace, create backups and prepare a dry-run report."
        });

        summary.ExecutionPhases.Add(new OneClickRecoveryExecutionPhase
        {
            Order = phaseOrder++,
            Title = "Provider/Product package preparation",
            OperationCount = summary.PackageBatches.Count,
            Status = summary.PackageBatches.Any(x => x.ExecutionMode == "Blocked") ? "Needs review" : "Ready",
            Detail = "Group missing assets by package and confirm suggested provider/product mapping."
        });

        summary.ExecutionPhases.Add(new OneClickRecoveryExecutionPhase
        {
            Order = phaseOrder++,
            Title = "Blueprint candidate preparation",
            OperationCount = summary.BlueprintOperations.Count,
            Status = summary.BlueprintOperations.Any(x => x.ExecutionMode == "Blocked") ? "Needs review" : "Ready",
            Detail = "Prepare blueprint-level candidate substitutions for future execution."
        });

        summary.ExecutionPhases.Add(new OneClickRecoveryExecutionPhase
        {
            Order = phaseOrder++,
            Title = "Rolling stock replacement preparation",
            OperationCount = summary.RollingStockOperations.Count,
            Status = summary.RollingStockOperations.Any(x => x.ExecutionMode == "Blocked" || x.SafetyStatus == "Unsafe") ? "Needs review" : "Ready",
            Detail = "Prepare safe rolling stock replacement candidates."
        });

        summary.ExecutionPhases.Add(new OneClickRecoveryExecutionPhase
        {
            Order = phaseOrder,
            Title = "Final dry-run package",
            OperationCount = summary.BlueprintOperations.Count + summary.RollingStockOperations.Count,
            Status = "Prepared",
            Detail = "Generate a future execution package without writing files in RC24.6."
        });
    }

    private static string BuildPackageExecutionMode(CommercialResolutionProviderRow row)
    {
        if (string.Equals(row.ProviderProductMatchLevel, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (row.ProviderProductMatchScore >= 82 && row.ManualReviewCount == 0) return "Automatic";
        return "Manual review";
    }

    private static string BuildPackageSafetyStatus(CommercialResolutionProviderRow row)
    {
        if (string.Equals(row.ProviderProductMatchLevel, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (row.ProviderProductMatchScore >= 82 && row.RollingStockManualReviewCount == 0) return "Safe";
        return "Manual review";
    }

    private static string BuildPackageBatchStatus(CommercialResolutionProviderRow row, string executionMode)
    {
        if (executionMode == "Blocked") return "Cannot prepare package until provider/product match exists.";
        if (executionMode == "Automatic") return "Package is prepared for future One Click execution.";
        return "Package is prepared but requires operator confirmation.";
    }

    private static string BuildPackageOperatorAction(CommercialResolutionProviderRow row, string executionMode)
    {
        if (executionMode == "Blocked") return "Resolve provider/product mapping for " + row.MissingPackageName + ".";
        if (executionMode == "Automatic") return "Keep package in automatic dry-run plan.";
        return "Review suggested package " + row.SuggestedPackageName + " before execution.";
    }

    private static string BuildBlueprintExecutionMode(CommercialResolutionBlueprintRow row)
    {
        if (string.Equals(row.CandidateLevel, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(row.SafetyLevel, "Unsafe", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(row.CandidateLevel, "Strong", StringComparison.OrdinalIgnoreCase) && row.CandidateScore >= 82) return "Automatic";
        return "Manual review";
    }

    private static string BuildBlueprintSafetyStatus(CommercialResolutionBlueprintRow row)
    {
        if (string.Equals(row.SafetyLevel, "Unsafe", StringComparison.OrdinalIgnoreCase)) return "Unsafe";
        if (string.Equals(row.CandidateLevel, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(row.SafetyLevel, "Safe", StringComparison.OrdinalIgnoreCase) || row.CandidateScore >= 82) return "Safe";
        return "Manual review";
    }

    private static string BuildBlueprintDryRunAction(CommercialResolutionBlueprintRow row, string executionMode)
    {
        if (executionMode == "Blocked") return "Skip blueprint row in future automatic execution.";
        return "Dry-run blueprint candidate: " + NormalizeBlueprint(row.MissingBlueprint) + " -> " + NormalizeBlueprint(row.SuggestedBlueprint) + ".";
    }

    private static string BuildBlueprintOperatorAction(CommercialResolutionBlueprintRow row, string executionMode)
    {
        if (executionMode == "Automatic") return "Prepared for automatic dry-run.";
        if (executionMode == "Blocked") return NormalizeText(row.OperatorAction);
        return "Confirm candidate score " + row.CandidateScore.ToString("N1") + " before allowing execution.";
    }

    private static string BuildRollingStockExecutionMode(CommercialResolutionRollingStockRow row)
    {
        if (string.Equals(row.SafetyLevel, "Unsafe", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(row.ReplacementLevel, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(row.ReplacementLevel, "Strong", StringComparison.OrdinalIgnoreCase)
            && string.Equals(row.SafetyLevel, "Safe", StringComparison.OrdinalIgnoreCase)
            && row.ReplacementScore >= 84)
        {
            return "Automatic";
        }

        return "Manual review";
    }

    private static string BuildRollingStockSafetyStatus(CommercialResolutionRollingStockRow row)
    {
        if (string.Equals(row.SafetyLevel, "Unsafe", StringComparison.OrdinalIgnoreCase)) return "Unsafe";
        if (string.Equals(row.ReplacementLevel, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        if (string.Equals(row.SafetyLevel, "Safe", StringComparison.OrdinalIgnoreCase) && row.ReplacementScore >= 80) return "Safe";
        return "Manual review";
    }

    private static string BuildRollingStockDryRunAction(CommercialResolutionRollingStockRow row, string executionMode)
    {
        if (executionMode == "Blocked") return "Skip rolling stock row in future automatic execution.";
        return "Dry-run rolling stock replacement: " + NormalizeBlueprint(row.MissingBlueprint) + " -> " + NormalizeBlueprint(row.BestReplacementBlueprint) + ".";
    }

    private static string BuildRollingStockOperatorAction(CommercialResolutionRollingStockRow row, string executionMode)
    {
        if (executionMode == "Automatic") return "Prepared for automatic dry-run.";
        if (executionMode == "Blocked") return NormalizeText(row.OperatorAction);
        return "Review replacement score " + row.ReplacementScore.ToString("N1") + " and safety status " + NormalizeText(row.SafetyLevel) + ".";
    }

    private static string BuildRollbackHint(string sourceFile)
    {
        var normalized = NormalizeText(sourceFile);
        return string.IsNullOrWhiteSpace(normalized)
            ? "Create route/scenario backup before applying this operation."
            : "Backup source file before future execution: " + normalized;
    }

    private static int BuildPreparationScore(OneClickRecoveryPreparationSummary summary)
    {
        var score = 100;
        score -= Math.Min(45, summary.BlockedOperationCount * 5);
        score -= Math.Min(25, summary.UnsafeReplacementCount * 8);
        score -= Math.Min(20, summary.ManualOperationCount * 2);
        score -= Math.Max(0, 75 - summary.CommercialWorkspaceScore) / 3;
        if (summary.ValidationScore > 0) score -= Math.Max(0, 70 - summary.ValidationScore) / 2;
        if (summary.AutomaticOperationCount == 0 && summary.MissingAssetCount > 0) score -= 15;
        return ClampScore(score);
    }

    private static string BuildRecoveryStatus(OneClickRecoveryPreparationSummary summary)
    {
        if (summary.BlockedOperationCount > 0 || summary.UnsafeReplacementCount > 0) return "Blocked for One Click";
        if (summary.RecoveryPreparationScore >= 85) return "Ready for dry-run package";
        if (summary.RecoveryPreparationScore >= 65) return "Prepared with manual review";
        return "Needs resolution work";
    }

    private static string BuildPrimaryAction(OneClickRecoveryPreparationSummary summary)
    {
        if (summary.UnsafeReplacementCount > 0) return "Exclude or replace unsafe rolling stock candidates before future execution.";
        if (summary.BlockedOperationCount > 0) return "Resolve blocked operations before One Click Recovery can be enabled.";
        if (summary.ManualOperationCount > 0) return "Review manual operations and approve only safe replacements.";
        return "Proceed to a read-only dry-run package for the future execution layer.";
    }

    private static string BuildSummary(OneClickRecoveryPreparationSummary summary)
    {
        return "RC24.6 prepared " + summary.AutomaticOperationCount.ToString("N0")
            + " automatic operations, " + summary.ManualOperationCount.ToString("N0")
            + " manual-review operations and " + summary.BlockedOperationCount.ToString("N0")
            + " blocked operations. Status: " + summary.RecoveryStatus + ".";
    }

    private static int ClampScore(int value) => Math.Max(0, Math.Min(100, value));
    private static string NormalizeText(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    private static string NormalizeBlueprint(string? value) => NormalizeText(value).Replace('/', '\\');
}

public sealed class OneClickRecoveryPreparationSummary
{
    public static OneClickRecoveryPreparationSummary Empty { get; } = new()
    {
        GeneratedAtUtc = DateTime.UtcNow,
        RecoveryStatus = "Waiting for commercial resolution workspace",
        PrimaryAction = "Run RC24.5 before preparing One Click Recovery.",
        Summary = "RC24.6 One Click Recovery Preparation has no input data yet."
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int MissingAssetCount { get; set; }
    public int CriticalMissingCount { get; set; }
    public int HighMissingCount { get; set; }
    public int ProviderPackageCount { get; set; }
    public int BlueprintCandidateCount { get; set; }
    public int RollingStockReplacementCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int BlockedCount { get; set; }
    public int UnsafeReplacementCount { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int CommercialWorkspaceScore { get; set; }
    public int WorkspaceOneClickScore { get; set; }
    public int ValidationScore { get; set; }
    public int AutomaticOperationCount { get; set; }
    public int ManualOperationCount { get; set; }
    public int BlockedOperationCount { get; set; }
    public int SafeOperationCount { get; set; }
    public int RecoveryPreparationScore { get; set; }
    public string RecoveryStatus { get; set; } = string.Empty;
    public string PrimaryAction { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<OneClickRecoveryPreparationKpi> Kpis { get; } = new();
    public List<OneClickRecoveryPackageBatch> PackageBatches { get; } = new();
    public List<OneClickRecoveryOperation> BlueprintOperations { get; } = new();
    public List<OneClickRecoveryOperation> RollingStockOperations { get; } = new();
    public List<OneClickRecoveryPreflightCheck> PreflightChecks { get; } = new();
    public List<OneClickRecoveryExecutionPhase> ExecutionPhases { get; } = new();
}

public sealed class OneClickRecoveryPreparationKpi
{
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class OneClickRecoveryPackageBatch
{
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int CriticalCount { get; set; }
    public int AutoResolvableCount { get; set; }
    public int ManualReviewCount { get; set; }
    public string ProviderProductMatchLevel { get; set; } = string.Empty;
    public double ProviderProductMatchScore { get; set; }
    public string ExecutionMode { get; set; } = string.Empty;
    public string SafetyStatus { get; set; } = string.Empty;
    public string BatchStatus { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public string MissingPackageName => string.IsNullOrWhiteSpace(MissingProduct) ? MissingProvider : MissingProvider + " / " + MissingProduct;
    public string SuggestedPackageName => string.IsNullOrWhiteSpace(SuggestedProduct) ? SuggestedProvider : SuggestedProvider + " / " + SuggestedProduct;
}

public sealed class OneClickRecoveryOperation
{
    public int Order { get; set; }
    public string OperationKind { get; set; } = string.Empty;
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public string SuggestedPath { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string MatchLevel { get; set; } = string.Empty;
    public double MatchScore { get; set; }
    public string ExecutionMode { get; set; } = string.Empty;
    public string SafetyStatus { get; set; } = string.Empty;
    public string DryRunAction { get; set; } = string.Empty;
    public string RollbackHint { get; set; } = string.Empty;
    public string OperatorAction { get; set; } = string.Empty;
    public string MissingDisplay => string.IsNullOrWhiteSpace(MissingBlueprint) ? MissingProvider + " / " + MissingProduct : MissingBlueprint;
    public string SuggestedDisplay => string.IsNullOrWhiteSpace(SuggestedBlueprint) ? SuggestedProvider + " / " + SuggestedProduct : SuggestedBlueprint;
}

public sealed class OneClickRecoveryPreflightCheck
{
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class OneClickRecoveryExecutionPhase
{
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
    public int OperationCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}
