using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RailWorksStudio.Core.Application;

public sealed class ScenarioStructureAnalyzerService
{
    public ScenarioStructureSummary Analyze(string scenarioPath)
    {
        if (string.IsNullOrWhiteSpace(scenarioPath) || !Directory.Exists(scenarioPath))
        {
            return ScenarioStructureSummary.Empty;
        }

        var files = SafeFiles(scenarioPath).ToArray();
        var xmlFiles = files.Count(file => file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        var binFiles = files.Count(file => file.EndsWith(".bin", StringComparison.OrdinalIgnoreCase));
        var scenarioFiles = files.Where(file => IsScenarioDataFile(file)).ToArray();
        var corpus = BuildScenarioTextCorpus(scenarioFiles);

        var consistCount = CountSignals(corpus, files, "cConsist", "Consist", "Consists");
        var serviceCount = CountSignals(corpus, files, "cService", "Service", "Services", "cAIService");
        var driverInstructionCount = CountSignals(corpus, files, "DriverInstruction", "cDriverInstruction", "Instruction", "DriverInstructionContainer");
        var timetableInstructionCount = CountSignals(corpus, files, "Timetable", "Timetabled", "StopAt", "PickUpPassengers", "LoadUnload");
        var portalInstructionCount = CountSignals(corpus, files, "Portal", "Spawn", "PortalInstruction", "DestinationPortal");
        var playerTrainCount = HasAnySignal(corpus, files, "Player", "PlayerDriver", "DriverPlayer", "PlayerService") ? 1 : 0;
        var aiTrainCount = Math.Max(0, serviceCount - playerTrainCount);

        var score = CalculateStructureScore(files.Length, scenarioFiles.Length, consistCount, serviceCount, driverInstructionCount, playerTrainCount);
        var status = score switch
        {
            >= 85 => "Structured",
            >= 65 => "Readable",
            >= 40 => "Partial",
            _ => "Limited"
        };

        var findings = BuildFindings(files.Length, scenarioFiles.Length, consistCount, serviceCount, driverInstructionCount, playerTrainCount).ToArray();
        var summary = $"Scenario structure indexed: {files.Length:N0} file(s), {consistCount:N0} consist signal(s), {serviceCount:N0} service signal(s), {driverInstructionCount:N0} driver instruction signal(s).";

        return new ScenarioStructureSummary(
            true,
            status,
            files.Length,
            xmlFiles,
            binFiles,
            consistCount,
            serviceCount,
            driverInstructionCount,
            timetableInstructionCount,
            portalInstructionCount,
            playerTrainCount,
            aiTrainCount,
            score,
            summary,
            findings);
    }

    private static IEnumerable<string> SafeFiles(string path)
    {
        try
        {
            return FileSystemSafety.EnumerateFiles(path, limit: 5000);
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static bool IsScenarioDataFile(string file)
    {
        var name = Path.GetFileName(file);
        return name.Contains("Scenario", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Consist", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Service", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildScenarioTextCorpus(IEnumerable<string> files)
    {
        var builder = new StringBuilder(capacity: 64 * 1024);
        foreach (var file in files.Take(80))
        {
            try
            {
                var info = new FileInfo(file);
                if (info.Length > 4 * 1024 * 1024)
                {
                    builder.Append(' ').Append(Path.GetFileName(file) ?? string.Empty);
                    continue;
                }

                builder.Append(' ').Append(Path.GetFileName(file) ?? string.Empty);
                builder.Append(' ').Append(File.ReadAllText(file));
            }
            catch
            {
                builder.Append(' ').Append(Path.GetFileName(file) ?? string.Empty);
            }
        }

        return builder.ToString();
    }

    private static int CountSignals(string corpus, IReadOnlyCollection<string> files, params string[] tokens)
    {
        var total = 0;
        foreach (var token in tokens)
        {
            total += CountOccurrences(corpus, token);
            total += files.Count(file => (Path.GetFileName(file) ?? string.Empty).Contains(token, StringComparison.OrdinalIgnoreCase));
        }

        return Math.Min(total, 9999);
    }

    private static bool HasAnySignal(string corpus, IReadOnlyCollection<string> files, params string[] tokens)
    {
        return tokens.Any(token => corpus.Contains(token, StringComparison.OrdinalIgnoreCase)
            || files.Any(file => (Path.GetFileName(file) ?? string.Empty).Contains(token, StringComparison.OrdinalIgnoreCase)));
    }

    private static int CountOccurrences(string text, string token)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(token))
        {
            return 0;
        }

        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(token, index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            index += token.Length;
        }

        return count;
    }

    private static int CalculateStructureScore(int fileCount, int scenarioDataFiles, int consistCount, int serviceCount, int instructionCount, int playerTrainCount)
    {
        var score = 0;
        if (fileCount > 0) score += 15;
        if (scenarioDataFiles > 0) score += 20;
        if (consistCount > 0) score += 20;
        if (serviceCount > 0) score += 20;
        if (instructionCount > 0) score += 15;
        if (playerTrainCount > 0) score += 10;
        return Math.Clamp(score, 0, 100);
    }

    private static IEnumerable<string> BuildFindings(int fileCount, int scenarioDataFiles, int consistCount, int serviceCount, int instructionCount, int playerTrainCount)
    {
        if (fileCount == 0)
        {
            yield return "Scenario folder is empty or cannot be read.";
        }

        if (scenarioDataFiles == 0)
        {
            yield return "No XML/BIN scenario data files were detected.";
        }

        if (consistCount == 0)
        {
            yield return "No consist signals were detected in readable scenario data.";
        }

        if (serviceCount == 0)
        {
            yield return "No service signals were detected in readable scenario data.";
        }

        if (instructionCount == 0)
        {
            yield return "No driver instruction signals were detected.";
        }

        if (playerTrainCount == 0)
        {
            yield return "Player train signal was not detected with the fast structural analyzer.";
        }

        if (fileCount > 0 && scenarioDataFiles > 0)
        {
            yield return "Read-only structural preview completed without modifying scenario files.";
        }
    }
}

public sealed record ScenarioStructureSummary(
    bool IsValid,
    string Status,
    int FileCount,
    int XmlFileCount,
    int BinFileCount,
    int ConsistCount,
    int ServiceCount,
    int DriverInstructionCount,
    int TimetableInstructionCount,
    int PortalInstructionCount,
    int PlayerTrainCount,
    int AiTrainCount,
    int StructureScore,
    string Summary,
    IReadOnlyList<string> Findings)
{
    public static ScenarioStructureSummary Empty { get; } = new(
        false,
        "Waiting for scenario",
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        "Select a scenario to analyze its structure.",
        Array.Empty<string>());
}
