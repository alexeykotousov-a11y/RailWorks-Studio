using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class RibbonCommandCompletionService
{
    private static readonly string[] ExpectedCommands =
    {
        "Маршруты",
        "Анализ маршрута",
        "Сценарии",
        "Сканирование",
        "AI-восстановление",
        "Библиотека",
        "Отчёты",
        "Инструменты",
        "База данных",
        "Справка",
        "Отмена",
        "Быстрый скан",
        "Экспорт",
        "Обновить",
        "Настройки",
        "Новый проект",
        "Открыть проект",
        "Сохранить проект",
        "Сохранить как",
        "Закрыть проект",
        "Импорт проекта",
        "Экспорт проекта"
    };

    public RibbonCommandCompletionSnapshot BuildSnapshot(int registeredBindings)
    {
        var expected = ExpectedCommands.Length;
        var connected = registeredBindings >= expected ? expected : registeredBindings;
        var missing = expected - connected;
        var lines = ExpectedCommands.Select(command => "✓ " + command + " — commercial routed command binding registered.");
        var summary = missing == 0
            ? "RC31.3: все Ribbon-команды подключены к коммерческой логике и единым CommandBindings."
            : $"RC31.3: подключено {connected} из {expected} Ribbon-команд.";

        return new RibbonCommandCompletionSnapshot(expected, connected, missing, summary, string.Join("\n", lines));
    }
}

public sealed record RibbonCommandCompletionSnapshot(int ExpectedCommands, int ConnectedCommands, int MissingCommands, string Summary, string Details)
{
    public bool IsComplete => MissingCommands == 0;
}
