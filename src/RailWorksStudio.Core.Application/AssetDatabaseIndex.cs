using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AssetDatabaseIndex
{
    private const int CurrentVersion = 1;
    private readonly Dictionary<string, AssetIndexEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, AssetIndexEntry> Entries => _entries;

    public AssetIndexSummary Summary { get; private set; } = AssetIndexSummary.Empty;

    public static AssetDatabaseIndex LoadOrBuild(string assetsPath)
    {
        var normalizedAssetsPath = NormalizeRoot(assetsPath);
        if (string.IsNullOrWhiteSpace(normalizedAssetsPath) || !Directory.Exists(normalizedAssetsPath))
        {
            return new AssetDatabaseIndex();
        }

        var databasePath = GetDatabasePath(normalizedAssetsPath);
        var signature = BuildSignature(normalizedAssetsPath);
        var cached = TryLoad(databasePath, normalizedAssetsPath, signature);
        if (cached is not null)
        {
            return cached;
        }

        var index = Build(normalizedAssetsPath, signature);
        index.Save(databasePath);
        return index;
    }

    public bool Contains(string provider, string product, string blueprint)
    {
        return _entries.ContainsKey(BuildKey(provider, product, blueprint));
    }

    public bool TryGet(string provider, string product, string blueprint, out AssetIndexEntry entry)
    {
        return _entries.TryGetValue(BuildKey(provider, product, blueprint), out entry!);
    }

    private static AssetDatabaseIndex Build(string assetsPath, AssetIndexSignature signature)
    {
        var index = new AssetDatabaseIndex();

        foreach (var file in EnumerateBlueprintFilesSafe(assetsPath))
        {
            var relativePath = Path.GetRelativePath(assetsPath, file).Replace('/', '\\');
            var parts = relativePath.Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
            {
                continue;
            }

            var provider = parts[0];
            var product = parts[1];
            var blueprint = string.Join('\\', parts.Skip(2));
            if (!LooksSafeSegment(provider) || !LooksSafeSegment(product) || string.IsNullOrWhiteSpace(blueprint))
            {
                continue;
            }

            var entry = new AssetIndexEntry
            {
                Provider = provider,
                Product = product,
                Blueprint = blueprint,
                Type = GuessType(blueprint),
                Path = file,
                Length = GetLengthSafe(file),
                LastWriteUtcTicks = GetLastWriteTicksSafe(file)
            };

            index._entries[BuildKey(provider, product, blueprint)] = entry;

            var blueprintWithoutExtension = Path.ChangeExtension(blueprint, null) ?? blueprint;
            if (!blueprintWithoutExtension.Equals(blueprint, StringComparison.OrdinalIgnoreCase))
            {
                index._entries.TryAdd(BuildKey(provider, product, blueprintWithoutExtension), entry);
            }
        }

        index.Summary = new AssetIndexSummary
        {
            AssetsPath = assetsPath,
            DatabasePath = GetDatabasePath(assetsPath),
            IndexedBlueprints = index._entries.Values.DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase).Count(),
            ProviderCount = index._entries.Values.Select(x => x.Provider).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            ProductCount = index._entries.Values.Select(x => x.Provider + "|" + x.Product).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            BuiltAtUtc = DateTime.UtcNow,
            FileCount = signature.FileCount,
            TotalLength = signature.TotalLength,
            LatestWriteUtcTicks = signature.LatestWriteUtcTicks,
            LoadedFromCache = false
        };

        return index;
    }

    private void Save(string databasePath)
    {
        try
        {
            var directory = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var payload = new AssetIndexDatabase
            {
                Version = CurrentVersion,
                Summary = Summary,
                Entries = _entries.Values.DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList()
            };

            var options = new JsonSerializerOptions { WriteIndented = false };
            File.WriteAllText(databasePath, JsonSerializer.Serialize(payload, options));
        }
        catch
        {
            // Index persistence is an optimization. Scanning must continue even if cache writing fails.
        }
    }

    private static AssetDatabaseIndex? TryLoad(string databasePath, string assetsPath, AssetIndexSignature signature)
    {
        try
        {
            if (!File.Exists(databasePath))
            {
                return null;
            }

            var payload = JsonSerializer.Deserialize<AssetIndexDatabase>(File.ReadAllText(databasePath));
            if (payload is null || payload.Version != CurrentVersion)
            {
                return null;
            }

            if (!IsSameSignature(payload.Summary, assetsPath, signature))
            {
                return null;
            }

            var index = new AssetDatabaseIndex();
            foreach (var entry in payload.Entries)
            {
                index._entries[BuildKey(entry.Provider, entry.Product, entry.Blueprint)] = entry;
                var blueprintWithoutExtension = Path.ChangeExtension(entry.Blueprint, null) ?? entry.Blueprint;
                if (!blueprintWithoutExtension.Equals(entry.Blueprint, StringComparison.OrdinalIgnoreCase))
                {
                    index._entries.TryAdd(BuildKey(entry.Provider, entry.Product, blueprintWithoutExtension), entry);
                }
            }

            index.Summary = payload.Summary with { LoadedFromCache = true, DatabasePath = databasePath };
            return index;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsSameSignature(AssetIndexSummary summary, string assetsPath, AssetIndexSignature signature)
    {
        return string.Equals(NormalizeRoot(summary.AssetsPath), NormalizeRoot(assetsPath), StringComparison.OrdinalIgnoreCase)
            && summary.FileCount == signature.FileCount
            && summary.TotalLength == signature.TotalLength
            && summary.LatestWriteUtcTicks == signature.LatestWriteUtcTicks;
    }

    private static AssetIndexSignature BuildSignature(string assetsPath)
    {
        var fileCount = 0;
        long totalLength = 0;
        long latestWriteTicks = 0;

        foreach (var file in EnumerateBlueprintFilesSafe(assetsPath))
        {
            fileCount++;
            totalLength += GetLengthSafe(file);
            latestWriteTicks = Math.Max(latestWriteTicks, GetLastWriteTicksSafe(file));
        }

        return new AssetIndexSignature(fileCount, totalLength, latestWriteTicks);
    }

    private static IEnumerable<string> EnumerateBlueprintFilesSafe(string root)
    {
        return FileSystemSafety.EnumerateFiles(root).Where(IsBlueprintFile);
    }

    private static bool IsBlueprintFile(string file)
    {
        var extension = Path.GetExtension(file);
        return extension.Equals(".bin", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".proxyxml", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetDatabasePath(string assetsPath)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var safeName = Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(NormalizeRoot(assetsPath))).ToLowerInvariant();
        if (safeName.Length > 64)
        {
            safeName = safeName[..64];
        }

        return Path.Combine(local, "RailWorksAssetInspectorPro", "AssetIndex", safeName + ".json");
    }

    private static string NormalizeRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }

    private static string BuildKey(string provider, string product, string blueprint)
    {
        return string.Join('|', provider.Trim(), product.Trim(), NormalizeBlueprint(blueprint));
    }

    private static string NormalizeBlueprint(string blueprint)
    {
        return (blueprint ?? string.Empty).Replace('/', '\\').Trim().TrimStart('\\');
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

    private static long GetLastWriteTicksSafe(string file)
    {
        try
        {
            return File.GetLastWriteTimeUtc(file).Ticks;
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

    public static string GuessType(string blueprint)
    {
        var lower = (blueprint ?? string.Empty).ToLowerInvariant();

        if (lower.Contains("scenery")) return "Scenery";
        if (lower.Contains("railvehicles")) return "Rolling Stock";
        if (lower.Contains("railnetwork\\track") || lower.Contains("trackrule")) return "Track";
        if (lower.Contains("railnetwork\\loft") || lower.Contains("loft")) return "Loft";
        if (lower.Contains("audio")) return "Audio";
        if (lower.Contains("particles")) return "Particles";
        if (lower.Contains("weather")) return "Weather";
        if (lower.Contains("procedural")) return "Procedural";
        if (lower.Contains("environment")) return "Environment";
        if (lower.Contains("signal")) return "Signal";
        if (lower.Contains("route markers") || lower.Contains("routemarkers")) return "Route Marker";
        if (lower.Contains("texture") || lower.EndsWith(".tgpcdx", StringComparison.OrdinalIgnoreCase)) return "Texture";
        if (lower.EndsWith(".proxyxml", StringComparison.OrdinalIgnoreCase)) return "Audio Proxy";

        return "Blueprint";
    }

    private sealed class AssetIndexDatabase
    {
        public int Version { get; set; }
        public AssetIndexSummary Summary { get; set; } = AssetIndexSummary.Empty;
        public List<AssetIndexEntry> Entries { get; set; } = new();
    }

    private sealed record AssetIndexSignature(int FileCount, long TotalLength, long LatestWriteUtcTicks);
}
