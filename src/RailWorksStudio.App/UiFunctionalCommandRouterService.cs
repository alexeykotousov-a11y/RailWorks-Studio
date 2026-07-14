using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class UiFunctionalCommandRouterService
{
    public IReadOnlyList<UiFunctionalCommandState> BuildStates(UiFunctionalCommandContext context)
    {
        var states = new List<UiFunctionalCommandState>
        {
            State("Маршруты", true, "Открывает библиотеку маршрутов, выбор папок и свойства выбранного маршрута."),
            State("Сканирование", context.HasRoutePath && !context.IsBusy, context.IsBusy ? "Ожидает завершения текущей операции." : context.HasRoutePath ? "Подключено к реальному сканеру маршрута." : "Ожидает корректную папку маршрута."),
            State("Отчеты", context.HasReportData && !context.IsBusy, context.HasReportData ? "Подключено к CSV/HTML экспорту результатов." : "Ожидает результаты сканирования."),
            State("AI-восстановление", (context.HasReportData || context.HasRecoveryData) && !context.IsBusy, context.HasReportData || context.HasRecoveryData ? "Подключено к построению рекомендаций и Intelligent Resolver." : "Ожидает результаты сканирования."),
            State("Библиотека", context.HasAssetsPath && !context.IsBusy, context.HasAssetsPath ? "Подключено к анализу Assets и библиотечного индекса." : "Ожидает папку RailWorks Assets."),
            State("Инструменты", context.HasRoutePath && context.HasAssetsPath && !context.IsBusy, context.HasRoutePath && context.HasAssetsPath ? "Подключено к оптимизации маршрута и пакетным операциям." : "Ожидает маршрут и Assets."),
            State("База данных", context.HasAssetsPath && !context.IsBusy, context.HasAssetsPath ? "Подключено к индексам объектов и анализу Provider/Product." : "Ожидает папку Assets."),
            State("Отмена", context.IsBusy, context.IsBusy ? "Доступна для текущей долгой операции." : "Долгая операция не выполняется."),
            State("Обновить", !context.IsBusy, "Перечитывает выбранный маршрут и обновляет рабочую область."),
            State("Настройки", !context.IsBusy, "Открывает коммерческое окно состояния сохранения рабочей области.")
        };

        return states;
    }

    public UiFunctionalCommandSnapshot BuildSnapshot(UiFunctionalCommandContext context)
    {
        var states = BuildStates(context);
        var connected = states.Count(x => x.IsConnected);
        var waiting = states.Count - connected;
        var summary = waiting == 0
            ? "RC27.5: основные команды подключены и готовы."
            : $"RC27.5: подключено {connected}, ожидают входные данные {waiting}.";

        return new UiFunctionalCommandSnapshot(connected, waiting, summary, string.Join("\n", states.Select(x => x.ToDisplayLine())));
    }

    public UiFunctionalCommandState? Find(IReadOnlyList<UiFunctionalCommandState> states, string commandName)
    {
        return states.FirstOrDefault(x => string.Equals(x.CommandName, commandName, StringComparison.OrdinalIgnoreCase));
    }

    private static UiFunctionalCommandState State(string name, bool connected, string detail)
    {
        return new UiFunctionalCommandState(name, connected, detail);
    }
}

public sealed record UiFunctionalCommandContext(bool IsBusy, bool HasRoutePath, bool HasAssetsPath, bool HasReportData, bool HasRecoveryData);

public sealed record UiFunctionalCommandState(string CommandName, bool IsConnected, string Detail)
{
    public string ToDisplayLine() => (IsConnected ? "✓ " : "• ") + CommandName + " — " + Detail;
}

public sealed record UiFunctionalCommandSnapshot(int ConnectedCommands, int WaitingCommands, string Summary, string Details);
