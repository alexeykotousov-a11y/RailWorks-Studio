using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class OneClickAssetInstallerService
{
    private static readonly string[] BlueprintExtensions = [".bin", ".xml", ".proxyxml"];

    public AssetInstallSessionResult InstallMissingAssets(
        string packagePath,
        string assetsPath,
        IReadOnlyList<AssetItem> missingAssets,
        bool overwriteExisting = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(assetsPath);
        ArgumentNullException.ThrowIfNull(missingAssets);

        if (!Directory.Exists(assetsPath))
        {
            throw new DirectoryNotFoundException("Assets folder not found: " + assetsPath);
        }

        var packageFiles = PackageFileMap.Load(packagePath);
        var result = new AssetInstallSessionResult
        {
            PackagePath = packagePath,
            AssetsPath = assetsPath,
            CreatedAtUtc = DateTime.UtcNow,
            RequestedMissingCount = missingAssets.Count
        };

        var uniqueMissing = missingAssets
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider) && !string.IsNullOrWhiteSpace(x.Product) && !string.IsNullOrWhiteSpace(x.Blueprint))
            .GroupBy(x => BuildKey(x.Provider, x.Product, x.Blueprint), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var missing in uniqueMissing)
        {
            var targetPath = Path.Combine(assetsPath, missing.Provider, missing.Product, NormalizeBlueprintPath(missing.Blueprint));
            var item = new AssetInstallFileItem
            {
                Provider = missing.Provider,
                Product = missing.Product,
                Blueprint = NormalizeBlueprintPath(missing.Blueprint),
                Type = missing.Type,
                TargetPath = targetPath
            };

            if (!packageFiles.TryFind(missing.Provider, missing.Product, missing.Blueprint, out var source))
            {
                item.Status = "Not found in package";
                item.Message = "The selected package does not contain this Blueprint.";
                result.NotFoundInPackageCount++;
                result.Items.Add(item);
                continue;
            }

            item.SourcePath = source.DisplayPath;
            item.SizeBytes = source.Length;
            result.MatchedCount++;

            if (File.Exists(targetPath) && !overwriteExisting)
            {
                item.Status = "Skipped";
                item.Message = "Target file already exists.";
                result.SkippedExistingCount++;
                result.Items.Add(item);
                continue;
            }

            try
            {
                var directory = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                source.CopyTo(targetPath, overwriteExisting);
                item.Status = "Installed";
                item.Message = "Copied into Assets.";
                item.Installed = true;
                result.InstalledCount++;
                result.InstalledBytes += source.Length;
            }
            catch (Exception ex)
            {
                item.Status = "Failed";
                item.Message = ex.Message;
                result.FailedCount++;
            }

            result.Items.Add(item);
        }

        result.Summary = BuildSummary(result);
        return result;
    }

    public void ExportJson(string filePath, AssetInstallSessionResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(result);
        EnsureDirectory(filePath);
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(filePath, JsonSerializer.Serialize(result, options), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public void ExportCsv(string filePath, AssetInstallSessionResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(result);
        EnsureDirectory(filePath);

        var builder = new StringBuilder();
        builder.AppendLine("Provider,Product,Blueprint,Type,Status,Size KB,Source Path,Target Path,Message");
        foreach (var item in result.Items.OrderBy(x => x.Status).ThenBy(x => x.Provider).ThenBy(x => x.Product).ThenBy(x => x.Blueprint))
        {
            builder.AppendLine(string.Join(',',
                Csv(item.Provider),
                Csv(item.Product),
                Csv(item.Blueprint),
                Csv(item.Type),
                Csv(item.Status),
                item.SizeKilobytes.ToString("0.0", CultureInfo.InvariantCulture),
                Csv(item.SourcePath),
                Csv(item.TargetPath),
                Csv(item.Message)));
        }

        File.WriteAllText(filePath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string BuildSummary(AssetInstallSessionResult result)
    {
        return "One Click install complete: "
            + result.InstalledCount.ToString("N0", CultureInfo.InvariantCulture)
            + " installed, "
            + result.SkippedExistingCount.ToString("N0", CultureInfo.InvariantCulture)
            + " skipped, "
            + result.NotFoundInPackageCount.ToString("N0", CultureInfo.InvariantCulture)
            + " not found, "
            + result.FailedCount.ToString("N0", CultureInfo.InvariantCulture)
            + " failed.";
    }

    private static string BuildKey(string provider, string product, string blueprint)
    {
        return provider.Trim() + "|" + product.Trim() + "|" + NormalizeBlueprintPath(blueprint);
    }

    private static string NormalizeBlueprintPath(string blueprint)
    {
        var value = (blueprint ?? string.Empty).Trim().Replace('/', '\\').TrimStart('\\');
        return value;
    }

    private static IReadOnlyList<string> CandidateBlueprintPaths(string blueprint)
    {
        var normalized = NormalizeBlueprintPath(blueprint);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return Array.Empty<string>();
        }

        if (!string.IsNullOrWhiteSpace(Path.GetExtension(normalized)))
        {
            return [normalized];
        }

        return BlueprintExtensions.Select(ext => normalized + ext).ToList();
    }

    private static bool TryCreatePackageFile(string relativePath, Func<string> displayPath, Func<Stream> openStream, long length, out PackageSourceFile file)
    {
        file = default!;
        var normalizedRelative = relativePath.Replace('/', '\\').TrimStart('\\');
        var parts = normalizedRelative.Split('\\', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var assetsIndex = Array.FindIndex(parts, x => x.Equals("Assets", StringComparison.OrdinalIgnoreCase));
        if (assetsIndex >= 0 && parts.Length - assetsIndex >= 4)
        {
            file = new PackageSourceFile(parts[assetsIndex + 1], parts[assetsIndex + 2], string.Join('\\', parts.Skip(assetsIndex + 3)), displayPath(), openStream, length);
            return true;
        }

        if (parts.Length >= 3)
        {
            file = new PackageSourceFile(parts[0], parts[1], string.Join('\\', parts.Skip(2)), displayPath(), openStream, length);
            return true;
        }

        return false;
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

    private sealed class PackageFileMap
    {
        private readonly Dictionary<string, PackageSourceFile> _files;

        private PackageFileMap(Dictionary<string, PackageSourceFile> files)
        {
            _files = files;
        }

        public static PackageFileMap Load(string packagePath)
        {
            if (Directory.Exists(packagePath))
            {
                return LoadFolder(packagePath);
            }

            if (File.Exists(packagePath) && Path.GetExtension(packagePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return LoadZip(packagePath);
            }

            throw new InvalidOperationException("Select an existing package folder or ZIP archive.");
        }

        public bool TryFind(string provider, string product, string blueprint, out PackageSourceFile file)
        {
            foreach (var candidate in CandidateBlueprintPaths(blueprint))
            {
                if (_files.TryGetValue(BuildKey(provider, product, candidate), out file!))
                {
                    return true;
                }
            }

            file = default!;
            return false;
        }

        private static PackageFileMap LoadFolder(string folderPath)
        {
            var root = Path.GetFullPath(folderPath);
            var files = new Dictionary<string, PackageSourceFile>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in FileSystemSafety.EnumerateFiles(root))
            {
                var relative = Path.GetRelativePath(root, path);
                if (!TryCreatePackageFile(relative, () => path, () => File.OpenRead(path), new FileInfo(path).Length, out var source))
                {
                    continue;
                }

                files.TryAdd(BuildKey(source.Provider, source.Product, source.Blueprint), source);
            }

            return new PackageFileMap(files);
        }

        private static PackageFileMap LoadZip(string zipPath)
        {
            var files = new Dictionary<string, PackageSourceFile>(StringComparer.OrdinalIgnoreCase);
            using var archive = ZipFile.OpenRead(zipPath);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Name))
                {
                    continue;
                }

                var fullName = entry.FullName;
                if (!TryCreatePackageFile(fullName, () => fullName, () => OpenZipEntryStream(zipPath, fullName), entry.Length, out var source))
                {
                    continue;
                }

                files.TryAdd(BuildKey(source.Provider, source.Product, source.Blueprint), source);
            }

            return new PackageFileMap(files);
        }

        private static Stream OpenZipEntryStream(string zipPath, string entryFullName)
        {
            var archive = ZipFile.OpenRead(zipPath);
            var entry = archive.GetEntry(entryFullName) ?? throw new FileNotFoundException("ZIP entry not found: " + entryFullName);
            return new ZipEntryReadStream(archive, entry.Open());
        }
    }

    private sealed class PackageSourceFile
    {
        private readonly Func<Stream> _openStream;

        public PackageSourceFile(string provider, string product, string blueprint, string displayPath, Func<Stream> openStream, long length)
        {
            Provider = provider;
            Product = product;
            Blueprint = NormalizeBlueprintPath(blueprint);
            DisplayPath = displayPath;
            _openStream = openStream;
            Length = length;
        }

        public string Provider { get; }
        public string Product { get; }
        public string Blueprint { get; }
        public string DisplayPath { get; }
        public long Length { get; }

        public void CopyTo(string targetPath, bool overwrite)
        {
            using var source = _openStream();
            using var target = new FileStream(targetPath, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write, FileShare.None);
            source.CopyTo(target);
        }
    }

    private sealed class ZipEntryReadStream : Stream
    {
        private readonly ZipArchive _archive;
        private readonly Stream _inner;

        public ZipEntryReadStream(ZipArchive archive, Stream inner)
        {
            _archive = archive;
            _inner = inner;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => _inner.Position = value; }
        public override void Flush() => _inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
        public override void SetLength(long value) => _inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                _archive.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
