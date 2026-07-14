using System;
using System.Collections.Generic;

namespace RailWorksStudio.Core.Application.PredictiveRecovery;

public enum PredictiveRiskLevel
{
    Unknown = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum PredictiveAssetCriticality
{
    Unknown = 0,
    Cosmetic = 1,
    Low = 2,
    Medium = 3,
    High = 4,
    Critical = 5
}

public enum PredictiveRecoveryStatus
{
    NotStarted = 0,
    Ready = 1,
    Running = 2,
    Completed = 3,
    Cancelled = 4,
    Failed = 5
}

public sealed record PredictiveRecoveryRequest
{
    public string RoutePath { get; init; } = string.Empty;
    public string RouteName { get; init; } = string.Empty;
    public IReadOnlyList<string> MissingAssets { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> KnownProviders { get; init; } = Array.Empty<string>();
    public DateTime RequestedAtUtc { get; init; } = DateTime.UtcNow;
}

public sealed record PredictiveRecoveryFinding
{
    public string AssetPath { get; init; } = string.Empty;
    public string Provider { get; init; } = string.Empty;
    public string Product { get; init; } = string.Empty;
    public PredictiveAssetCriticality Criticality { get; init; } = PredictiveAssetCriticality.Unknown;
    public PredictiveRiskLevel RiskLevel { get; init; } = PredictiveRiskLevel.Unknown;
    public double Confidence { get; init; }
    public string Explanation { get; init; } = string.Empty;
}

public sealed record PredictiveRecoveryResult
{
    public static PredictiveRecoveryResult Empty { get; } = new();

    public Guid PredictionId { get; init; } = Guid.NewGuid();
    public string RoutePath { get; init; } = string.Empty;
    public string RouteName { get; init; } = string.Empty;
    public PredictiveRecoveryStatus Status { get; init; } = PredictiveRecoveryStatus.NotStarted;
    public PredictiveRiskLevel OverallRisk { get; init; } = PredictiveRiskLevel.Unknown;
    public double RecoveryProbability { get; init; }
    public double Confidence { get; init; }
    public IReadOnlyList<PredictiveRecoveryFinding> Findings { get; init; } = Array.Empty<PredictiveRecoveryFinding>();
    public IReadOnlyList<string> Recommendations { get; init; } = Array.Empty<string>();
    public DateTime GeneratedAtUtc { get; init; } = DateTime.UtcNow;
    public string EngineVersion { get; init; } = PredictiveRecoveryModule.Version;
    public string Summary { get; init; } = "Predictive Recovery Foundation готов к подключению анализаторов.";
}

public sealed record PredictiveRecoveryWorkspaceState
{
    public PredictiveRecoveryStatus Status { get; init; } = PredictiveRecoveryStatus.Ready;
    public string Title { get; init; } = "Predictive Recovery";
    public string Subtitle { get; init; } = "Фундамент прогнозирования подключён";
    public string ActiveRouteName { get; init; } = "Маршрут не выбран";
    public PredictiveRiskLevel RiskLevel { get; init; } = PredictiveRiskLevel.Unknown;
    public double RecoveryProbability { get; init; }
    public int FindingCount { get; init; }
    public bool IsReadOnlyFoundation { get; init; } = true;
}
