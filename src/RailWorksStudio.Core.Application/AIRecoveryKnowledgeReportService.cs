using System.Text;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeReportService
{
    private readonly AIRecoveryKnowledgeDashboardService _dashboardService;

    public AIRecoveryKnowledgeReportService(AIRecoveryKnowledgeDashboardService dashboardService)
    {
        _dashboardService = dashboardService ?? throw new ArgumentNullException(nameof(dashboardService));
    }

    public AIRecoveryKnowledgeReport CreateReport()
    {
        var dashboard = _dashboardService.BuildDashboard();
        var report = new AIRecoveryKnowledgeReport
        {
            CreatedAtUtc = DateTime.UtcNow,
            Dashboard = dashboard,
            PlainText = BuildPlainText(dashboard)
        };

        report.JsonText = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        return report;
    }

    public void SaveReport(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("Report directory path is required.", nameof(directoryPath));

        Directory.CreateDirectory(directoryPath);
        var report = CreateReport();
        File.WriteAllText(Path.Combine(directoryPath, "AI_Knowledge_Report.txt"), report.PlainText, Encoding.UTF8);
        File.WriteAllText(Path.Combine(directoryPath, "AI_Knowledge_Report.json"), report.JsonText, Encoding.UTF8);
    }

    private static string BuildPlainText(AIRecoveryKnowledgeDashboard dashboard)
    {
        var builder = new StringBuilder();
        builder.AppendLine("AI RECOVERY KNOWLEDGE DATABASE REPORT");
        builder.AppendLine($"Created UTC: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine();
        builder.AppendLine(dashboard.SummaryText);
        builder.AppendLine();
        builder.AppendLine("FREQUENT MISSING ASSETS");
        foreach (var item in dashboard.FrequentMissingAssets)
            builder.AppendLine("- " + item);
        builder.AppendLine();
        builder.AppendLine("BEST PROVIDERS");
        foreach (var item in dashboard.BestProviders)
            builder.AppendLine("- " + item);
        builder.AppendLine();
        builder.AppendLine("TOP KNOWN FIXES");
        foreach (var item in dashboard.TopKnownFixes)
            builder.AppendLine($"- {item.MissingAssetPath} -> {item.ResolvedAssetPath} | {item.Status} | {item.ConfidenceText} | {item.SourceProvider}");
        return builder.ToString();
    }
}
