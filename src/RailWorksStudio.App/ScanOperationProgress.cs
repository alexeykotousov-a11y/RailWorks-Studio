using System;

namespace RailWorksStudio.App;

/// <summary>
/// RC26.4 UI-safe scan progress payload used by long-running commercial analysis operations.
/// It keeps the WPF layer informed without binding the application services to UI controls.
/// </summary>
public sealed record ScanOperationProgress(
    int Percent,
    string Step,
    string Stage,
    int ProcessedItems = 0,
    int TotalItems = 0)
{
    public int SafePercent => Math.Clamp(Percent, 0, 100);

    public string SafeStep => string.IsNullOrWhiteSpace(Step) ? "Working" : Step;

    public string SafeStage => string.IsNullOrWhiteSpace(Stage) ? "Operation in progress" : Stage;

    public string BuildStatusText(string routeName)
    {
        var safeRouteName = string.IsNullOrWhiteSpace(routeName) ? "selected route" : routeName;
        var itemText = TotalItems > 0
            ? $" • {ProcessedItems:N0}/{TotalItems:N0}"
            : ProcessedItems > 0
                ? $" • {ProcessedItems:N0} item(s)"
                : string.Empty;

        return $"{SafeStage} • {safeRouteName} • {SafeStep}{itemText}";
    }
}
