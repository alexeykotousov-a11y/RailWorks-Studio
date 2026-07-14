using System;
using System.IO;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class RouteStructureAnalyzerService
{
    public RouteStructureSummary Analyze(string routePath)
    {
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            return RouteStructureSummary.Empty;
        }

        var normalized = routePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var scenariosPath = Path.Combine(normalized, "Scenarios");
        var networksPath = Path.Combine(normalized, "Networks");
        var sceneryPath = Path.Combine(normalized, "Scenery");
        var terrainPath = Path.Combine(normalized, "Terrain");
        var mixMapPath = Path.Combine(normalized, "MixMap");
        var routePropertiesPath = Path.Combine(normalized, "RouteProperties.xml");

        var scenarioCount = CountDirectoriesSafe(scenariosPath);
        var scenarioFileCount = CountFilesSafe(scenariosPath);
        var networkFileCount = CountFilesSafe(networksPath);
        var sceneryTileCount = CountFilesSafe(sceneryPath);
        var terrainFileCount = CountFilesSafe(terrainPath);
        var mixMapFileCount = CountFilesSafe(mixMapPath);
        var routeBlueprintCount = CountByExtensionSafe(normalized, "*.bin") + CountByExtensionSafe(normalized, "*.xml");

        var status = File.Exists(routePropertiesPath)
            ? "Structure OK"
            : "RouteProperties.xml missing";

        var completenessScore = CalculateCompletenessScore(
            File.Exists(routePropertiesPath),
            scenarioCount,
            networkFileCount,
            sceneryTileCount,
            terrainFileCount,
            mixMapFileCount);

        var summary = BuildSummary(status, completenessScore, scenarioCount, networkFileCount, sceneryTileCount, terrainFileCount, mixMapFileCount);

        return new RouteStructureSummary(
            true,
            status,
            completenessScore,
            scenarioCount,
            scenarioFileCount,
            networkFileCount,
            sceneryTileCount,
            terrainFileCount,
            mixMapFileCount,
            routeBlueprintCount,
            Directory.Exists(scenariosPath),
            Directory.Exists(networksPath),
            Directory.Exists(sceneryPath),
            Directory.Exists(terrainPath),
            Directory.Exists(mixMapPath),
            summary);
    }

    private static int CalculateCompletenessScore(bool hasRouteProperties, int scenarios, int networks, int scenery, int terrain, int mixMap)
    {
        var score = 0;
        if (hasRouteProperties) score += 25;
        if (scenarios > 0) score += 15;
        if (networks > 0) score += 25;
        if (scenery > 0) score += 20;
        if (terrain > 0) score += 10;
        if (mixMap > 0) score += 5;
        return Math.Clamp(score, 0, 100);
    }

    private static string BuildSummary(string status, int score, int scenarios, int networks, int scenery, int terrain, int mixMap)
    {
        if (score == 0)
        {
            return "Select a concrete route folder to analyze route content structure.";
        }

        return $"{status} • readiness {score}% • scenarios {scenarios:N0} • network files {networks:N0} • scenery tiles {scenery:N0} • terrain {terrain:N0} • mixmap {mixMap:N0}";
    }

    private static int CountDirectoriesSafe(string path)
    {
        try
        {
            return Directory.Exists(path) ? FileSystemSafety.CountDirectories(path) : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static int CountFilesSafe(string path)
    {
        try
        {
            return Directory.Exists(path) ? FileSystemSafety.CountFiles(path) : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static int CountByExtensionSafe(string path, string pattern)
    {
        try
        {
            return Directory.Exists(path) ? FileSystemSafety.CountFiles(path, pattern) : 0;
        }
        catch
        {
            return 0;
        }
    }
}

public sealed record RouteStructureSummary(
    bool IsValid,
    string Status,
    int CompletenessScore,
    int ScenarioCount,
    int ScenarioFileCount,
    int NetworkFileCount,
    int SceneryTileCount,
    int TerrainFileCount,
    int MixMapFileCount,
    int BlueprintCount,
    bool HasScenariosFolder,
    bool HasNetworksFolder,
    bool HasSceneryFolder,
    bool HasTerrainFolder,
    bool HasMixMapFolder,
    string Summary)
{
    public static RouteStructureSummary Empty { get; } = new(
        false,
        "Waiting for route",
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        false,
        false,
        false,
        false,
        false,
        "Select a route to analyze route content structure.");
}
