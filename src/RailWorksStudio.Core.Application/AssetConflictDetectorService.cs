using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetConflictDetectorService
{
    public AssetConflictReport Analyze(string assetsPath)
    {
        var report = new AssetConflictReport
        {
            AssetsPath = assetsPath,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (string.IsNullOrWhiteSpace(assetsPath) || !Directory.Exists(assetsPath))
        {
            report.Summary = "Select a valid Assets folder before running conflict detection.";
            return report;
        }

        var records = EnumerateAssetFiles(assetsPath).ToList();
        report.ScannedFiles = records.Count;

        AddSuspiciousFiles(report, records);
        AddSameIdentityConflicts(report, records);
        AddSameBlueprintNameConflicts(report, records);
        AddDuplicateContentConflicts(report, records);
        AddProviderProductConflicts(report, records);

        foreach (var item in report.Items)
        {
            item.SeverityRank = item.Severity switch
            {
                "Critical" => 0,
                "Warning" => 1,
                "Info" => 2,
                _ => 3
            };
        }

        report.Items = report.Items
            .OrderBy(x => x.SeverityRank)
            .ThenBy(x => x.ConflictType, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.ConflictCount = report.Items.Count;
        report.CriticalCount = report.Items.Count(x => x.Severity.Equals("Critical", StringComparison.OrdinalIgnoreCase));
        report.WarningCount = report.Items.Count(x => x.Severity.Equals("Warning", StringComparison.OrdinalIgnoreCase));
        report.InfoCount = report.Items.Count(x => x.Severity.Equals("Info", StringComparison.OrdinalIgnoreCase));
        report.Summary = $"Conflict scan complete: {report.ConflictCount:N0} findings | Critical: {report.CriticalCount:N0} | Warnings: {report.WarningCount:N0} | Files scanned: {report.ScannedFiles:N0}.";

        return report;
    }

    public void ExportJson(string filePath, AssetConflictReport report)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, options), Encoding.UTF8);
    }

    public void ExportCsv(string filePath, AssetConflictReport report)
    {
        var lines = new List<string>
        {
            "Severity,ConflictType,Provider,Product,Blueprint,Type,FileCount,SizeBytes,PrimaryPath,RelatedPaths,Recommendation"
        };

        foreach (var item in report.Items)
        {
            lines.Add(string.Join(',',
                Escape(item.Severity),
                Escape(item.ConflictType),
                Escape(item.Provider),
                Escape(item.Product),
                Escape(item.Blueprint),
                Escape(item.Type),
                item.FileCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                item.SizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Escape(item.PrimaryPath),
                Escape(item.RelatedPaths),
                Escape(item.Recommendation)));
        }

        File.WriteAllLines(filePath, lines, Encoding.UTF8);
    }

    private static void AddSuspiciousFiles(AssetConflictReport report, IReadOnlyList<AssetFileRecord> records)
    {
        foreach (var record in records)
        {
            if (record.Length == 0)
            {
                report.Items.Add(CreateItem(
                    "Critical",
                    "Empty Blueprint File",
                    record,
                    1,
                    record.Length,
                    record.FullPath,
                    "File is empty. Reinstall or restore this asset from a clean package."));
            }
            else if (record.Length < 64)
            {
                report.Items.Add(CreateItem(
                    "Warning",
                    "Suspiciously Small Blueprint File",
                    record,
                    1,
                    record.Length,
                    record.FullPath,
                    "File is unusually small for a Blueprint. Verify that it is not truncated."));
            }

            if (record.Extension.Equals(".xml", StringComparison.OrdinalIgnoreCase) && !LooksLikeXml(record.FullPath))
            {
                report.Items.Add(CreateItem(
                    "Warning",
                    "Invalid XML Candidate",
                    record,
                    1,
                    record.Length,
                    record.FullPath,
                    "XML file could not be read as a normal XML document. Verify package integrity."));
            }
        }
    }

    private static void AddSameIdentityConflicts(AssetConflictReport report, IReadOnlyList<AssetFileRecord> records)
    {
        var groups = records
            .GroupBy(x => x.IdentityWithoutExtension, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(x => x.Extension).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .ToList();

        foreach (var group in groups)
        {
            var first = group.OrderBy(x => x.Extension, StringComparer.OrdinalIgnoreCase).First();
            var paths = string.Join(" | ", group.Select(x => x.RelativePath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            report.Items.Add(CreateItem(
                "Warning",
                "Multiple Definitions Same Blueprint",
                first,
                group.Count(),
                group.Sum(x => x.Length),
                paths,
                "Same Blueprint identity exists with multiple extensions. Keep the intended Train Simulator source file and remove outdated copies only after backup."));
        }
    }

    private static void AddSameBlueprintNameConflicts(AssetConflictReport report, IReadOnlyList<AssetFileRecord> records)
    {
        var groups = records
            .GroupBy(x => x.FileNameWithoutExtension, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(x => x.ProviderProduct).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1 && g.Count() > 1)
            .Where(g => g.Count() <= 50)
            .ToList();

        foreach (var group in groups.Take(250))
        {
            var first = group.First();
            var providers = string.Join(" | ", group.Select(x => x.ProviderProduct).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            report.Items.Add(CreateItem(
                "Info",
                "Same Blueprint Name Across Products",
                first,
                group.Count(),
                group.Sum(x => x.Length),
                providers,
                "Same Blueprint file name appears in several products. This is often normal, but check it when a route resolves to the wrong Provider/Product."));
        }
    }

    private static void AddDuplicateContentConflicts(AssetConflictReport report, IReadOnlyList<AssetFileRecord> records)
    {
        var candidates = records
            .Where(x => x.Length > 0)
            .GroupBy(x => x.Length)
            .Where(g => g.Count() > 1)
            .SelectMany(g => g)
            .ToList();

        foreach (var record in candidates)
        {
            record.ContentHash = ComputeHashSafe(record.FullPath);
        }

        var groups = candidates
            .Where(x => !string.IsNullOrWhiteSpace(x.ContentHash))
            .GroupBy(x => x.ContentHash, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1 && g.Select(x => x.ProviderProduct).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .Take(250)
            .ToList();

        foreach (var group in groups)
        {
            var first = group.First();
            var paths = string.Join(" | ", group.Select(x => x.RelativePath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            report.Items.Add(CreateItem(
                "Info",
                "Duplicate Blueprint Content",
                first,
                group.Count(),
                group.Sum(x => x.Length),
                paths,
                "Identical Blueprint content exists in multiple locations. This can be normal shared content or an unnecessary duplicate."));
        }
    }

    private static void AddProviderProductConflicts(AssetConflictReport report, IReadOnlyList<AssetFileRecord> records)
    {
        var productNames = records
            .GroupBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .Where(g => !string.IsNullOrWhiteSpace(g.Key))
            .Where(g => g.Select(x => x.Provider).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .Take(250);

        foreach (var group in productNames)
        {
            var first = group.First();
            var providers = string.Join(" | ", group.Select(x => x.Provider).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            report.Items.Add(CreateItem(
                "Info",
                "Same Product Name Across Providers",
                first,
                group.Count(),
                group.Sum(x => x.Length),
                providers,
                "Product folder name is used by more than one Provider. Verify Provider/Product pairs carefully when installing assets."));
        }
    }

    private static AssetConflictItem CreateItem(string severity, string conflictType, AssetFileRecord record, int fileCount, long sizeBytes, string relatedPaths, string recommendation)
    {
        return new AssetConflictItem
        {
            Severity = severity,
            ConflictType = conflictType,
            Provider = record.Provider,
            Product = record.Product,
            Blueprint = record.Blueprint,
            Type = AssetDatabaseIndex.GuessType(record.Blueprint),
            FileCount = fileCount,
            SizeBytes = sizeBytes,
            PrimaryPath = record.FullPath,
            RelatedPaths = relatedPaths,
            Recommendation = recommendation
        };
    }

    private static IEnumerable<AssetFileRecord> EnumerateAssetFiles(string assetsPath)
    {
        foreach (var file in EnumerateFilesSafe(assetsPath))
        {
            var extension = Path.GetExtension(file);
            if (!IsBlueprintFile(extension))
            {
                continue;
            }

            var relativePath = Path.GetRelativePath(assetsPath, file).Replace('/', '\\');
            var parts = relativePath.Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
            {
                continue;
            }

            var blueprint = string.Join('\\', parts.Skip(2));
            var blueprintWithoutExtension = Path.ChangeExtension(blueprint, null) ?? blueprint;
            yield return new AssetFileRecord
            {
                FullPath = file,
                RelativePath = relativePath,
                Provider = parts[0],
                Product = parts[1],
                Blueprint = blueprint,
                BlueprintWithoutExtension = blueprintWithoutExtension,
                Extension = extension,
                Length = GetLengthSafe(file),
                FileNameWithoutExtension = Path.GetFileNameWithoutExtension(file)
            };
        }
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root)
    {
        return FileSystemSafety.EnumerateFiles(root);
    }

    private static bool IsBlueprintFile(string extension)
    {
        return extension.Equals(".bin", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".proxyxml", StringComparison.OrdinalIgnoreCase);
    }

    private static long GetLengthSafe(string file)
    {
        try { return new FileInfo(file).Length; }
        catch { return 0; }
    }

    private static bool LooksLikeXml(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            Span<byte> buffer = stackalloc byte[256];
            var read = stream.Read(buffer);
            var sample = Encoding.UTF8.GetString(buffer[..read]).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            return sample.StartsWith("<", StringComparison.Ordinal) || sample.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static string ComputeHashSafe(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            var hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string Escape(string value)
    {
        value ??= string.Empty;
        return '"' + value.Replace("\"", "\"\"") + '"';
    }

    private sealed class AssetFileRecord
    {
        public string FullPath { get; set; } = string.Empty;
        public string RelativePath { get; set; } = string.Empty;
        public string Provider { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
        public string Blueprint { get; set; } = string.Empty;
        public string BlueprintWithoutExtension { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public long Length { get; set; }
        public string FileNameWithoutExtension { get; set; } = string.Empty;
        public string ContentHash { get; set; } = string.Empty;
        public string ProviderProduct => Provider + " / " + Product;
        public string IdentityWithoutExtension => Provider + "|" + Product + "|" + BlueprintWithoutExtension;
    }
}
