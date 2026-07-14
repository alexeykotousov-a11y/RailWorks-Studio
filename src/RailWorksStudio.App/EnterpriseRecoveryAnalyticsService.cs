using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace RailWorksStudio.App;

public sealed class RecoveryAnalyticsSnapshot
{
    public int TotalRoutes { get; init; }
    public int SelectedRoutes { get; init; }
    public int ReadyRoutes { get; init; }
    public int AttentionRoutes { get; init; }
    public double AverageHealthScore { get; init; }
    public double ReadinessRate { get; init; }
    public string MostProblematicRoute { get; init; } = "—";
    public string DominantStrategy { get; init; } = "—";
    public string Summary => $"Готовность {ReadinessRate:0}% • Средний Health {AverageHealthScore:0.0}% • Требуют внимания {AttentionRoutes:N0}";
}

public sealed class RecoveryAnalyticsHistoryItem
{
    public DateTime CreatedUtc { get; init; }
    public string Operation { get; init; } = string.Empty;
    public int RouteCount { get; init; }
    public int ReadyCount { get; init; }
    public double AverageHealthScore { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Details { get; init; } = string.Empty;
    public string DisplayText => $"{CreatedUtc.ToLocalTime():dd.MM.yyyy HH:mm} • {Operation} • {RouteCount} маршрутов • {Status}";
}

public sealed class EnterpriseRecoveryAnalyticsService
{
    private readonly string _historyPath;

    public EnterpriseRecoveryAnalyticsService()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RailWorksStudio", "Analytics");
        _historyPath = Path.Combine(folder, "recovery-history.json");
    }

