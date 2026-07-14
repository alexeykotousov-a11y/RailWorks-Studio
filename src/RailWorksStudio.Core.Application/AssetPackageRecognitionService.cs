using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetPackageRecognitionService
{
    private static readonly string[] BlueprintExtensions = [".bin", ".xml", ".proxyxml"];

    public PackageRecognitionResult Recognize(string packagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);

        if (Directory.Exists(packagePath))
        {
            return RecognizeFolder(packagePath);
        }

        if (File.Exists(packagePath) && Path.GetExtension(packagePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return RecognizeZip(packagePath);
        }

        throw new InvalidOperationException("Select an existing package folder or ZIP archive.");
    }

    public void ExportJson(string filePath, PackageRecognitionResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(result);
        EnsureDirectory(filePath);

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(filePath, JsonSerializer.Serialize(result, options), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public void ExportCsv(string filePath, PackageRecognitionResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(result);
        EnsureDirectory(filePath);

        var builder = new StringBuilder();
        builder.AppendLine("Provider,Product,Blueprints,Files,Size MB,Types,Sample Blueprint,Completeness,Package Type");
        foreach (var product in result.Products.OrderByDescending(x => x.BlueprintCount).ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase))
        {
            builder.AppendLine(string.Join(',',
                Csv(product.Provider),
                Csv(product.Product),
                product.BlueprintCount.ToString(CultureInfo.InvariantCulture),
                product.FileCount.ToString(CultureInfo.InvariantCulture),
                product.SizeMegabytes.ToString("0.00", CultureInfo.InvariantCulture),
                Csv(product.Types),
                Csv(product.SampleBlueprint),
                product.CompletenessScore.ToString("0.#", CultureInfo.InvariantCulture),
                Csv(product.PackageType)));
        }

        File.WriteAllText(filePath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static PackageRecognitionResult RecognizeFolder(string folderPath)
    {
        var normalizedRoot = NormalizePath(folderPath);
        var candidates = new List<PackageFileCandidate>();

        foreach (var file in EnumerateFilesSafe(normalizedRoot))
        {
            var relative = Path.GetRelativePath(normalizedRoot, file).Replace('/', '\\');
            var length = GetLengthSafe(file);
            var candidate = CreateCandidate(relative, normalizedRoot, isBlueprint: IsBlueprintFile(file), length);
            if (candidate is not null)
            {
                candidates.Add(candidate);
            }
        }

        return BuildResult(normalizedRoot, "Folder", candidates);
    }

    private static PackageRecognitionResult RecognizeZip(string zipPath)
    {
        var candidates = new List<PackageFileCandidate>();
        using var archive = ZipFile.OpenRead(zipPath);

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Name))
            {
                continue;
            }

            var relative = entry.FullName.Replace('/', '\\');
            var candidate = CreateCandidate(relative, zipPath, isBlueprint: IsBlueprintFile(relative), entry.Length);
            if (candidate is not null)
            {
                candidates.Add(candidate);
            }
        }

        return BuildResult(NormalizePath(zipPath), "ZIP", candidates);
    }

    private static PackageRecognitionResult BuildResult(string packagePath, string sourceType, IReadOnlyList<PackageFileCandidate> candidates)
    {
        var blueprintCandidates = candidates.Where(x => x.IsBlueprint).ToList();
        var productGroups = blueprintCandidates
            .GroupBy(x => new ProviderProductKey(x.Provider, x.Product))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Key.Product, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var products = new List<RecognizedPackageProduct>();
        foreach (var group in productGroups)
        {
            var relatedFiles = candidates.Where(x => x.Provider.Equals(group.Key.Provider, StringComparison.OrdinalIgnoreCase)
                && x.Product.Equals(group.Key.Product, StringComparison.OrdinalIgnoreCase)).ToList();
            var types = group.Select(x => AssetDatabaseIndex.GuessType(x.Blueprint)).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var blueprintCount = group.Select(x => x.Blueprint).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var fileCount = relatedFiles.Count;
            var size = relatedFiles.Sum(x => x.Length);
            var product = new RecognizedPackageProduct
            {
                Provider = group.Key.Provider,
                Product = group.Key.Product,
                BlueprintCount = blueprintCount,
                FileCount = fileCount,
                TotalBytes = size,
                Types = string.Join("; ", types),
                SampleBlueprint = group.Select(x => x.Blueprint).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).FirstOrDefault() ?? string.Empty,
                PackageType = GuessPackageType(types, blueprintCount),
                CompletenessScore = CalculateCompletenessScore(blueprintCount, fileCount, types.Count)
            };
            products.Add(product);
        }

        var main = products.OrderByDescending(x => x.BlueprintCount).FirstOrDefault();
        var totalBytes = candidates.Sum(x => x.Length);
        var result = new PackageRecognitionResult
        {
            PackagePath = packagePath,
            SourceType = sourceType,
            RecognizedAtUtc = DateTime.UtcNow,
            Provider = main?.Provider ?? string.Empty,
            Product = main?.Product ?? string.Empty,
            ProductCount = products.Count,
            BlueprintCount = products.Sum(x => x.BlueprintCount),
            FileCount = candidates.Count,
            TotalBytes = totalBytes,
            PackageType = main?.PackageType ?? "Unknown",
            Confidence = CalculateConfidence(products, candidates.Count),
            Products = products
        };

        result.Summary = BuildSummary(result);
        return result;
    }

    private static PackageFileCandidate? CreateCandidate(string relativePath, string selectedRoot, bool isBlueprint, long length)
    {
        var parts = relativePath.Split('\\', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        var assetsIndex = Array.FindIndex(parts, x => x.Equals("Assets", StringComparison.OrdinalIgnoreCase));
        if (assetsIndex >= 0 && parts.Length - assetsIndex >= 4)
        {
            return new PackageFileCandidate(parts[assetsIndex + 1], parts[assetsIndex + 2], string.Join('\\', parts.Skip(assetsIndex + 3)), length, isBlueprint);
        }

        if (parts.Length >= 3 && LooksLikeProviderProductBlueprint(parts[0], parts[1], string.Join('\\', parts.Skip(2))))
        {
            return new PackageFileCandidate(parts[0], parts[1], string.Join('\\', parts.Skip(2)), length, isBlueprint);
        }

        if (parts.Length >= 2)
        {
            var rootName = Path.GetFileName(selectedRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var parentName = Directory.Exists(selectedRoot) ? new DirectoryInfo(selectedRoot).Parent?.Name ?? string.Empty : string.Empty;

            if (!string.IsNullOrWhiteSpace(parentName) && IsLikelyProductRoot(parts))
            {
                return new PackageFileCandidate(parentName, rootName, string.Join('\\', parts), length, isBlueprint);
            }

            if (!string.IsNullOrWhiteSpace(rootName) && IsLikelyProviderRoot(parts))
            {
                return new PackageFileCandidate(rootName, parts[0], string.Join('\\', parts.Skip(1)), length, isBlueprint);
            }
        }

        return null;
    }

    private static bool LooksLikeProviderProductBlueprint(string provider, string product, string blueprint)
    {
        return LooksSafeSegment(provider) && LooksSafeSegment(product) && !string.IsNullOrWhiteSpace(blueprint);
    }

    private static bool IsLikelyProductRoot(IReadOnlyList<string> parts)
    {
        var joined = string.Join('\\', parts).ToLowerInvariant();
        return joined.Contains("scenery")
            || joined.Contains("railvehicles")
            || joined.Contains("railnetwork")
            || joined.Contains("audio")
            || joined.Contains("environment")
            || joined.Contains("particles")
            || joined.Contains("weather")
            || joined.Contains("textures");
    }

    private static bool IsLikelyProviderRoot(IReadOnlyList<string> parts)
    {
        return parts.Count >= 2 && !IsLikelyProductRoot(parts);
    }

    private static string GuessPackageType(IReadOnlyCollection<string> types, int blueprintCount)
    {
        if (types.Contains("Rolling Stock", StringComparer.OrdinalIgnoreCase)) return "Rolling Stock Add-on";
        if (types.Contains("Track", StringComparer.OrdinalIgnoreCase) || types.Contains("Signal", StringComparer.OrdinalIgnoreCase)) return "Infrastructure Pack";
        if (types.Contains("Scenery", StringComparer.OrdinalIgnoreCase) && blueprintCount > 50) return "Scenery Asset Pack";
        if (types.Contains("Audio", StringComparer.OrdinalIgnoreCase) || types.Contains("Audio Proxy", StringComparer.OrdinalIgnoreCase)) return "Audio Pack";
        if (types.Contains("Weather", StringComparer.OrdinalIgnoreCase) || types.Contains("Environment", StringComparer.OrdinalIgnoreCase)) return "Environment Pack";
        if (blueprintCount > 250) return "Large Asset Library";
        if (blueprintCount > 0) return "Blueprint Package";
        return "Unknown";
    }

    private static double CalculateCompletenessScore(int blueprintCount, int fileCount, int typeCount)
    {
        if (blueprintCount <= 0)
        {
            return 0;
        }

        var fileRatio = Math.Min(1.0, fileCount / Math.Max(1.0, blueprintCount * 1.8));
        var typeBonus = Math.Min(0.2, typeCount * 0.03);
        var volumeBonus = Math.Min(0.2, blueprintCount / 500.0);
        return Math.Round((0.6 + fileRatio * 0.2 + typeBonus + volumeBonus) * 100.0, 1);
    }

    private static double CalculateConfidence(IReadOnlyList<RecognizedPackageProduct> products, int fileCount)
    {
        if (products.Count == 0 || fileCount == 0)
        {
            return 0;
        }

        var main = products.Max(x => x.BlueprintCount);
        var total = products.Sum(x => x.BlueprintCount);
        var dominance = total == 0 ? 0 : main / (double)total;
        var baseScore = Math.Min(90, 35 + products.Count * 5 + Math.Log10(Math.Max(10, total)) * 15);
        return Math.Round(Math.Min(99, baseScore + dominance * 15), 1);
    }

    private static string BuildSummary(PackageRecognitionResult result)
    {
        if (result.Products.Count == 0)
        {
            return "No RailWorks Blueprint files were recognized. Select an Assets provider/product folder or ZIP archive.";
        }

        return $"Recognized {result.ProductCount:N0} product(s), {result.BlueprintCount:N0} blueprint(s), {result.FileCount:N0} file(s). Main package: {result.Provider} / {result.Product}. Confidence: {result.Confidence:0.#}%.";
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root)
    {
        return FileSystemSafety.EnumerateFiles(root);
    }

    private static bool IsBlueprintFile(string path)
    {
        var extension = Path.GetExtension(path);
        return BlueprintExtensions.Any(x => x.Equals(extension, StringComparison.OrdinalIgnoreCase));
    }

    private static long GetLengthSafe(string file)
    {
        try
        {
            return new FileInfo(file).Length;
        }
        catch
        {
            return 0;
        }
    }

    private static bool LooksSafeSegment(string value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.Length < 160
            && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && !value.Contains('<')
            && !value.Contains('>');
    }

    private static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch
        {
            return path;
        }
    }

    private static void EnsureDirectory(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    private static string Csv(string value)
    {
        value ??= string.Empty;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private readonly record struct ProviderProductKey(string Provider, string Product);
    private sealed record PackageFileCandidate(string Provider, string Product, string Blueprint, long Length, bool IsBlueprint);
}
