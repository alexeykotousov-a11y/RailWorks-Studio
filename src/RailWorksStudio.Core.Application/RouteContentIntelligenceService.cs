using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class RouteContentIntelligenceService
{
    public RouteContentIntelligenceSummary Analyze(string routePath, RouteStructureSummary structure)
    {
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath) || !structure.IsValid)
        {
            return RouteContentIntelligenceSummary.Empty;
        }

        var normalized = routePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fileTypes = GetTopFileTypes(normalized, 5).ToArray();
        var folders = GetRouteFolders(normalized).ToArray();
        var providerSignals = EstimateProviderSignals(normalized);
        var density = CalculateScenarioDensity(structure);
        var complexityScore = CalculateComplexityScore(structure, providerSignals, fileTypes.Sum(item => item.Count));
        var complexity = DetermineComplexity(complexityScore);
        var scanProfile = DetermineRecommendedScanProfile(complexityScore, structure);
        var contentFocus = BuildContentFocus(structure);
        var fileTypesText = fileTypes.Length == 0
            ? "No file type statistics available"
            : string.Join(" • ", fileTypes.Select(item => $"{item.Extension}: {item.Count:N0}"));
        var folderText = folders.Length == 0
            ? "No standard route folders detected"
            : string.Join(" • ", folders);

        return new RouteContentIntelligenceSummary(
            true,
            complexity,
            complexityScore,
            density,
            providerSignals,
            fileTypesText,
            folderText,
            contentFocus,
            scanProfile,
            $"{complexity} route content • complexity {complexityScore}% • {scanProfile}");
    }

    private static int CalculateComplexityScore(RouteStructureSummary structure, int providerSignals, int sampledFiles)
    {
        var score = 0;
        score += Math.Min(structure.ScenarioCount * 3, 18);
        score += Math.Min(structure.NetworkFileCount / 10, 18);
        score += Math.Min(structure.SceneryTileCount / 25, 22);
        score += Math.Min(structure.TerrainFileCount / 25, 12);
        score += Math.Min(structure.BlueprintCount / 50, 18);
        score += Math.Min(providerSignals * 2, 12);
        if (sampledFiles > 1000) score += 6;
        return Math.Clamp(score, 0, 100);
    }

    private static string DetermineComplexity(int score)
    {
        if (score >= 75) return "Heavy";
        if (score >= 50) return "Advanced";
        if (score >= 25) return "Moderate";
        return "Light";
    }

    private static string DetermineRecommendedScanProfile(int score, RouteStructureSummary structure)
    {
        if (score >= 75) return "Recommended scan profile: staged scan with progress monitoring";
        if (structure.ScenarioCount == 0) return "Recommended scan profile: route-first scan, scenario checks limited";
        if (score >= 45) return "Recommended scan profile: full route scan";
        return "Recommended scan profile: quick validation scan";
    }

    private static string CalculateScenarioDensity(RouteStructureSummary structure)
    {
        if (structure.ScenarioCount <= 0)
        {
            return "No scenarios detected";
        }

        var contentFiles = Math.Max(1, structure.NetworkFileCount + structure.SceneryTileCount + structure.TerrainFileCount + structure.MixMapFileCount);
        var density = (double)structure.ScenarioCount / contentFiles * 100;
        return $"{density:0.##} scenarios per 100 route content files";
    }

    private static string BuildContentFocus(RouteStructureSummary structure)
    {
        var parts = new List<string>();
        if (structure.NetworkFileCount > 0) parts.Add("track/network data");
        if (structure.SceneryTileCount > 0) parts.Add("scenery tiles");
        if (structure.TerrainFileCount > 0) parts.Add("terrain data");
        if (structure.MixMapFileCount > 0) parts.Add("mixmap textures");
        if (structure.ScenarioCount > 0) parts.Add("scenario set");
        return parts.Count == 0 ? "Content focus not detected yet" : string.Join(", ", parts);
    }

    private static IEnumerable<string> GetRouteFolders(string routePath)
    {
        var known = new[] { "Scenarios", "Networks", "Scenery", "Terrain", "MixMap", "RouteMarkers", "TemplateRoutes" };
        foreach (var folder in known)
        {
            var path = Path.Combine(routePath, folder);
            if (Directory.Exists(path))
            {
                yield return folder;
            }
        }
    }

    private static IEnumerable<RouteFileTypeCount> GetTopFileTypes(string routePath, int count)
    {
        try
        {
            return FileSystemSafety.EnumerateFiles(routePath, limit: 10000)
                .Select(file => Path.GetExtension(file))
                .Where(ext => !string.IsNullOrWhiteSpace(ext))
                .GroupBy(ext => ext.ToLowerInvariant())
                .Select(group => new RouteFileTypeCount(group.Key, group.Count()))
                .OrderByDescending(item => item.Count)
                .ThenBy(item => item.Extension)
                .Take(count)
                .ToArray();
        }
        catch
        {
            return Array.Empty<RouteFileTypeCount>();
        }
    }

    private static int EstimateProviderSignals(string routePath)
    {
        try
        {
            var signals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in FileSystemSafety.EnumerateFiles(routePath, "*.xml", limit: 5000).Concat(FileSystemSafety.EnumerateFiles(routePath, "*.bin", limit: 5000)))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrWhiteSpace(name) || name.Length < 3)
                {
                    continue;
                }

                var token = name.Split('_', '-', ' ', '.').FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(token) && token.Length > 2 && token.Length < 40)
                {
                    signals.Add(token);
                }
            }

            return signals.Count;
        }
        catch
        {
            return 0;
        }
    }

    private sealed record RouteFileTypeCount(string Extension, int Count);
}

public sealed record RouteContentIntelligenceSummary(
    bool IsValid,
    string Complexity,
    int ComplexityScore,
    string ScenarioDensity,
    int ProviderSignals,
    string TopFileTypesText,
    string RouteFoldersText,
    string ContentFocus,
    string RecommendedScanProfile,
    string Summary)
{
    public static RouteContentIntelligenceSummary Empty { get; } = new(
        false,
        "Waiting for route",
        0,
        "Select a route to calculate scenario density.",
        0,
        "—",
        "—",
        "Select a route to detect content focus.",
        "Select a route to choose scan profile.",
        "Select a route to build route content intelligence.");
}
