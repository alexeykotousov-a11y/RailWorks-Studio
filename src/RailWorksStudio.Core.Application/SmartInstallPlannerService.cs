using System.Globalization;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class SmartInstallPlannerService
{
    public InstallPlanResult Build(IReadOnlyList<AssetItem> missingAssets, AssetDatabaseIndex index)
    {
        ArgumentNullException.ThrowIfNull(missingAssets);
        ArgumentNullException.ThrowIfNull(index);

        var installedGroups = index.Entries.Values
            .DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .GroupBy(x => new ProviderProductKey(Normalize(x.Provider), Normalize(x.Product)))
            .ToDictionary(g => g.Key, g => g.Count(), ProviderProductKeyComparer.Instance);

        var items = missingAssets
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider) || !string.IsNullOrWhiteSpace(x.Product))
            .GroupBy(x => new ProviderProductKey(Normalize(x.Provider), Normalize(x.Product)), ProviderProductKeyComparer.Instance)
            .Select(group => BuildItem(group.Key, group.ToList(), installedGroups))
            .OrderBy(x => PriorityRank(x.Priority))
            .ThenByDescending(x => x.MissingBlueprints)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new InstallPlanResult
        {
            Items = items,
            PackageCount = items.Count,
            CriticalCount = items.Count(x => x.Priority.Equals("Critical", StringComparison.OrdinalIgnoreCase)),
            RequiredCount = items.Count(x => x.Priority.Equals("Required", StringComparison.OrdinalIgnoreCase)),
            RecommendedCount = items.Count(x => x.Priority.Equals("Recommended", StringComparison.OrdinalIgnoreCase)),
            OptionalCount = items.Count(x => x.Priority.Equals("Optional", StringComparison.OrdinalIgnoreCase)),
            TotalMissingBlueprints = items.Sum(x => x.MissingBlueprints)
        };
    }

    private static InstallPlanItem BuildItem(ProviderProductKey key, IReadOnlyList<AssetItem> missing, IReadOnlyDictionary<ProviderProductKey, int> installedGroups)
    {
        installedGroups.TryGetValue(key, out var installedCount);
        var missingCount = missing.Count;
        var totalKnown = installedCount + missingCount;
        var coverage = totalKnown == 0 ? 0 : installedCount * 100d / totalKnown;
        var types = missing
            .Select(x => NormalizeType(x.Type))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var sourceFiles = missing
            .Select(x => x.SourceFile)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToList();
        var priority = DeterminePriority(missingCount, installedCount, coverage, types);

        return new InstallPlanItem
        {
            Provider = key.Provider,
            Product = key.Product,
            MissingBlueprints = missingCount,
            InstalledBlueprints = installedCount,
            CoveragePercent = Math.Round(coverage, 1),
            Priority = priority,
            Types = string.Join("; ", types),
            SourceFiles = string.Join("; ", sourceFiles),
            Recommendation = BuildRecommendation(key, priority, missingCount, coverage, installedCount),
            SortOrder = PriorityRank(priority)
        };
    }

    private static string DeterminePriority(int missingCount, int installedCount, double coverage, IReadOnlyCollection<string> types)
    {
        var hasCriticalType = types.Any(x =>
            x.Contains("Track", StringComparison.OrdinalIgnoreCase)
            || x.Contains("Signal", StringComparison.OrdinalIgnoreCase)
            || x.Contains("Rolling", StringComparison.OrdinalIgnoreCase)
            || x.Contains("Loft", StringComparison.OrdinalIgnoreCase));

        if (missingCount >= 50 || hasCriticalType && missingCount >= 5 || installedCount > 0 && coverage < 75)
        {
            return "Critical";
        }

        if (missingCount >= 15 || hasCriticalType)
        {
            return "Required";
        }

        if (missingCount >= 3)
        {
            return "Recommended";
        }

        return "Optional";
    }

    private static string BuildRecommendation(ProviderProductKey key, string priority, int missingCount, double coverage, int installedCount)
    {
        var package = string.IsNullOrWhiteSpace(key.Product)
            ? key.Provider
            : key.Provider + " / " + key.Product;

        if (installedCount > 0)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "Repair or reinstall {0}. Local coverage is {1:0.#}%, but {2} reference(s) are still missing.",
                package,
                coverage,
                missingCount);
        }

        return priority switch
        {
            "Critical" => "Install the complete package before testing the route again: " + package + ".",
            "Required" => "Install or restore this package: " + package + ".",
            "Recommended" => "Recommended add-on/package for better route completeness: " + package + ".",
            _ => "Optional or low-count dependency. Review manually: " + package + "."
        };
    }

    private static int PriorityRank(string priority)
    {
        return priority switch
        {
            "Critical" => 0,
            "Required" => 1,
            "Recommended" => 2,
            "Optional" => 3,
            _ => 9
        };
    }

    private static string Normalize(string value)
    {
        return (value ?? string.Empty).Trim();
    }

    private static string NormalizeType(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "Blueprint" : value.Trim();
    }

    private readonly record struct ProviderProductKey(string Provider, string Product);

    private sealed class ProviderProductKeyComparer : IEqualityComparer<ProviderProductKey>
    {
        public static ProviderProductKeyComparer Instance { get; } = new();

        public bool Equals(ProviderProductKey x, ProviderProductKey y)
        {
            return string.Equals(x.Provider, y.Provider, StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.Product, y.Product, StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode(ProviderProductKey obj)
        {
            return HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Provider),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Product));
        }
    }
}
