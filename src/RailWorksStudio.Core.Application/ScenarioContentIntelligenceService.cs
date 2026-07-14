using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RailWorksStudio.Core.Application;

public sealed class ScenarioContentIntelligenceService
{
    public ScenarioContentIntelligenceSummary Analyze(string scenarioPath, ScenarioStructureSummary? structure = null, ScenarioHealthSummary? health = null)
    {
        if (string.IsNullOrWhiteSpace(scenarioPath) || !Directory.Exists(scenarioPath))
        {
            return ScenarioContentIntelligenceSummary.Empty;
        }

        structure ??= new ScenarioStructureAnalyzerService().Analyze(scenarioPath);
        health ??= new ScenarioHealthSummaryService().Analyze(scenarioPath, structure);

        var files = SafeFiles(scenarioPath).ToArray();
        var fileGroups = BuildFileTypeGroups(files).ToArray();
        var corpus = BuildReadableCorpus(files);

        var totalTrainSignals = Math.Max(structure.ServiceCount, structure.ConsistCount);
        var aiSignals = Math.Max(0, structure.AiTrainCount);
        var totalInstructions = structure.DriverInstructionCount + structure.TimetableInstructionCount + structure.PortalInstructionCount;
        var stationStopSignals = CountTextSignals(corpus, "StopAt", "PickUpPassengers", "LoadUnload", "PassengerStop", "Platform");
        var operationalSignals = CountTextSignals(corpus, "Couple", "Uncouple", "Shunt", "Reverse", "GoVia", "Destination", "FinalDestination");
        var trafficSignals = CountTextSignals(corpus, "cAIService", "Timetabled", "Portal", "Spawn", "Consist");

        var complexityScore = CalculateComplexityScore(structure, health, stationStopSignals, operationalSignals, trafficSignals, files.Length);
        var complexityLevel = complexityScore switch
        {
            >= 85 => "Extreme",
            >= 65 => "Complex",
            >= 40 => "Medium",
            _ => "Easy"
        };

        var loadScore = CalculateSimulatorLoadScore(structure, health, files.Length, trafficSignals);
        var simulatorLoad = loadScore switch
        {
            >= 80 => "Very High",
            >= 60 => "High",
            >= 35 => "Medium",
            _ => "Low"
        };

        var analysisProfile = BuildAnalysisProfile(complexityScore, loadScore, health.WarningCount, health.IssueCount);
        var estimatedAnalysisTime = EstimateAnalysisTime(files.Length, totalTrainSignals, totalInstructions, complexityScore);
        var summary = $"Scenario content intelligence completed: {totalTrainSignals:N0} train signal(s), {totalInstructions:N0} instruction signal(s), {simulatorLoad.ToLowerInvariant()} simulator load.";
        var findings = BuildFindings(structure, health, complexityLevel, simulatorLoad, stationStopSignals, operationalSignals, trafficSignals, fileGroups).ToArray();

        return new ScenarioContentIntelligenceSummary(
            true,
            complexityLevel,
            complexityScore,
            simulatorLoad,
            loadScore,
            analysisProfile,
            estimatedAnalysisTime,
            totalTrainSignals,
            aiSignals,
            totalInstructions,
            stationStopSignals,
            operationalSignals,
            trafficSignals,
            fileGroups,
            summary,
            findings);
    }

    private static IEnumerable<string> SafeFiles(string path)
    {
        try { return FileSystemSafety.EnumerateFiles(path, limit: 5000); }
        catch { return Array.Empty<string>(); }
    }

