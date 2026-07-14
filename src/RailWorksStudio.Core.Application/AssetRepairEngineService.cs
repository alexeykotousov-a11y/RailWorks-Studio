using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetRepairEngineService
{
    public AssetRepairReport Analyze(string routePath, string assetsPath, IReadOnlyList<AssetItem> missingAssets, IReadOnlyList<AssetConflictItem> conflicts)
    {
        var report = new AssetRepairReport
        {
            RoutePath = routePath,
            AssetsPath = assetsPath,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (string.IsNullOrWhiteSpace(assetsPath) || !Directory.Exists(assetsPath))
        {
            report.Summary = "Select a valid Assets folder before running repair analysis.";
            return report;
        }

        AddMissingBlueprintRepairs(report, missingAssets);
        AddConflictRepairs(report, conflicts);
        AddBrokenReferenceRepairs(report, assetsPath);

        foreach (var item in report.Items)
        {
            item.ActionRank = item.RepairAction switch
            {
                "Reinstall Package" => 0,
                "Restore File" => 1,
                "Verify Blueprint" => 2,
                "Manual Review" => 3,
                _ => 4
            };

            item.RiskRank = item.RiskLevel switch
            {
                "Safe" => 0,
                "Medium" => 1,
                "High" => 2,
                _ => 3
            };
        }

        report.Items = report.Items
            .OrderBy(x => x.ActionRank)
            .ThenBy(x => x.RiskRank)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.RepairCount = report.Items.Count;
        report.SafeCount = report.Items.Count(x => x.RiskLevel.Equals("Safe", StringComparison.OrdinalIgnoreCase));
        report.MediumRiskCount = report.Items.Count(x => x.RiskLevel.Equals("Medium", StringComparison.OrdinalIgnoreCase));
        report.HighRiskCount = report.Items.Count(x => x.RiskLevel.Equals("High", StringComparison.OrdinalIgnoreCase));
        report.RestoreFileCount = report.Items.Count(x => x.RepairAction.Equals("Restore File", StringComparison.OrdinalIgnoreCase));
        report.ReinstallPackageCount = report.Items.Count(x => x.RepairAction.Equals("Reinstall Package", StringComparison.OrdinalIgnoreCase));
        report.ManualReviewCount = report.Items.Count(x => x.RepairAction.Equals("Manual Review", StringComparison.OrdinalIgnoreCase));
        report.Summary = $"Repair analysis complete: {report.RepairCount:N0} recommendations | Safe: {report.SafeCount:N0} | Medium: {report.MediumRiskCount:N0} | High: {report.HighRiskCount:N0}.";

        return report;
    }

    public void ExportJson(string filePath, AssetRepairReport report)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, options), Encoding.UTF8);
    }

    public void ExportCsv(string filePath, AssetRepairReport report)
    {
        var lines = new List<string>
        {
            "RiskLevel,RepairAction,Provider,Product,Blueprint,Type,SourceFile,TargetPath,Reason,Recommendation"
        };

        foreach (var item in report.Items)
        {
            lines.Add(string.Join(',',
                Escape(item.RiskLevel),
                Escape(item.RepairAction),
                Escape(item.Provider),
                Escape(item.Product),
                Escape(item.Blueprint),
                Escape(item.Type),
                Escape(item.SourceFile),
                Escape(item.TargetPath),
                Escape(item.Reason),
                Escape(item.Recommendation)));
        }

        File.WriteAllLines(filePath, lines, Encoding.UTF8);
    }

    private static void AddMissingBlueprintRepairs(AssetRepairReport report, IReadOnlyList<AssetItem> missingAssets)
    {
        foreach (var item in missingAssets)
        {
            var action = string.IsNullOrWhiteSpace(item.Provider) || string.IsNullOrWhiteSpace(item.Product)
                ? "Manual Review"
                : "Reinstall Package";

            var risk = action.Equals("Manual Review", StringComparison.OrdinalIgnoreCase) ? "High" : "Safe";
            var packageName = string.IsNullOrWhiteSpace(item.Product) ? item.Provider : item.Provider + " / " + item.Product;

            report.Items.Add(new AssetRepairItem
            {
                RiskLevel = risk,
                RepairAction = action,
                Provider = item.Provider,
                Product = item.Product,
                Blueprint = item.Blueprint,
                Type = item.Type,
                SourceFile = item.SourceFile,
                TargetPath = BuildTargetPath(report.AssetsPath, item),
                Reason = "Blueprint reference is present in the route/dependency graph, but the target asset file was not found in the selected Assets folder.",
                Recommendation = action.Equals("Reinstall Package", StringComparison.OrdinalIgnoreCase)
                    ? $"Install or restore package {packageName}, then run Scan Route again. Do not copy unrelated Provider folders if a smaller verified package is available."
                    : "Provider/Product information is incomplete. Inspect the source route file and confirm the original asset package manually."
            });
        }
    }

    private static void AddConflictRepairs(AssetRepairReport report, IReadOnlyList<AssetConflictItem> conflicts)
    {
        foreach (var conflict in conflicts)
        {
            var isCritical = conflict.Severity.Equals("Critical", StringComparison.OrdinalIgnoreCase);
            report.Items.Add(new AssetRepairItem
            {
                RiskLevel = isCritical ? "Medium" : "High",
                RepairAction = isCritical ? "Restore File" : "Manual Review",
                Provider = conflict.Provider,
                Product = conflict.Product,
                Blueprint = conflict.Blueprint,
                Type = conflict.Type,
                SourceFile = conflict.PrimaryPath,
                TargetPath = conflict.PrimaryPath,
                Reason = conflict.ConflictType,
                Recommendation = isCritical
                    ? "Restore this file from a clean source package or reinstall the affected Product. Keep a backup before replacing files."
                    : "Review this finding before making changes. Duplicate and shared Blueprint names can be normal in Train Simulator assets."
            });
        }
    }

    private static void AddBrokenReferenceRepairs(AssetRepairReport report, string assetsPath)
    {
        var checkedFiles = 0;
        foreach (var file in EnumerateBlueprintFiles(assetsPath))
        {
            if (checkedFiles++ >= 4000)
            {
                break;
            }

            var length = GetLengthSafe(file);
            if (length == 0)
            {
                continue;
            }

            if (length < 64)
            {
                report.Items.Add(new AssetRepairItem
                {
                    RiskLevel = "Medium",
                    RepairAction = "Restore File",
                    Provider = GetPathPart(assetsPath, file, 0),
                    Product = GetPathPart(assetsPath, file, 1),
                    Blueprint = GetBlueprintPath(assetsPath, file),
                    Type = AssetDatabaseIndex.GuessType(GetBlueprintPath(assetsPath, file)),
                    SourceFile = file,
                    TargetPath = file,
                    Reason = "Blueprint file is suspiciously small and may be truncated.",
                    Recommendation = "Restore this Blueprint from the original package, then run conflict detection again."
                });
            }
        }
    }

    private static IEnumerable<string> EnumerateBlueprintFiles(string root)
    {
        return FileSystemSafety.EnumerateFiles(root)
            .Where(file =>
            {
                var extension = Path.GetExtension(file);
                return extension.Equals(".bin", StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(".proxyxml", StringComparison.OrdinalIgnoreCase);
            });
    }

    private static string BuildTargetPath(string assetsPath, AssetItem item)
    {
        if (string.IsNullOrWhiteSpace(assetsPath) || string.IsNullOrWhiteSpace(item.Provider) || string.IsNullOrWhiteSpace(item.Product) || string.IsNullOrWhiteSpace(item.Blueprint))
        {
            return string.Empty;
        }

        var blueprint = item.Blueprint.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        return Path.Combine(assetsPath, item.Provider, item.Product, blueprint);
    }

    private static long GetLengthSafe(string file)
    {
        try { return new FileInfo(file).Length; }
        catch { return 0; }
    }

    private static string GetBlueprintPath(string assetsPath, string file)
    {
        var relative = Path.GetRelativePath(assetsPath, file).Replace('/', '\\');
        var parts = relative.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 2 ? string.Join('\\', parts.Skip(2)) : relative;
    }

    private static string GetPathPart(string assetsPath, string file, int index)
    {
        var relative = Path.GetRelativePath(assetsPath, file).Replace('/', '\\');
        var parts = relative.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > index ? parts[index] : string.Empty;
    }

    private static string Escape(string value)
    {
        value ??= string.Empty;
        return '"' + value.Replace("\"", "\"\"") + '"';
    }
}