    public RecoveryAnalyticsSnapshot Calculate(IEnumerable<BatchRouteOperationItem> jobs)
    {
        var rows = jobs.ToArray();
        var selected = rows.Where(item => item.IsSelected).ToArray();
        var scope = selected.Length > 0 ? selected : rows;
        var ready = scope.Count(IsReady);
        var scored = scope.Where(item => item.HealthScore > 0).ToArray();
        var average = scored.Length == 0 ? 0d : scored.Average(item => item.HealthScore);
        var problematic = scored.OrderBy(item => item.HealthScore).FirstOrDefault()?.DisplayName ?? "—";
        var strategy = scope.Where(item => !string.IsNullOrWhiteSpace(item.Strategy) && item.Strategy != "Не оценено")
            .GroupBy(item => item.Strategy, StringComparer.CurrentCultureIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(group => group.Key)
            .FirstOrDefault() ?? "—";

        return new RecoveryAnalyticsSnapshot
        {
            TotalRoutes = rows.Length,
            SelectedRoutes = selected.Length,
            ReadyRoutes = ready,
            AttentionRoutes = Math.Max(0, scope.Length - ready),
            AverageHealthScore = average,
            ReadinessRate = scope.Length == 0 ? 0d : ready * 100d / scope.Length,
            MostProblematicRoute = problematic,
            DominantStrategy = strategy
        };
    }

    public RecoveryAnalyticsHistoryItem Record(string operation, IEnumerable<BatchRouteOperationItem> jobs, string status, string details)
    {
        var rows = jobs.ToArray();
        var snapshot = Calculate(rows);
        var item = new RecoveryAnalyticsHistoryItem
        {
            CreatedUtc = DateTime.UtcNow,
            Operation = operation,
            RouteCount = rows.Length,
            ReadyCount = snapshot.ReadyRoutes,
            AverageHealthScore = snapshot.AverageHealthScore,
            Status = status,
            Details = details
        };
        var history = LoadHistory().ToList();
        history.Insert(0, item);
        SaveHistory(history.Take(100));
        return item;
    }

    public IReadOnlyList<RecoveryAnalyticsHistoryItem> LoadHistory()
    {
        try
        {
            if (!File.Exists(_historyPath)) return Array.Empty<RecoveryAnalyticsHistoryItem>();
            return (JsonSerializer.Deserialize<List<RecoveryAnalyticsHistoryItem>>(File.ReadAllText(_historyPath))
                ?? new List<RecoveryAnalyticsHistoryItem>()).ToArray();
        }
        catch
        {
            return Array.Empty<RecoveryAnalyticsHistoryItem>();
        }
    }

    public void ClearHistory()
    {
        try
        {
            if (File.Exists(_historyPath)) File.Delete(_historyPath);
        }
        catch
        {
            // History cleanup must never interrupt the recovery workspace.
        }
    }

    public string ExportHtml(string filePath, IEnumerable<BatchRouteOperationItem> jobs)
    {
        var rows = jobs.ToArray();
        var snapshot = Calculate(rows);
        static string H(string value) => System.Net.WebUtility.HtmlEncode(value);
        var html = new StringBuilder();
        html.AppendLine("<!doctype html><html lang=\"ru\"><head><meta charset=\"utf-8\"><title>RailWorks Studio Recovery Analytics</title>");
        html.AppendLine("<style>body{font-family:Segoe UI,Arial;background:#0b1523;color:#e8eef7;margin:32px}h1{color:#76b7ff}.kpis{display:grid;grid-template-columns:repeat(4,1fr);gap:12px}.kpi{background:#101f31;border:1px solid #355272;border-radius:10px;padding:16px}.v{font-size:28px;font-weight:700;color:#7ee0a1}table{width:100%;border-collapse:collapse;margin-top:24px}th,td{padding:9px;border-bottom:1px solid #355272;text-align:left}th{color:#9fc8ff}.muted{color:#9aa9ba}</style></head><body>");
        html.AppendLine("<h1>Enterprise Reporting &amp; Recovery Analytics</h1>");
        html.AppendLine($"<p class=\"muted\">Создано {DateTime.Now:dd.MM.yyyy HH:mm:ss}</p><div class=\"kpis\">");
        html.AppendLine($"<div class=\"kpi\"><div>Маршрутов</div><div class=\"v\">{snapshot.SelectedRoutes}</div></div>");
        html.AppendLine($"<div class=\"kpi\"><div>Готовность</div><div class=\"v\">{snapshot.ReadinessRate:0}%</div></div>");
        html.AppendLine($"<div class=\"kpi\"><div>Средний Health</div><div class=\"v\">{snapshot.AverageHealthScore:0.0}%</div></div>");
        html.AppendLine($"<div class=\"kpi\"><div>Требуют внимания</div><div class=\"v\">{snapshot.AttentionRoutes}</div></div></div>");
        html.AppendLine($"<p><b>Наиболее проблемный маршрут:</b> {H(snapshot.MostProblematicRoute)}<br><b>Основная стратегия:</b> {H(snapshot.DominantStrategy)}</p>");
        html.AppendLine("<table><thead><tr><th>Маршрут</th><th>Health</th><th>Стратегия</th><th>Статус</th><th>Детали</th></tr></thead><tbody>");
        foreach (var row in rows)
            html.AppendLine($"<tr><td>{H(row.DisplayName)}</td><td>{row.HealthScore}%</td><td>{H(row.Strategy)}</td><td>{H(row.Status)}</td><td>{H(row.Detail)}</td></tr>");
        html.AppendLine("</tbody></table></body></html>");
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, html.ToString(), new UTF8Encoding(true));
        return filePath;
    }

    public string ExportCsv(string filePath, IEnumerable<BatchRouteOperationItem> jobs)
    {
        static string C(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var builder = new StringBuilder();
        builder.AppendLine("Route;Path;HealthScore;Strategy;Status;Detail");
        foreach (var row in jobs)
            builder.AppendLine(string.Join(";", C(row.DisplayName), C(row.FullPath), row.HealthScore.ToString(CultureInfo.InvariantCulture), C(row.Strategy), C(row.Status), C(row.Detail)));
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, builder.ToString(), new UTF8Encoding(true));
        return filePath;
    }

    private static bool IsReady(BatchRouteOperationItem item)
        => item.Status.Contains("Готов", StringComparison.OrdinalIgnoreCase);

    private void SaveHistory(IEnumerable<RecoveryAnalyticsHistoryItem> history)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_historyPath) ?? ".");
        File.WriteAllText(_historyPath, JsonSerializer.Serialize(history, new JsonSerializerOptions { WriteIndented = true }));
    }
}
