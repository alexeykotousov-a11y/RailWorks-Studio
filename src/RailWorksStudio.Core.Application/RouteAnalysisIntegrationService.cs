using System;

namespace RailWorksStudio.Core.Application;

public sealed class RouteAnalysisIntegrationService
{
    public RouteAnalysisIntegrationSummary Build(RouteStructureSummary structure, RouteHealthSummary health, RouteContentIntelligenceSummary content, bool fromCache)
    {
        if (!structure.IsValid && !health.IsValid && !content.IsValid)
        {
            return RouteAnalysisIntegrationSummary.Empty;
        }

        var integratedScore = CalculateIntegratedScore(structure, health, content);
        var status = DetermineStatus(integratedScore, health.Severity, structure.Status);
        var mode = fromCache ? "Read-only / cached" : "Read-only / live";
        var pipeline = BuildPipelineText(structure, health, content);
        var summary = $"Integrated route analysis • {status} • score {integratedScore}% • {pipeline}";

        return new RouteAnalysisIntegrationSummary(
            true,
            status,
            mode,
            integratedScore,
            pipeline,
            summary);
    }

    private static int CalculateIntegratedScore(RouteStructureSummary structure, RouteHealthSummary health, RouteContentIntelligenceSummary content)
    {
        var structureScore = structure.IsValid ? structure.CompletenessScore : 0;
        var healthScore = health.IsValid ? health.HealthScore : 0;
        var contentScore = content.IsValid ? content.ComplexityScore : 0;

        return Math.Clamp((int)Math.Round(structureScore * 0.40 + healthScore * 0.40 + contentScore * 0.20), 0, 100);
    }

    private static string DetermineStatus(int score, string healthSeverity, string structureStatus)
    {
        if (!string.IsNullOrWhiteSpace(healthSeverity) && healthSeverity.Equals("Critical", StringComparison.OrdinalIgnoreCase))
        {
            return "Critical review";
        }

        if (!string.IsNullOrWhiteSpace(structureStatus) && structureStatus.Contains("missing", StringComparison.OrdinalIgnoreCase))
        {
            return "Structure review";
        }

        if (score >= 85) return "Integrated OK";
        if (score >= 65) return "Ready with notes";
        if (score >= 40) return "Review recommended";
        return "Needs attention";
    }

    private static string BuildPipelineText(RouteStructureSummary structure, RouteHealthSummary health, RouteContentIntelligenceSummary content)
    {
        var structureText = structure.IsValid ? $"structure {structure.CompletenessScore}%" : "structure waiting";
        var healthText = health.IsValid ? $"health {health.HealthScore}%" : "health waiting";
        var contentText = content.IsValid ? $"content {content.ComplexityScore}%" : "content waiting";
        return $"{structureText} • {healthText} • {contentText}";
    }
}

public sealed record RouteAnalysisIntegrationSummary(
    bool IsValid,
    string Status,
    string Mode,
    int IntegratedScore,
    string PipelineText,
    string Summary)
{
    public static RouteAnalysisIntegrationSummary Empty { get; } = new(
        false,
        "Waiting for route",
        "Read-only / safe",
        0,
        "structure waiting • health waiting • content waiting",
        "Select a route to build the integrated route analysis workspace.");
}
