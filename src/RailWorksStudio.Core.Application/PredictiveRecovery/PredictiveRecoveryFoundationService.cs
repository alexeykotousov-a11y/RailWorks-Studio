using System;
using System.Threading;
using System.Threading.Tasks;

namespace RailWorksStudio.Core.Application.PredictiveRecovery;

/// <summary>
/// RC39.2.0 read-only foundation. It validates prediction requests and exposes
/// stable contracts for later risk, criticality and probability engines.
/// It never modifies routes, blueprints or recovery data.
/// </summary>
public sealed class PredictiveRecoveryFoundationService : IPredictiveRecoveryService
{
    public string EngineVersion => PredictiveRecoveryModule.Version;

    public PredictiveRecoveryWorkspaceState GetWorkspaceState() => new();

    public Task<PredictiveRecoveryResult> PredictAsync(
        PredictiveRecoveryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var routeName = string.IsNullOrWhiteSpace(request.RouteName)
            ? "Маршрут не выбран"
            : request.RouteName.Trim();

        var result = new PredictiveRecoveryResult
        {
            RoutePath = request.RoutePath?.Trim() ?? string.Empty,
            RouteName = routeName,
            Status = PredictiveRecoveryStatus.Ready,
            OverallRisk = PredictiveRiskLevel.Unknown,
            RecoveryProbability = 0,
            Confidence = 0,
            Summary = request.MissingAssets.Count == 0
                ? "Фундамент готов. Для прогноза требуются результаты анализа маршрута."
                : "Входные данные приняты. Анализ рисков будет подключён в RC39.2.1.",
            Recommendations = new[]
            {
                "Запустить анализ маршрута.",
                "Передать результаты зависимостей в Predictive Recovery Core.",
                "Не выполнять изменения до формирования проверенного плана восстановления."
            }
        };

        return Task.FromResult(result);
    }
}
