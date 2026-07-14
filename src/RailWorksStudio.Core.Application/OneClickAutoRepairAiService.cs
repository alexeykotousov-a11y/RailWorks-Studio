using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class OneClickAutoRepairAiService
{
    public AutoRepairAiReport BuildPlan(
        string routePath,
        string assetsPath,
        IReadOnlyList<AssetItem> missingAssets,
        IReadOnlyList<AssetRepairItem> repairItems,
        IReadOnlyList<AssetConflictItem> conflicts,
        AssetIntelligenceReport intelligence)
    {
        var report = new AutoRepairAiReport
        {
            RoutePath = routePath,
            AssetsPath = assetsPath,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (string.IsNullOrWhiteSpace(assetsPath) || !Directory.Exists(assetsPath))
        {
            report.Summary = "Select a valid Assets folder before building RC8.2 Auto Repair AI plan.";
            return report;
        }

        AddMissingAssetActions(report, assetsPath, missingAssets);
        AddRepairEngineActions(report, repairItems);
        AddConflictActions(report, conflicts);
        AddBrokenChainActions(report, intelligence.BrokenChains);
        AddPackagePlans(report);
        AddRiskReview(report, intelligence);

        report.Actions = report.Actions
            .GroupBy(x => BuildKey(x.Stage, x.Action, x.Provider, x.Product, x.Blueprint, x.TargetPath), StringComparer.OrdinalIgnoreCase)
            .Select(x => x.OrderByDescending(y => y.Confidence).First())
            .OrderBy(x => x.StageRank)
            .ThenBy(x => x.SafetyRank)
            .ThenByDescending(x => x.Confidence)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.ActionCount = report.Actions.Count;
        report.AutoSafeCount = report.Actions.Count(x => x.CanAutoApply);
        report.BackupRequiredCount = report.Actions.Count(x => x.RequiresBackup);
        report.ManualReviewCount = report.Actions.Count(x => x.Action.Contains("Manual", StringComparison.OrdinalIgnoreCase) || !x.CanAutoApply);
        report.ReinstallPackageCount = report.Actions.Count(x => x.Action.Equals("Reinstall Package", StringComparison.OrdinalIgnoreCase));
        report.RestoreFileCount = report.Actions.Count(x => x.Action.Equals("Restore File", StringComparison.OrdinalIgnoreCase));
        report.VerifyOnlyCount = report.Actions.Count(x => x.Action.Equals("Verify Only", StringComparison.OrdinalIgnoreCase));
        report.ConfidenceScore = CalculateConfidence(report);

        report.Summary = $"RC8.2 Auto Repair AI plan ready • Actions: {report.ActionCount:N0} • Auto-safe: {report.AutoSafeCount:N0} • Backups: {report.BackupRequiredCount:N0} • Manual: {report.ManualReviewCount:N0} • Confidence: {report.ConfidenceScore:N0}/100.";
        return report;
    }

    public void ExportJson(string filePath, AutoRepairAiReport report)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, options), Encoding.UTF8);
    }

    public void ExportCsv(string filePath, AutoRepairAiReport report)
    {
        var lines = new List<string>
        {
            "Stage,Safety,Action,Provider,Product,Blueprint,Type,Confidence,RequiresBackup,CanAutoApply,SourcePath,TargetPath,Reason,Recommendation"
        };

        foreach (var item in report.Actions)
        {
            lines.Add(string.Join(',',
                Escape(item.Stage), Escape(item.Safety), Escape(item.Action), Escape(item.Provider), Escape(item.Product),
                Escape(item.Blueprint), Escape(item.Type), item.Confidence.ToString(), item.RequiresBackup ? "Yes" : "No",
                item.CanAutoApply ? "Yes" : "No", Escape(item.SourcePath), Escape(item.TargetPath), Escape(item.Reason), Escape(item.Recommendation)));
        }

        File.WriteAllLines(filePath, lines, Encoding.UTF8);
    }

    private static void AddMissingAssetActions(AutoRepairAiReport report, string assetsPath, IReadOnlyList<AssetItem> missingAssets)
    {
        foreach (var item in missingAssets)
        {
            var hasPackage = !string.IsNullOrWhiteSpace(item.Provider) && !string.IsNullOrWhiteSpace(item.Product);
            report.Actions.Add(new AutoRepairAiAction
            {
                Stage = hasPackage ? "Install" : "Review",
                StageRank = hasPackage ? 0 : 3,
                Safety = hasPackage ? "Safe" : "Manual",
                SafetyRank = hasPackage ? 0 : 3,
                Action = hasPackage ? "Reinstall Package" : "Manual Review",
                Provider = item.Provider,
                Product = item.Product,
                Blueprint = item.Blueprint,
                Type = item.Type,
                SourcePath = item.SourceFile,
                TargetPath = BuildTargetPath(assetsPath, item.Provider, item.Product, item.Blueprint),
                Confidence = hasPackage ? 88 : 45,
                Reason = "Missing blueprint detected in route or dependency scan.",
                Recommendation = hasPackage
                    ? "Use the verified package/install source for this Provider/Product. Auto Repair AI keeps the action package-level to avoid copying unrelated files blindly."
                    : "Provider/Product is incomplete. Inspect the original route reference before installing assets.",
                RequiresBackup = false,
                CanAutoApply = false
            });
        }
    }

    private static void AddRepairEngineActions(AutoRepairAiReport report, IReadOnlyList<AssetRepairItem> repairItems)
    {
        foreach (var item in repairItems)
        {
            var safe = item.RiskLevel.Equals("Safe", StringComparison.OrdinalIgnoreCase);
            var medium = item.RiskLevel.Equals("Medium", StringComparison.OrdinalIgnoreCase);
            report.Actions.Add(new AutoRepairAiAction
            {
                Stage = item.RepairAction.Equals("Restore File", StringComparison.OrdinalIgnoreCase) ? "Restore" : item.RepairAction.Equals("Reinstall Package", StringComparison.OrdinalIgnoreCase) ? "Install" : "Review",
                StageRank = item.RepairAction.Equals("Reinstall Package", StringComparison.OrdinalIgnoreCase) ? 0 : item.RepairAction.Equals("Restore File", StringComparison.OrdinalIgnoreCase) ? 1 : 3,
                Safety = safe ? "Safe" : medium ? "Backup Required" : "Manual",
                SafetyRank = safe ? 0 : medium ? 1 : 3,
                Action = item.RepairAction,
                Provider = item.Provider,
                Product = item.Product,
                Blueprint = item.Blueprint,
                Type = item.Type,
                SourcePath = item.SourceFile,
                TargetPath = item.TargetPath,
                Confidence = safe ? 90 : medium ? 72 : 45,
                Reason = item.Reason,
                Recommendation = item.Recommendation,
                RequiresBackup = medium || item.RepairAction.Equals("Restore File", StringComparison.OrdinalIgnoreCase),
                CanAutoApply = false
            });
        }
    }

    private static void AddConflictActions(AutoRepairAiReport report, IReadOnlyList<AssetConflictItem> conflicts)
    {
        foreach (var conflict in conflicts)
        {
            var critical = conflict.Severity.Equals("Critical", StringComparison.OrdinalIgnoreCase);
            report.Actions.Add(new AutoRepairAiAction
            {
                Stage = critical ? "Restore" : "Review",
                StageRank = critical ? 1 : 3,
                Safety = critical ? "Backup Required" : "Manual",
                SafetyRank = critical ? 1 : 3,
                Action = critical ? "Restore File" : "Manual Review",
                Provider = conflict.Provider,
                Product = conflict.Product,
                Blueprint = conflict.Blueprint,
                Type = conflict.Type,
                SourcePath = conflict.PrimaryPath,
                TargetPath = conflict.PrimaryPath,
                Confidence = critical ? 76 : 52,
                Reason = conflict.ConflictType,
                Recommendation = critical ? "Back up current file, then restore from clean original package." : "Review duplicate/conflict manually before deleting or replacing anything.",
                RequiresBackup = true,
                CanAutoApply = false
            });
        }
    }

    private static void AddBrokenChainActions(AutoRepairAiReport report, IReadOnlyList<BrokenChainItem> brokenChains)
    {
        foreach (var chain in brokenChains.Take(500))
        {
            var hasPackage = !string.IsNullOrWhiteSpace(chain.MissingProvider) && !string.IsNullOrWhiteSpace(chain.MissingProduct);
            report.Actions.Add(new AutoRepairAiAction
            {
                Stage = hasPackage ? "Install" : "Review",
                StageRank = hasPackage ? 0 : 3,
                Safety = hasPackage ? "Safe" : "Manual",
                SafetyRank = hasPackage ? 0 : 3,
                Action = hasPackage ? "Reinstall Package" : "Manual Review",
                Provider = chain.MissingProvider,
                Product = chain.MissingProduct,
                Blueprint = chain.MissingBlueprint,
                Type = AssetDatabaseIndex.GuessType(chain.MissingBlueprint),
                Confidence = hasPackage ? 82 : 44,
                Reason = "Broken dependency chain: " + chain.Chain,
                Recommendation = "Repair the missing dependency first; it may fix multiple broken blueprints at once.",
                RequiresBackup = false,
                CanAutoApply = false
            });
        }
    }

    private static void AddPackagePlans(AutoRepairAiReport report)
    {
        report.PackagePlans = report.Actions
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider) && !string.IsNullOrWhiteSpace(x.Product))
            .GroupBy(x => x.Provider + "|" + x.Product, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                var missing = g.Count(x => x.Action.Equals("Reinstall Package", StringComparison.OrdinalIgnoreCase));
                var broken = g.Count(x => x.Reason.Contains("Broken dependency", StringComparison.OrdinalIgnoreCase));
                var conflicts = g.Count(x => x.Reason.Contains("conflict", StringComparison.OrdinalIgnoreCase) || x.Reason.Contains("duplicate", StringComparison.OrdinalIgnoreCase));
                return new AutoRepairAiPackagePlan
                {
                    Provider = first.Provider,
                    Product = first.Product,
                    MissingBlueprints = missing,
                    BrokenLinks = broken,
                    ConflictIssues = conflicts,
                    Priority = missing * 10 + broken * 5 + conflicts * 3,
                    Confidence = Math.Clamp((int)Math.Round(g.Average(x => x.Confidence)), 0, 100),
                    Action = conflicts > missing ? "Review Package" : "Reinstall Package",
                    Reason = $"Package-level aggregation from {g.Count():N0} repair signals."
                };
            })
            .OrderByDescending(x => x.Priority)
            .ThenByDescending(x => x.Confidence)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void AddRiskReview(AutoRepairAiReport report, AssetIntelligenceReport intelligence)
    {
        if (report.Actions.Any(x => x.RequiresBackup))
        {
            report.Risks.Add(new AutoRepairAiRiskItem
            {
                Severity = "High",
                SeverityRank = 1,
                Area = "File restore",
                Detail = "Some actions replace or restore existing files.",
                Mitigation = "Create backup before applying restore actions."
            });
        }

        if (intelligence.OrphanAssetCount > 0)
        {
            report.Risks.Add(new AutoRepairAiRiskItem
            {
                Severity = "Warning",
                SeverityRank = 2,
                Area = "Unused assets",
                Detail = $"{intelligence.OrphanAssetCount:N0} orphan candidates were detected.",
                Mitigation = "Do not delete orphan candidates until a full global usage scan is available."
            });
        }

        if (report.Actions.Count == 0)
        {
            report.Risks.Add(new AutoRepairAiRiskItem
            {
                Severity = "Info",
                SeverityRank = 3,
                Area = "Repair state",
                Detail = "No repair actions are currently required from available scan data.",
                Mitigation = "Run Route Scan, Conflict Detector and Asset Intelligence for a deeper result."
            });
        }
    }

    private static int CalculateConfidence(AutoRepairAiReport report)
    {
        if (report.Actions.Count == 0) return 100;
        var average = report.Actions.Average(x => x.Confidence);
        var manualPenalty = Math.Min(30, report.ManualReviewCount * 2);
        var backupPenalty = Math.Min(15, report.BackupRequiredCount);
        return Math.Clamp((int)Math.Round(average - manualPenalty - backupPenalty), 0, 100);
    }

    private static string BuildTargetPath(string assetsPath, string provider, string product, string blueprint)
    {
        if (string.IsNullOrWhiteSpace(assetsPath) || string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(product) || string.IsNullOrWhiteSpace(blueprint))
        {
            return string.Empty;
        }

        return Path.Combine(assetsPath, provider, product, blueprint.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));
    }

    private static string BuildKey(params string[] parts)
    {
        return string.Join("|", parts.Select(x => x ?? string.Empty));
    }

    private static string Escape(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
