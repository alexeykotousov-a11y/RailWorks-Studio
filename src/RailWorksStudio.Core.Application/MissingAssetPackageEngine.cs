using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class MissingAssetPackageEngine
{
    public void CreatePackage(string zipFilePath, MissingAssetPackageData data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zipFilePath);
        ArgumentNullException.ThrowIfNull(data);

        var directory = Path.GetDirectoryName(zipFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempRoot = Path.Combine(Path.GetTempPath(), "RailWorksAssetInspectorPro", "MissingAssetPackage_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            WriteReadme(Path.Combine(tempRoot, "README.txt"), data);
            WriteMissingAssetsCsv(Path.Combine(tempRoot, "MissingAssets.csv"), data.MissingAssets);
            WriteFixSuggestionsCsv(Path.Combine(tempRoot, "FixSuggestions.csv"), data.FixSuggestions);
            WriteProviderProductSummary(Path.Combine(tempRoot, "ProviderProductSummary.csv"), data.MissingAssets);
            WriteManifest(Path.Combine(tempRoot, "PackageManifest.txt"), data);
            WriteInstallPlan(Path.Combine(tempRoot, "InstallPlan.txt"), data);
            ExportInstallPlanJson(Path.Combine(tempRoot, "InstallPlan.json"), data);

            if (File.Exists(zipFilePath))
            {
                File.Delete(zipFilePath);
            }

            ZipFile.CreateFromDirectory(tempRoot, zipFilePath, CompressionLevel.Optimal, includeBaseDirectory: false);
        }
        finally
        {
            TryDeleteDirectory(tempRoot);
        }
    }

    private static void WriteReadme(string path, MissingAssetPackageData data)
    {
        var builder = new StringBuilder();
        builder.AppendLine("RailWorks Asset Inspector Pro - Missing Asset Package");
        builder.AppendLine("====================================================");
        builder.AppendLine();
        builder.AppendLine("This package does not contain copyrighted assets.");
        builder.AppendLine("It contains a clean manifest of the missing Blueprint references found in the selected route.");
        builder.AppendLine();
        builder.AppendLine("How to use:");
        builder.AppendLine("1. Open MissingAssets.csv to see the exact missing Provider/Product/Blueprint references.");
        builder.AppendLine("2. Open ProviderProductSummary.csv to understand which add-ons are likely required.");
        builder.AppendLine("3. Open FixSuggestions.csv to review possible local substitutes found in your Assets index.");
        builder.AppendLine("4. Install the required add-ons manually or use this manifest in the next installer stage.");
        builder.AppendLine();
        builder.AppendLine("Route: " + data.RoutePath);
        builder.AppendLine("Assets: " + data.AssetsPath);
        builder.AppendLine("Created UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        builder.AppendLine("Missing assets: " + data.MissingAssets.Count.ToString(CultureInfo.InvariantCulture));
        builder.AppendLine("Fix suggestions: " + data.FixSuggestions.Count.ToString(CultureInfo.InvariantCulture));
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void WriteMissingAssetsCsv(string path, IReadOnlyList<AssetItem> items)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Provider,Product,Blueprint,Type,Source File,Status");
        foreach (var item in items.OrderBy(x => x.Provider).ThenBy(x => x.Product).ThenBy(x => x.Blueprint))
        {
            builder.AppendLine(string.Join(',', Csv(item.Provider), Csv(item.Product), Csv(item.Blueprint), Csv(item.Type), Csv(item.SourceFile), Csv(item.Status)));
        }
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void WriteFixSuggestionsCsv(string path, IReadOnlyList<AssetFixSuggestion> fixes)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Missing Asset,Suggested Asset,Confidence %,Type,Provider,Product,Blueprint,Path,Reason");
        foreach (var fix in fixes.OrderByDescending(x => x.Confidence).ThenBy(x => x.MissingAsset))
        {
            builder.AppendLine(string.Join(',',
                Csv(fix.MissingAsset),
                Csv(fix.SuggestedAsset),
                fix.Confidence.ToString("0.#", CultureInfo.InvariantCulture),
                Csv(fix.Type),
                Csv(fix.Provider),
                Csv(fix.Product),
                Csv(fix.Blueprint),
                Csv(fix.Path),
                Csv(fix.Reason)));
        }
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void WriteProviderProductSummary(string path, IReadOnlyList<AssetItem> items)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Provider,Product,Missing Count,Types");
        var groups = items
            .GroupBy(x => new ProviderProductKey(x.Provider, x.Product))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Key.Product, StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            var types = string.Join("; ", group.Select(x => x.Type).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            builder.AppendLine(string.Join(',', Csv(group.Key.Provider), Csv(group.Key.Product), group.Count().ToString(CultureInfo.InvariantCulture), Csv(types)));
        }
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void WriteManifest(string path, MissingAssetPackageData data)
    {
        var builder = new StringBuilder();
        builder.AppendLine("PackageType=MissingAssetManifest");
        builder.AppendLine("Application=RailWorks Asset Inspector Pro");
        builder.AppendLine("Version=RC7.2");
        builder.AppendLine("CreatedUtc=" + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        builder.AppendLine("RoutePath=" + data.RoutePath);
        builder.AppendLine("AssetsPath=" + data.AssetsPath);
        builder.AppendLine("IndexedBlueprints=" + data.IndexSummary.IndexedBlueprints.ToString(CultureInfo.InvariantCulture));
        builder.AppendLine("MissingAssetCount=" + data.MissingAssets.Count.ToString(CultureInfo.InvariantCulture));
        builder.AppendLine("FixSuggestionCount=" + data.FixSuggestions.Count.ToString(CultureInfo.InvariantCulture));
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void WriteInstallPlan(string path, MissingAssetPackageData data)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Smart Install Plan");
        builder.AppendLine("==================");
        builder.AppendLine();
        builder.AppendLine("Priority order:");
        foreach (var item in data.InstallPlanItems.OrderBy(x => x.SortOrder).ThenByDescending(x => x.MissingBlueprints))
        {
            builder.AppendLine("- [" + item.Priority + "] " + item.Provider + " / " + item.Product + " - missing " + item.MissingBlueprints.ToString(CultureInfo.InvariantCulture) + ", installed " + item.InstalledBlueprints.ToString(CultureInfo.InvariantCulture) + ", coverage " + item.CoveragePercent.ToString("0.#", CultureInfo.InvariantCulture) + "%");
            builder.AppendLine("  " + item.Recommendation);
        }
        builder.AppendLine();
        builder.AppendLine("Note: RC7.2 creates a planning manifest only. Automatic extraction/copying of real asset files belongs to the Smart Installer stage.");
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public void ExportInstallPlanJson(string path, MissingAssetPackageData data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(data);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var payload = new
        {
            Application = "RailWorks Asset Inspector Pro",
            Version = "RC7.2",
            CreatedUtc = DateTime.UtcNow,
            data.RoutePath,
            data.AssetsPath,
            IndexedBlueprints = data.IndexSummary.IndexedBlueprints,
            PackagesRequired = data.InstallPlanItems.Count,
            Critical = data.InstallPlanItems.Count(x => x.Priority.Equals("Critical", StringComparison.OrdinalIgnoreCase)),
            Required = data.InstallPlanItems.Count(x => x.Priority.Equals("Required", StringComparison.OrdinalIgnoreCase)),
            Recommended = data.InstallPlanItems.Count(x => x.Priority.Equals("Recommended", StringComparison.OrdinalIgnoreCase)),
            Optional = data.InstallPlanItems.Count(x => x.Priority.Equals("Optional", StringComparison.OrdinalIgnoreCase)),
            Packages = data.InstallPlanItems.OrderBy(x => x.SortOrder).ThenByDescending(x => x.MissingBlueprints).Select(x => new
            {
                x.Priority,
                x.Provider,
                x.Product,
                x.MissingBlueprints,
                x.InstalledBlueprints,
                x.CoveragePercent,
                x.Types,
                x.SourceFiles,
                x.Recommendation
            })
        };

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, options), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private readonly record struct ProviderProductKey(string Provider, string Product);

    private static string Csv(string value)
    {
        value ??= string.Empty;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Temporary files can be cleaned up by the OS if deletion is blocked.
        }
    }
}

public sealed class MissingAssetPackageData
{
    public string RoutePath { get; init; } = string.Empty;
    public string AssetsPath { get; init; } = string.Empty;
    public AssetIndexSummary IndexSummary { get; init; } = AssetIndexSummary.Empty;
    public IReadOnlyList<AssetItem> MissingAssets { get; init; } = Array.Empty<AssetItem>();
    public IReadOnlyList<AssetFixSuggestion> FixSuggestions { get; init; } = Array.Empty<AssetFixSuggestion>();
    public IReadOnlyList<InstallPlanItem> InstallPlanItems { get; init; } = Array.Empty<InstallPlanItem>();
}
