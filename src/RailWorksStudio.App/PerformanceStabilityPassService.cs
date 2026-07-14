using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace RailWorksStudio.App;

public sealed class PerformanceStabilityPassService
{
    public PerformanceStabilitySnapshot Apply(
        ListBox routesList,
        DataGrid resultsGrid,
        DataGrid scenarioGrid,
        int routeCount,
        int resultCount,
        int scenarioCount)
    {
        var optimizedAreas = 0;
        optimizedAreas += ConfigureSelector(routesList) ? 1 : 0;
        optimizedAreas += ConfigureGrid(resultsGrid) ? 1 : 0;
        optimizedAreas += ConfigureGrid(scenarioGrid) ? 1 : 0;

        var totalItems = Math.Max(0, routeCount) + Math.Max(0, resultCount) + Math.Max(0, scenarioCount);
        var largeDatasetMode = totalItems >= 750;

        return new PerformanceStabilitySnapshot(
            optimizedAreas,
            totalItems,
            largeDatasetMode,
            BuildSummary(optimizedAreas, totalItems, largeDatasetMode),
            BuildDetails(routeCount, resultCount, scenarioCount));
    }

    public int GetRecommendedUiBatchSize(int expectedItemCount)
    {
        if (expectedItemCount >= 10000)
        {
            return 80;
        }

        if (expectedItemCount >= 2500)
        {
            return 120;
        }

        return 180;
    }

    private static bool ConfigureSelector(ItemsControl control)
    {
        if (control == null)
        {
            return false;
        }

        VirtualizingPanel.SetIsVirtualizing(control, true);
        VirtualizingPanel.SetVirtualizationMode(control, VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(control, true);
        control.SetValue(VirtualizingPanel.CacheLengthUnitProperty, VirtualizationCacheLengthUnit.Item);
        control.SetValue(VirtualizingPanel.CacheLengthProperty, new VirtualizationCacheLength(1.0, 1.0));
        return true;
    }

    private static bool ConfigureGrid(DataGrid grid)
    {
        if (grid == null)
        {
            return false;
        }

        grid.EnableRowVirtualization = true;
        grid.EnableColumnVirtualization = true;
        grid.RowDetailsVisibilityMode = DataGridRowDetailsVisibilityMode.Collapsed;
        grid.HeadersVisibility = DataGridHeadersVisibility.Column;
        VirtualizingPanel.SetIsVirtualizing(grid, true);
        VirtualizingPanel.SetVirtualizationMode(grid, VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(grid, true);
        grid.SetValue(VirtualizingPanel.CacheLengthUnitProperty, VirtualizationCacheLengthUnit.Item);
        grid.SetValue(VirtualizingPanel.CacheLengthProperty, new VirtualizationCacheLength(1.0, 1.0));
        return true;
    }

    private static string BuildSummary(int optimizedAreas, int totalItems, bool largeDatasetMode)
    {
        var mode = largeDatasetMode ? "режим больших данных включен" : "стандартный режим";
        return $"RC27.8 • оптимизировано областей: {optimizedAreas}; элементов в UI: {totalItems:N0}; {mode}.";
    }

    private static string BuildDetails(int routeCount, int resultCount, int scenarioCount)
    {
        return "Включены виртуализация и Recycling для списков/таблиц. " +
               $"Маршруты: {Math.Max(0, routeCount):N0}; результаты: {Math.Max(0, resultCount):N0}; сценарии: {Math.Max(0, scenarioCount):N0}. " +
               "Цель: снизить нагрузку на WPF layout/render при больших маршрутах и не блокировать интерфейс лишними перерисовками.";
    }
}

public sealed record PerformanceStabilitySnapshot(
    int OptimizedAreaCount,
    int TotalVisibleItemCount,
    bool LargeDatasetMode,
    string Summary,
    string Details)
{
    public static PerformanceStabilitySnapshot Empty { get; } = new(
        0,
        0,
        false,
        "RC27.8 • оптимизация производительности еще не выполнена.",
        "Ожидается инициализация рабочих областей.");
}
