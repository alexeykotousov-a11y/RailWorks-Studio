using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class RouteHealthSummaryService
{
    public RouteHealthSummary Analyze(string routePath, RouteStructureSummary structure)
    {
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath) || !structure.IsValid)
        {
            return RouteHealthSummary.Empty;
        }

        var normalized = routePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var issues = new List<RouteHealthIssue>();
        var score = structure.CompletenessScore;

        void AddIssue(string category, string priority, int penalty, string problem, string action)
        {
            score -= penalty;
            issues.Add(new RouteHealthIssue(category, priority, penalty, problem, action));
        }

        var routePropertiesPath = Path.Combine(normalized, "RouteProperties.xml");
        if (!File.Exists(routePropertiesPath))
        {
            AddIssue("Маршрут", "Критический", 25,
                "Отсутствует RouteProperties.xml.",
                "Проверьте, что выбрана папка конкретного маршрута, а не общая папка Content\\Routes.");
        }

        if (!structure.HasNetworksFolder || structure.NetworkFileCount == 0)
        {
            AddIssue("Железнодорожная сеть", "Критический", 20,
                "Содержимое Networks отсутствует или папка пуста.",
                "Проверьте целостность установки маршрута до анализа зависимостей.");
        }

        if (!structure.HasSceneryFolder || structure.SceneryTileCount == 0)
        {
            AddIssue("Объекты окружения", "Высокий", 15,
                "В папке Scenery не обнаружены файлы тайлов.",
                "Переустановите или проверьте пакет маршрута, если объекты окружения должны присутствовать.");
        }

        if (!structure.HasScenariosFolder || structure.ScenarioCount == 0)
        {
            AddIssue("Сценарии", "Средний", 8,
                "Сценарии не обнаружены.",
                "Маршрут можно анализировать, но проверка недостающих объектов сценариев будет ограничена.");
        }

        if (structure.BlueprintCount == 0)
        {
            AddIssue("Blueprint", "Высокий", 15,
                "В папке маршрута не обнаружены Blueprint-файлы.",
                "Перед полным сканированием убедитесь, что файлы маршрута установлены полностью.");
        }

        var oversized = GetLargestFiles(normalized, 3).ToList();
        var largestFileText = oversized.Count == 0
            ? "Крупные файлы не обнаружены"
            : string.Join(" • ", oversized.Select(item => $"{item.Name} ({FormatBytes(item.SizeBytes)})"));

        score = Math.Clamp(score, 0, 100);
        var severity = DetermineSeverity(score, issues);
        var readiness = score >= 75
            ? "Готов к глубокому сканированию"
            : score >= 45
                ? "Перед сканированием рекомендуется проверка"
                : "Установка маршрута требует внимания";

        if (issues.Count == 0)
        {
            issues.Add(new RouteHealthIssue(
                "Структура",
                "Информация",
                0,
                "Структурных проблем быстрым анализатором не обнаружено.",
                "Выполните полное сканирование маршрута и анализ зависимостей Asset."));
        }

        var actionableIssues = issues.Where(item => item.Penalty > 0).ToArray();
        var criticalCount = actionableIssues.Count(item => item.Priority == "Критический");
        var highCount = actionableIssues.Count(item => item.Priority == "Высокий");
        var mediumCount = actionableIssues.Count(item => item.Priority == "Средний");
        var recoveryPotential = Math.Clamp(actionableIssues.Sum(item => item.Penalty), 0, 100 - score);
        var topPriority = actionableIssues
            .OrderByDescending(item => PriorityRank(item.Priority))
            .ThenByDescending(item => item.Penalty)
            .FirstOrDefault();

        var prioritySummary = actionableIssues.Length == 0
            ? "Критических проблем нет"
            : $"Критические: {criticalCount} • Высокие: {highCount} • Средние: {mediumCount}";

        var categorySummary = actionableIssues.Length == 0
            ? "Структура маршрута"
            : string.Join(" • ", actionableIssues
                .GroupBy(item => item.Category)
                .OrderByDescending(group => group.Sum(item => item.Penalty))
                .Select(group => $"{group.Key}: {group.Count()}")
                .Take(4));

        return new RouteHealthSummary(
            true,
            score,
            severity,
            readiness,
            actionableIssues.Length,
            issues.Take(6).Select(FormatIssue).ToArray(),
            issues.Take(6).Select(FormatAction).ToArray(),
            largestFileText,
            $"{readiness} • состояние {score}% • проблем {actionableIssues.Length:N0}",
            criticalCount,
            highCount,
            mediumCount,
            recoveryPotential,
            topPriority?.Problem ?? "Дополнительные действия не требуются",
            prioritySummary,
            categorySummary,
            issues);
    }

    private static string FormatIssue(RouteHealthIssue issue) =>
        issue.Penalty > 0
            ? $"[{issue.Priority}] {issue.Category}: {issue.Problem}"
            : issue.Problem;

    private static string FormatAction(RouteHealthIssue issue) =>
        issue.Penalty > 0
            ? $"{issue.Category} (+{issue.Penalty}%): {issue.RecommendedAction}"
            : issue.RecommendedAction;

    private static int PriorityRank(string priority) => priority switch
    {
        "Критический" => 4,
        "Высокий" => 3,
        "Средний" => 2,
        "Низкий" => 1,
        _ => 0
    };

    private static string DetermineSeverity(int score, IReadOnlyCollection<RouteHealthIssue> issues)
    {
        if (issues.Any(item => item.Priority == "Критический")) return score >= 55 ? "Требует внимания" : "Критическое";
        if (score >= 85 && issues.Count(item => item.Penalty > 0) <= 1) return "Исправное";
        if (score >= 65) return "Незначительные замечания";
        if (score >= 40) return "Предупреждение";
        return "Критическое";
    }

    private static IEnumerable<RouteLargeFileSample> GetLargestFiles(string path, int count)
    {
        try
        {
            return FileSystemSafety.EnumerateFiles(path)
                .Select(file =>
                {
                    try
                    {
                        var info = new FileInfo(file);
                        return new RouteLargeFileSample(info.Name, info.Length);
                    }
                    catch
                    {
                        return new RouteLargeFileSample(string.Empty, 0);
                    }
                })
                .Where(item => !string.IsNullOrWhiteSpace(item.Name) && item.SizeBytes > 0)
                .OrderByDescending(item => item.SizeBytes)
                .Take(count)
                .ToArray();
        }
        catch
        {
            return Array.Empty<RouteLargeFileSample>();
        }
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB" };
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.##} {units[unit]}";
    }

    private sealed record RouteLargeFileSample(string Name, long SizeBytes);
}

public sealed record RouteHealthIssue(
    string Category,
    string Priority,
    int Penalty,
    string Problem,
    string RecommendedAction);

public sealed record RouteHealthSummary(
    bool IsValid,
    int HealthScore,
    string Severity,
    string Readiness,
    int FindingCount,
    IReadOnlyList<string> Findings,
    IReadOnlyList<string> RecommendedActions,
    string LargestFilesText,
    string Summary,
    int CriticalCount,
    int HighCount,
    int MediumCount,
    int RecoveryPotential,
    string TopPriorityProblem,
    string PrioritySummary,
    string CategorySummary,
    IReadOnlyList<RouteHealthIssue> Issues)
{
    public static RouteHealthSummary Empty { get; } = new(
        false,
        0,
        "Ожидание маршрута",
        "Выберите маршрут для расчёта состояния.",
        0,
        Array.Empty<string>(),
        Array.Empty<string>(),
        "—",
        "Выберите маршрут для расчёта состояния и готовности к глубокому сканированию.",
        0,
        0,
        0,
        0,
        "—",
        "—",
        "—",
        Array.Empty<RouteHealthIssue>());
}
