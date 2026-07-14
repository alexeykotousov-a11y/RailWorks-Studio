using System.Text;
using System.Text.RegularExpressions;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class FullBlueprintReferenceEngine
{
    private const int DefaultMaxDepth = 7;
    private readonly BlueprintDependencyEngine _routeDependencyEngine = new();

    private static readonly Regex TagRegex = new(
        @"<(?<name>Provider|Product|BlueprintID|cProvider|cProduct)\b[^>]*>(?<value>[\s\S]*?)</\k<name>>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FullAssetsPathRegex = new(
        @"Assets[\\/]+(?<provider>[A-Za-z0-9_ .\-]+)[\\/]+(?<product>[A-Za-z0-9_ .\-]+)[\\/]+(?<path>[A-Za-z0-9_ .\\/\-]+?\.(?:bin|xml|proxyxml|geopcdx|tgpcdx|lua|out|dav|wav))(?=(?:[""'<>&]|\s|$))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LocalFileReferenceRegex = new(
        @"(?<path>[A-Za-z0-9_ .\\/\-]+?\.(?:bin|xml|proxyxml|geopcdx|tgpcdx|lua|out|dav|wav))(?=(?:[""'<>&]|\s|$))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public BlueprintReferenceResult Build(string routePath, AssetDatabaseIndex index, int maxDepth = DefaultMaxDepth)
    {
        var result = new BlueprintReferenceResult
        {
            Root = new BlueprintReferenceNode
            {
                Name = string.IsNullOrWhiteSpace(routePath) ? "Route" : Path.GetFileName(routePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                Type = "Route",
                SourceFile = routePath,
                Status = "Root",
                Depth = 0
            }
        };

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            result.TotalNodes = 1;
            return result;
        }

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missing = new Dictionary<string, AssetItem>(StringComparer.OrdinalIgnoreCase);
        var graph = _routeDependencyEngine.Build(routePath);

        foreach (var dependency in graph.Dependencies
            .OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase))
        {
            var child = BuildBlueprintNode(dependency.Provider, dependency.Product, dependency.Blueprint, dependency.SourceFile, routePath, index, 1, visited, missing, maxDepth);
            result.Root.Children.Add(child);
        }

        result.MissingReferences = missing.Values
            .OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();
        result.TotalNodes = CountNodes(result.Root);
        result.MaxDepth = GetMaxDepth(result.Root);
        return result;
    }

    private BlueprintReferenceNode BuildBlueprintNode(
        string provider,
        string product,
        string blueprint,
        string sourceFile,
        string routePath,
        AssetDatabaseIndex index,
        int depth,
        HashSet<string> visited,
        Dictionary<string, AssetItem> missing,
        int maxDepth)
    {
        var node = new BlueprintReferenceNode
        {
            Name = blueprint,
            Provider = provider,
            Product = product,
            Blueprint = NormalizePath(blueprint),
            Type = AssetDatabaseIndex.GuessType(blueprint),
            SourceFile = ToDisplaySource(routePath, sourceFile),
            Depth = depth
        };

        if (!TryResolveBlueprint(index, provider, product, blueprint, out var entry))
        {
            node.Status = "Missing";
            missing.TryAdd(node.Identity, new AssetItem
            {
                Name = $"Assets\\{provider}\\{product}\\{node.Blueprint}",
                Provider = provider,
                Product = product,
                Blueprint = node.Blueprint,
                Type = node.Type,
                SourceFile = node.SourceFile,
                Status = "Missing"
            });
            return node;
        }

        node.Status = "Found";
        node.ResolvedPath = entry.Path;
        node.Type = entry.Type;

        var visitKey = entry.Path;
        if (!visited.Add(visitKey))
        {
            node.Status = "Circular/Visited";
            return node;
        }

        if (depth >= maxDepth)
        {
            node.Status = "Max depth";
            return node;
        }

        foreach (var childRef in ReadReferences(entry, routePath))
        {
            if (childRef.IsBlueprint)
            {
                node.Children.Add(BuildBlueprintNode(childRef.Provider, childRef.Product, childRef.Path, entry.Path, routePath, index, depth + 1, visited, missing, maxDepth));
            }
            else
            {
                node.Children.Add(BuildFileNode(childRef, entry.Path, routePath, depth + 1, missing));
            }
        }

        return node;
    }

    private BlueprintReferenceNode BuildFileNode(ReferenceCandidate reference, string sourceFile, string routePath, int depth, Dictionary<string, AssetItem> missing)
    {
        var type = GuessFileType(reference.Path);
        var resolved = ResolvePhysicalAssetFile(reference.Provider, reference.Product, reference.Path, sourceFile);
        var node = new BlueprintReferenceNode
        {
            Name = reference.Path,
            Provider = reference.Provider,
            Product = reference.Product,
            Blueprint = reference.Path,
            Type = type,
            SourceFile = ToDisplaySource(routePath, sourceFile),
            ResolvedPath = resolved,
            Status = File.Exists(resolved) ? "Found" : "Missing",
            Depth = depth
        };

        if (node.Status == "Missing")
        {
            missing.TryAdd(node.Identity, new AssetItem
            {
                Name = $"Assets\\{reference.Provider}\\{reference.Product}\\{reference.Path}",
                Provider = reference.Provider,
                Product = reference.Product,
                Blueprint = reference.Path,
                Type = type,
                SourceFile = node.SourceFile,
                Status = "Missing"
            });
        }

        return node;
    }

    private static IEnumerable<ReferenceCandidate> ReadReferences(AssetIndexEntry sourceEntry, string routePath)
    {
        var text = ReadFileText(sourceEntry.Path);
        if (string.IsNullOrWhiteSpace(text))
        {
            yield break;
        }

        var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var provider = string.Empty;
        var product = string.Empty;

        foreach (Match match in TagRegex.Matches(text))
        {
            var tag = match.Groups["name"].Value;
            var value = Clean(match.Groups["value"].Value);

            if (tag.Equals("Provider", StringComparison.OrdinalIgnoreCase) || tag.Equals("cProvider", StringComparison.OrdinalIgnoreCase))
            {
                if (LooksSafeSegment(value)) provider = value;
                continue;
            }

            if (tag.Equals("Product", StringComparison.OrdinalIgnoreCase) || tag.Equals("cProduct", StringComparison.OrdinalIgnoreCase))
            {
                if (LooksSafeSegment(value)) product = value;
                continue;
            }

            if (!tag.Equals("BlueprintID", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (LooksSafeSegment(provider) && LooksSafeSegment(product) && LooksLikeBlueprint(value))
            {
                var candidate = new ReferenceCandidate(provider, product, value, true);
                if (emitted.Add(candidate.Identity)) yield return candidate;
            }
        }

        foreach (Match match in FullAssetsPathRegex.Matches(text))
        {
            var candidate = new ReferenceCandidate(
                Clean(match.Groups["provider"].Value),
                Clean(match.Groups["product"].Value),
                Clean(match.Groups["path"].Value),
                IsBlueprintCarrier(match.Groups["path"].Value));

            if (LooksSafeSegment(candidate.Provider) && LooksSafeSegment(candidate.Product) && emitted.Add(candidate.Identity))
            {
                yield return candidate;
            }
        }

        foreach (Match match in LocalFileReferenceRegex.Matches(text))
        {
            var path = Clean(match.Groups["path"].Value);
            if (!LooksSafePath(path))
            {
                continue;
            }

            var candidate = new ReferenceCandidate(sourceEntry.Provider, sourceEntry.Product, path, IsBlueprintCarrier(path));
            if (emitted.Add(candidate.Identity))
            {
                yield return candidate;
            }
        }
    }

    private static bool TryResolveBlueprint(AssetDatabaseIndex index, string provider, string product, string blueprint, out AssetIndexEntry entry)
    {
        if (index.TryGet(provider, product, blueprint, out entry)) return true;
        if (!Path.HasExtension(blueprint))
        {
            if (index.TryGet(provider, product, blueprint + ".bin", out entry)) return true;
            if (index.TryGet(provider, product, blueprint + ".xml", out entry)) return true;
            if (index.TryGet(provider, product, blueprint + ".proxyxml", out entry)) return true;
        }

        entry = new AssetIndexEntry();
        return false;
    }

    private static string ResolvePhysicalAssetFile(string provider, string product, string relativePath, string sourceFile)
    {
        var assetsRoot = FindAssetsRoot(sourceFile, provider, product);
        return string.IsNullOrWhiteSpace(assetsRoot)
            ? string.Empty
            : Path.Combine(assetsRoot, provider, product, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static string FindAssetsRoot(string sourceFile, string provider, string product)
    {
        var directory = new FileInfo(sourceFile).Directory;
        while (directory is not null)
        {
            if (string.Equals(directory.Name, product, StringComparison.OrdinalIgnoreCase)
                && directory.Parent is not null
                && string.Equals(directory.Parent.Name, provider, StringComparison.OrdinalIgnoreCase)
                && directory.Parent.Parent is not null)
            {
                return directory.Parent.Parent.FullName;
            }

            if (string.Equals(directory.Name, "Assets", StringComparison.OrdinalIgnoreCase))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return string.Empty;
    }

    private static string ReadFileText(string file)
    {
        try
        {
            var bytes = File.ReadAllBytes(file);
            if (bytes.Length == 0) return string.Empty;

            var utf8 = Encoding.UTF8.GetString(bytes).Replace('\0', ' ');
            if (utf8.Contains('<')) return utf8;

            var unicode = Encoding.Unicode.GetString(bytes).Replace('\0', ' ');
            return unicode.Contains('<') ? unicode : utf8;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool IsBlueprintCarrier(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".bin", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".proxyxml", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(ext);
    }

    private static string GuessFileType(string path)
    {
        var lower = path.ToLowerInvariant();
        if (lower.EndsWith(".geopcdx", StringComparison.OrdinalIgnoreCase)) return "Geometry";
        if (lower.EndsWith(".tgpcdx", StringComparison.OrdinalIgnoreCase)) return "Texture";
        if (lower.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) || lower.EndsWith(".out", StringComparison.OrdinalIgnoreCase)) return "Script";
        if (lower.EndsWith(".dav", StringComparison.OrdinalIgnoreCase) || lower.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) return "Audio";
        if (lower.EndsWith(".proxyxml", StringComparison.OrdinalIgnoreCase)) return "Audio Proxy";
        return AssetDatabaseIndex.GuessType(path);
    }

    private static string Clean(string value)
    {
        value = System.Net.WebUtility.HtmlDecode(value ?? string.Empty);
        value = Regex.Replace(value, "<.*?>", string.Empty);
        value = value.Replace('/', '\\').Trim();
        value = Regex.Replace(value, @"\\+", "\\");
        return value.TrimEnd('.', ',', ';', ':', ')', ']', '}', '"', '\'');
    }

    private static string NormalizePath(string value) => Clean(value).TrimStart('\\');

    private static bool LooksSafeSegment(string value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.Length < 160
            && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && !value.Contains('<')
            && !value.Contains('>');
    }

    private static bool LooksSafePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length >= 260 || value.Contains('<') || value.Contains('>')) return false;
        var segments = value.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 1 && segments.All(LooksSafeSegment);
    }

    private static bool LooksLikeBlueprint(string value)
    {
        return LooksSafePath(value)
            && !value.StartsWith("Assets\\", StringComparison.OrdinalIgnoreCase)
            && !value.Contains("..", StringComparison.Ordinal);
    }

    private static string ToDisplaySource(string routePath, string sourceFile)
    {
        try
        {
            return string.IsNullOrWhiteSpace(routePath) || !sourceFile.StartsWith(routePath, StringComparison.OrdinalIgnoreCase)
                ? sourceFile
                : Path.GetRelativePath(routePath, sourceFile);
        }
        catch
        {
            return sourceFile;
        }
    }

    private static int CountNodes(BlueprintReferenceNode node)
    {
        return 1 + node.Children.Sum(CountNodes);
    }

    private static int GetMaxDepth(BlueprintReferenceNode node)
    {
        return node.Children.Count == 0 ? node.Depth : Math.Max(node.Depth, node.Children.Max(GetMaxDepth));
    }

    private sealed record ReferenceCandidate(string Provider, string Product, string Path, bool IsBlueprint)
    {
        public string Identity => string.Join('|', Provider, Product, Path, IsBlueprint ? "B" : "F");
    }
}
