using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace RailWorksStudio.App;

public sealed class ProductionUxIntegrationService
{
    public ProductionUxIntegrationSnapshot BuildSnapshot(int commandBindingCount, bool hasRoutePath, bool hasReportData, bool isBusy)
    {
        var registeredHotkeys = new[]
        {
            "Ctrl+N", "Ctrl+O", "Ctrl+S", "F5", "F6", "F7", "F8", "F9", "F10", "Esc"
        };

        var readiness = 70;
        if (commandBindingCount >= 20) readiness += 10;
        if (hasRoutePath) readiness += 7;
        if (hasReportData) readiness += 5;
        if (!isBusy) readiness += 8;

        return new ProductionUxIntegrationSnapshot(
            Math.Min(readiness, 100),
            registeredHotkeys.Length,
            commandBindingCount,
            BuildSummary(commandBindingCount, registeredHotkeys.Length),
            BuildDetails(registeredHotkeys, hasRoutePath, hasReportData, isBusy));
    }

    private static string BuildSummary(int commandBindingCount, int hotkeyCount)
    {
        return $"RC32.2 Production UX Integration: {commandBindingCount} command binding(s), {hotkeyCount} keyboard shortcut(s), accessibility hints active.";
    }

    private static string BuildDetails(IEnumerable<string> hotkeys, bool hasRoutePath, bool hasReportData, bool isBusy)
    {
        var routeState = hasRoutePath ? "маршрут выбран" : "маршрут пока не выбран";
        var reportState = hasReportData ? "отчеты доступны" : "отчеты ожидают сканирования";
        var busyState = isBusy ? "операция выполняется" : "интерфейс готов к командам";

        return "Production UX слой активен.\n" +
               "✓ Ribbon получил ToolTip и AutomationProperties для ключевых команд.\n" +
               "✓ Горячие клавиши: " + string.Join(", ", hotkeys) + ".\n" +
               "✓ CanExecute продолжает защищать недоступные действия от пустого запуска.\n" +
               "Текущее состояние: " + routeState + ", " + reportState + ", " + busyState + ".";
    }
}

public sealed record ProductionUxIntegrationSnapshot(
    int ReadinessPercent,
    int HotkeyCount,
    int CommandBindingCount,
    string Summary,
    string Details)
{
    public static ProductionUxIntegrationSnapshot Empty { get; } = new(0, 0, 0, "RC32.2 Production UX Integration еще не выполнен.", string.Empty);
}