    private static IReadOnlyList<ScenarioFileTypeGroup> BuildFileTypeGroups(IEnumerable<string> files)
    {
        return files
            .GroupBy(file => NormalizeExtension(Path.GetExtension(file)))
            .Select(group => new ScenarioFileTypeGroup(group.Key, group.Count(), FormatBytes(group.Sum(GetFileLengthSafe))))
            .OrderByDescending(group => group.Count)
            .ThenBy(group => group.Extension, StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToArray();
    }

    private static string NormalizeExtension(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension)) return "no extension";
        return extension.Trim().ToUpperInvariant();
    }

    private static long GetFileLengthSafe(string file)
    {
        try { return new FileInfo(file).Length; }
        catch { return 0L; }
    }

    private static string BuildReadableCorpus(IEnumerable<string> files)
    {
        var builder = new StringBuilder();
        foreach (var file in files.Where(IsReadableScenarioFile).Take(80))
        {
            try
            {
                var info = new FileInfo(file);
                if (info.Length > 2 * 1024 * 1024)
                {
                    continue;
                }

                var text = File.ReadAllText(file);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    builder.AppendLine(text);
                }
            }
            catch
            {
                // Fast content intelligence is best-effort and must not block UI.
            }
        }

        return builder.ToString();
    }

    private static bool IsReadableScenarioFile(string file)
    {
        return file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".lua", StringComparison.OrdinalIgnoreCase);
    }

    private static int CountTextSignals(string corpus, params string[] tokens)
    {
        if (string.IsNullOrWhiteSpace(corpus)) return 0;
        var count = 0;
        foreach (var token in tokens)
        {
            var index = 0;
            while (index < corpus.Length)
            {
                index = corpus.IndexOf(token, index, StringComparison.OrdinalIgnoreCase);
                if (index < 0) break;
                count++;
                index += token.Length;
            }
        }

        return count;
    }

    private static int CalculateComplexityScore(ScenarioStructureSummary structure, ScenarioHealthSummary health, int stationStops, int operations, int trafficSignals, int fileCount)
    {
        var score = 10;
        score += Math.Min(20, structure.ServiceCount * 3);
        score += Math.Min(18, structure.ConsistCount * 2);
        score += Math.Min(14, structure.DriverInstructionCount / 2);
        score += Math.Min(12, structure.TimetableInstructionCount / 2);
        score += Math.Min(8, structure.PortalInstructionCount * 2);
        score += Math.Min(8, stationStops / 3);
        score += Math.Min(8, operations / 2);
        score += Math.Min(7, trafficSignals / 4);
        score += Math.Min(5, fileCount / 20);
        score -= Math.Min(12, health.IssueCount * 4);
        return Math.Clamp(score, 0, 100);
    }

    private static int CalculateSimulatorLoadScore(ScenarioStructureSummary structure, ScenarioHealthSummary health, int fileCount, int trafficSignals)
    {
        var score = 8;
        score += Math.Min(28, structure.AiTrainCount * 5);
        score += Math.Min(22, structure.ServiceCount * 4);
        score += Math.Min(18, structure.ConsistCount * 3);
        score += Math.Min(10, structure.PortalInstructionCount * 3);
        score += Math.Min(8, trafficSignals / 3);
        score += Math.Min(6, fileCount / 25);
        score += Math.Min(8, health.LargeFileCount * 2);
        return Math.Clamp(score, 0, 100);
    }

    private static string BuildAnalysisProfile(int complexityScore, int loadScore, int warnings, int issues)
    {
        if (issues > 0) return "Diagnostic review";
        if (complexityScore >= 75 || loadScore >= 75) return "Deep background scan";
        if (complexityScore >= 45 || warnings >= 2) return "Balanced scan";
        return "Fast preview scan";
    }

    private static string EstimateAnalysisTime(int fileCount, int trains, int instructions, int complexityScore)
    {
        var seconds = 8 + Math.Min(90, fileCount / 3) + Math.Min(90, trains * 4) + Math.Min(90, instructions / 2) + Math.Min(60, complexityScore / 2);
        if (seconds < 60) return $"~{seconds} sec";
        return $"~{Math.Max(1, seconds / 60)}-{Math.Max(2, (seconds / 60) + 1)} min";
    }

    private static IEnumerable<string> BuildFindings(ScenarioStructureSummary structure, ScenarioHealthSummary health, string complexity, string load, int stops, int operations, int traffic, IReadOnlyList<ScenarioFileTypeGroup> fileGroups)
    {
        yield return $"Complexity profile: {complexity}.";
        yield return $"Estimated Train Simulator load: {load}.";

        if (structure.AiTrainCount > 0)
        {
            yield return $"AI traffic detected: {structure.AiTrainCount:N0} AI train signal(s).";
        }

        if (stops > 0)
        {
            yield return $"Passenger/timetable stop signals detected: {stops:N0}.";
        }

        if (operations > 0)
        {
            yield return $"Operational instruction signals detected: {operations:N0}.";
        }

        if (traffic > 0)
        {
            yield return $"Traffic-related signals detected: {traffic:N0}.";
        }

        if (fileGroups.Count > 0)
        {
            yield return "Dominant file groups: " + string.Join(", ", fileGroups.Take(3).Select(group => $"{group.Extension} {group.Count:N0}")) + ".";
        }

        if (health.WarningCount > 0 || health.IssueCount > 0)
        {
            yield return "Health warnings should be reviewed before deep dependency analysis.";
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "—";
        string[] units = { "B", "KB", "MB", "GB" };
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.##} {units[unit]}";
    }
}

public sealed record ScenarioContentIntelligenceSummary(
    bool IsValid,
    string ComplexityLevel,
    int ComplexityScore,
    string SimulatorLoad,
    int SimulatorLoadScore,
    string AnalysisProfile,
    string EstimatedAnalysisTime,
    int TrainSignalCount,
    int AiTrainSignalCount,
    int InstructionSignalCount,
    int StationStopSignalCount,
    int OperationalSignalCount,
    int TrafficSignalCount,
    IReadOnlyList<ScenarioFileTypeGroup> FileTypeGroups,
    string Summary,
    IReadOnlyList<string> Findings)
{
    public static ScenarioContentIntelligenceSummary Empty { get; } = new(
        false,
        "Waiting for scenario",
        0,
        "—",
        0,
        "—",
        "—",
        0,
        0,
        0,
        0,
        0,
        0,
        Array.Empty<ScenarioFileTypeGroup>(),
        "Select a scenario to calculate content intelligence.",
        Array.Empty<string>());
}

public sealed record ScenarioFileTypeGroup(string Extension, int Count, string SizeText);
