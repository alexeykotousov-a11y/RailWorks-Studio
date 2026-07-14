using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class BlueprintDependencyEngine
{
    private static readonly Regex TagRegex = new(
        @"<(?<name>Provider|Product|BlueprintID|BlueprintSetID|iBlueprintLibrary-cBlueprintSetID|cProvider|cProduct)\b[^>]*>(?<value>[\s\S]*?)</\k<name>>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ProviderRegex = new(
        @"<(?:Provider|cProvider)\b[^>]*>(?<value>[\s\S]*?)</(?:Provider|cProvider)>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ProductRegex = new(
        @"<(?:Product|cProduct)\b[^>]*>(?<value>[\s\S]*?)</(?:Product|cProduct)>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BlueprintRegex = new(
        @"<BlueprintID\b[^>]*>(?<value>[\s\S]*?)</BlueprintID>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FullAssetPathRegex = new(
        @"Assets[\\/]+(?<provider>[A-Za-z0-9_ .\-]+)[\\/]+(?<product>[A-Za-z0-9_ .\-]+)[\\/]+(?<blueprint>[A-Za-z0-9_ .\\/\-]+?)(?=(?:[""'<>&]|\s{2,}|$))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public BlueprintDependencyGraph Build(string routePath)
    {
        return Build(routePath, CancellationToken.None);
    }

    public BlueprintDependencyGraph Build(string routePath, CancellationToken cancellationToken)
    {
        var graph = new BlueprintDependencyGraph();

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            return graph;
        }

        foreach (var file in EnumerateFilesSafe(routePath, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsBlueprintCarrierFile(file))
            {
                continue;
            }

            foreach (var dependency in ReadDependencies(file))
            {
                graph.Add(file, dependency);
            }
        }

        return graph;
    }

    public List<AssetItem> FindMissing(string routePath, string assetsPath)
    {
        var index = AssetDatabaseIndex.LoadOrBuild(assetsPath);
        return FindMissing(routePath, index);
    }

    public List<AssetItem> FindMissing(string routePath, AssetDatabaseIndex index)
    {
        return FindMissing(routePath, index, CancellationToken.None);
    }

    public List<AssetItem> FindMissing(string routePath, AssetDatabaseIndex index, CancellationToken cancellationToken)
    {
        var graph = Build(routePath, cancellationToken);
        var missing = new List<AssetItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var dependency in graph.Dependencies)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!seen.Add(dependency.Identity))
            {
                continue;
            }

            if (BlueprintExists(dependency, index))
            {
                continue;
            }

            missing.Add(new AssetItem
            {
                Name = dependency.AssetPath,
                Provider = dependency.Provider,
                Product = dependency.Product,
                Blueprint = dependency.Blueprint,
                Type = AssetDatabaseIndex.GuessType(dependency.Blueprint),
                SourceFile = ToDisplaySource(routePath, dependency.SourceFile),
                Status = "Missing"
            });
        }

        return missing
            .OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<BlueprintDependency> ReadDependencies(string file)
    {
        foreach (var text in ReadTextVariants(file))
        {
            var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var dependency in ReadStructuredDependencies(file, text))
            {
                if (emitted.Add(dependency.Identity))
                {
                    yield return dependency;
                }
            }

            foreach (var dependency in ReadFullAssetPathDependencies(file, text))
            {
                if (emitted.Add(dependency.Identity))
                {
                    yield return dependency;
                }
            }
        }
    }

    private static IEnumerable<BlueprintDependency> ReadStructuredDependencies(string file, string text)
    {
        foreach (Match blueprintMatch in BlueprintRegex.Matches(text))
        {
            var blueprint = Clean(blueprintMatch.Groups["value"].Value);
            if (!LooksLikeBlueprint(blueprint))
            {
                continue;
            }

            var contextStart = Math.Max(0, blueprintMatch.Index - 5000);
            var contextLength = blueprintMatch.Index + blueprintMatch.Length - contextStart;
            var context = text.Substring(contextStart, Math.Min(contextLength, text.Length - contextStart));

            var provider = LastTagValue(context, ProviderRegex);
            var product = LastTagValue(context, ProductRegex);

            if (!LooksSafeSegment(provider) || !LooksSafeSegment(product))
            {
                continue;
            }

            yield return new BlueprintDependency(provider, product, blueprint, file);
        }

        foreach (var loose in ReadTagStreamDependencies(file, text))
        {
            yield return loose;
        }
    }

    private static IEnumerable<BlueprintDependency> ReadTagStreamDependencies(string file, string text)
    {
        var provider = string.Empty;
        var product = string.Empty;

        foreach (Match match in TagRegex.Matches(text))
        {
            var tag = match.Groups["name"].Value;
            var value = Clean(match.Groups["value"].Value);

            if (tag.Equals("Provider", StringComparison.OrdinalIgnoreCase) || tag.Equals("cProvider", StringComparison.OrdinalIgnoreCase))
            {
                if (LooksSafeSegment(value))
                {
                    provider = value;
                }

                continue;
            }

            if (tag.Equals("Product", StringComparison.OrdinalIgnoreCase) || tag.Equals("cProduct", StringComparison.OrdinalIgnoreCase))
            {
                if (LooksSafeSegment(value))
                {
                    product = value;
                }

                continue;
            }

            if (!tag.Equals("BlueprintID", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (LooksSafeSegment(provider) && LooksSafeSegment(product) && LooksLikeBlueprint(value))
            {
                yield return new BlueprintDependency(provider, product, value, file);
            }
        }
    }

    private static IEnumerable<BlueprintDependency> ReadFullAssetPathDependencies(string file, string text)
    {
        foreach (Match match in FullAssetPathRegex.Matches(text))
        {
            var provider = Clean(match.Groups["provider"].Value);
            var product = Clean(match.Groups["product"].Value);
            var blueprint = Clean(match.Groups["blueprint"].Value);

            if (LooksSafeSegment(provider) && LooksSafeSegment(product) && LooksLikeBlueprint(blueprint))
            {
                yield return new BlueprintDependency(provider, product, blueprint, file);
            }
        }
    }

    private static string LastTagValue(string text, Regex regex)
    {
        var result = string.Empty;
        foreach (Match match in regex.Matches(text))
        {
            result = Clean(match.Groups["value"].Value);
        }

        return result;
    }

    private static IEnumerable<string> ReadTextVariants(string file)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(file);
        }
        catch
        {
            yield break;
        }

        if (bytes.Length == 0)
        {
            yield break;
        }

        yield return DecodeLossy(bytes, Encoding.UTF8);
        yield return DecodeLossy(bytes, Encoding.Unicode);
        yield return DecodeLossy(bytes, Encoding.BigEndianUnicode);
    }

    private static string DecodeLossy(byte[] bytes, Encoding encoding)
    {
        try
        {
            return encoding.GetString(bytes).Replace('\0', ' ');
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool IsBlueprintCarrierFile(string file)
    {
        var extension = Path.GetExtension(file);
        return extension.Equals(".bin", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".proxyxml", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Path.GetFileName(file), "RouteProperties.xml", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root, CancellationToken cancellationToken)
    {
        return FileSystemSafety.EnumerateFiles(root, cancellationToken: cancellationToken);
    }

    private static bool BlueprintExists(BlueprintDependency dependency, AssetDatabaseIndex index)
    {
        if (index.Contains(dependency.Provider, dependency.Product, dependency.Blueprint))
        {
            return true;
        }

        if (Path.HasExtension(dependency.Blueprint))
        {
            return false;
        }

        return index.Contains(dependency.Provider, dependency.Product, dependency.Blueprint + ".bin")
            || index.Contains(dependency.Provider, dependency.Product, dependency.Blueprint + ".xml")
            || index.Contains(dependency.Provider, dependency.Product, dependency.Blueprint + ".proxyxml");
    }

    private static string Clean(string value)
    {
        value = System.Net.WebUtility.HtmlDecode(value ?? string.Empty);
        value = Regex.Replace(value, "<.*?>", string.Empty);
        value = value.Replace('/', '\\').Trim();
        value = Regex.Replace(value, @"\\+", "\\");
        return value.TrimEnd('.', ',', ';', ':', ')', ']', '}', '"', '\'');
    }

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
        if (string.IsNullOrWhiteSpace(value) || value.Length >= 260 || value.Contains('<') || value.Contains('>'))
        {
            return false;
        }

        var segments = value.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 1 && segments.All(LooksSafeSegment);
    }

    private static bool LooksLikeBlueprint(string value)
    {
        return LooksSafePath(value)
            && !value.StartsWith("Assets\\", StringComparison.OrdinalIgnoreCase)
            && !value.Contains("..", StringComparison.Ordinal);
    }

    private static string GuessType(string blueprint)
    {
        var lower = blueprint.ToLowerInvariant();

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

        return "Blueprint";
    }

    private static string ToDisplaySource(string routePath, string sourceFile)
    {
        try
        {
            return Path.GetRelativePath(routePath, sourceFile);
        }
        catch
        {
            return sourceFile;
        }
    }
}

public sealed class BlueprintDependencyGraph
{
    private readonly Dictionary<string, List<BlueprintDependency>> _bySource = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<BlueprintDependency> Dependencies => _bySource.Values.SelectMany(x => x).ToList();

    public IReadOnlyDictionary<string, List<BlueprintDependency>> BySourceFile => _bySource;

    public void Add(string sourceFile, BlueprintDependency dependency)
    {
        if (!_bySource.TryGetValue(sourceFile, out var dependencies))
        {
            dependencies = new List<BlueprintDependency>();
            _bySource[sourceFile] = dependencies;
        }

        if (dependencies.All(x => !x.Identity.Equals(dependency.Identity, StringComparison.OrdinalIgnoreCase)))
        {
            dependencies.Add(dependency);
        }
    }
}

public sealed record BlueprintDependency(string Provider, string Product, string Blueprint, string SourceFile)
{
    public string Identity => $"{Provider}|{Product}|{Blueprint}";
    public string AssetPath => $"Assets\\{Provider}\\{Product}\\{Blueprint}";
}
