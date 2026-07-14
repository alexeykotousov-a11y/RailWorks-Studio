using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class CommercialWorkspaceFrameworkService
{
    private readonly List<CommercialWorkspaceDefinition> _workspaces;

    public CommercialWorkspaceFrameworkService()
    {
        _workspaces = new List<CommercialWorkspaceDefinition>
        {
            new(
                "routes",
                "Маршруты",
                "Базовая рабочая область выбора маршрутов и папок RailWorks. В RC28.0 она остается совместимой с уже проверенным интерфейсом RC27.8.",
                "Маршруты открываются в существующей стабильной рабочей области без отдельного окна.",
                "Политика: legacy-safe. Существующие элементы выбора маршрута не переносятся, чтобы не нарушить проверенную сборку.",
                new[]
                {
                    new CommercialWorkspaceModule("Библиотека маршрутов", "Выбор папки Content\\Routes или конкретного маршрута.", "Совместимо с RC27.8"),
                    new CommercialWorkspaceModule("Ручные папки", "Поля Route, Assets и Library Roots остаются доступными слева.", "Активно"),
                    new CommercialWorkspaceModule("Быстрый скан", "Запускает существующий конвейер сканирования маршрута.", "Подключено")
                }),
            new(
                "route-analysis",
                "Анализ маршрута",
                "Единая область для структуры маршрута, состояния, содержимого, зависимостей, missing assets и AI-рекомендаций.",
                "Открыта рабочая область анализа маршрута RC29.1. Карточки наполняются реальными данными выбранного маршрута.",
                "Политика: single-window workspace. Анализ маршрута не должен открываться отдельным всплывающим окном; он занимает центральную область приложения.",
                new[]
                {
                    new CommercialWorkspaceModule("Обзор", "Название, путь, страна, автор, размер и базовая готовность маршрута.", "Live data RC29.1"),
                    new CommercialWorkspaceModule("Структура", "Scenarios, Networks, Scenery, Terrain, MixMap и Blueprints.", "Live data RC29.1"),
                    new CommercialWorkspaceModule("Состояние", "Readiness score, предупреждения и блокирующие факторы.", "Live data RC29.1"),
                    new CommercialWorkspaceModule("Missing Assets", "Список отсутствующих ассетов, провайдеров и кандидатов восстановления.", "Следующий слой RC29.x"),
                    new CommercialWorkspaceModule("Dependency Graph", "Граф зависимостей маршрута и критические цепочки.", "Следующий слой RC29.x"),
                    new CommercialWorkspaceModule("AI", "Коммерческие рекомендации по восстановлению и оптимизации маршрута.", "Готово к AI Center binding")
                }),
            new(
                "scenario-analysis",
                "Анализ сценариев",
                "Отдельная рабочая область внутри главного окна для списка сценариев, поездов, инструкций, расписания и ошибок.",
                "Открыта рабочая область анализа сценариев. Это не отдельное окно, а режим внутри главного интерфейса.",
                "Политика: task-specific workspace. Сценарии получают собственный экран, потому что их данные отличаются от анализа маршрута.",
                new[]
                {
                    new CommercialWorkspaceModule("Список сценариев", "Сценарии выбранного маршрута, тип, автор, длительность и сложность.", "Каркас готов"),
                    new CommercialWorkspaceModule("Структура сценария", "Consists, driver instructions, stop points, portals и маркеры.", "Подключается к ScenarioStructureAnalyzer"),
                    new CommercialWorkspaceModule("Состояние", "Ошибки, предупреждения, готовность сценария и рекомендации.", "Подключается к ScenarioHealthSummary"),
                    new CommercialWorkspaceModule("AI Traffic", "Проверка трафика, конфликтов расписания и тяжелых AI-составов.", "План RC28.2"),
                    new CommercialWorkspaceModule("Missing Assets", "Отдельная проверка объектов, нужных конкретному сценарию.", "План RC28.1"),
                    new CommercialWorkspaceModule("Журнал", "История анализа и экспорт отчета по сценарию.", "План RC28.2")
                }),
            new(
                "library",
                "Библиотека",
                "Рабочая область библиотек RailWorks: корни Assets, Content\\Routes, установленные маршруты и быстрый переход к выбранным папкам.",
                "Открыта рабочая область библиотеки. Ribbon больше не перенаправляет кнопку Библиотека в Базу данных.",
                "Политика: library hub. Команда Ribbon должна вести в отдельную рабочую область библиотек и не смешиваться с базой данных.",
                new[]
                {
                    new CommercialWorkspaceModule("Корни библиотек", "Управление списком папок Assets и дополнительных библиотек через существующее поле Library Roots.", "Активно"),
                    new CommercialWorkspaceModule("Установленные маршруты", "Отображение маршрутов с человекочитаемыми названиями после выбора Content\\Routes.", "Активно"),
                    new CommercialWorkspaceModule("Открыть папку", "Быстрый переход к выбранному маршруту или источнику ассета через существующие команды.", "Подключено"),
                    new CommercialWorkspaceModule("Обновление индекса", "Повторная загрузка библиотеки через команду Обновить/F5 без пустой реакции.", "Подключено"),
                    new CommercialWorkspaceModule("Покрытие Provider/Product", "Подготовка к сводке покрытия библиотек и отсутствующих продуктов.", "Готово к RC31.x"),
                    new CommercialWorkspaceModule("Импорт библиотек", "Безопасный вход для будущего импорта внешних списков библиотек.", "Зарезервировано")
                }),
            new(
                "database",
                "База данных",
                "Каталог маршрутов, подвижного состава, ассетов, провайдеров, blueprint-файлов и кэша.",
                "Открыта рабочая область базы данных. Она заменяет пустое действие кнопки понятным каталогом модулей.",
                "Политика: module catalog. Кнопка База данных открывает не диалог, а навигационный центр базы данных.",
                new[]
                {
                    new CommercialWorkspaceModule("Маршруты", "Индекс установленных маршрутов с человекочитаемыми названиями.", "План RC28.1"),
                    new CommercialWorkspaceModule("Подвижной состав", "Локомотивы, вагоны, consist-файлы и provider/product.", "План RC28.1"),
                    new CommercialWorkspaceModule("Ассеты", "Blueprint, GeoPcDx, TgPcDx, bin/xml и прочие зависимости.", "План RC28.1"),
                    new CommercialWorkspaceModule("Провайдеры", "Структура Assets по Provider/Product и статистика покрытия.", "План RC28.1"),
                    new CommercialWorkspaceModule("Кэш", "SQLite/локальные индексы, пересборка и диагностика.", "План RC28.2"),
                    new CommercialWorkspaceModule("Поиск", "Быстрый поиск ассетов и объектов по всей библиотеке.", "План RC28.2")
                }),
            new(
                "tools",
                "Инструменты",
                "Каталог служебных модулей: оптимизация, пакетирование, восстановление, валидация и диагностика.",
                "Открыта рабочая область инструментов. Это каталог модулей, а не выпадающее меню и не пустая кнопка.",
                "Политика: tool hub. Каждая карточка в дальнейшем открывает конкретный модуль внутри главного окна.",
                new[]
                {
                    new CommercialWorkspaceModule("Deep Scanner", "Глубокий скан маршрута и Assets.", "Подключено частично"),
                    new CommercialWorkspaceModule("Route Optimizer", "Подготовка безопасных рекомендаций по оптимизации маршрута.", "Существующий модуль"),
                    new CommercialWorkspaceModule("Package Builder", "Сборка пакетов отсутствующих ассетов и отчетов.", "Существующий модуль"),
                    new CommercialWorkspaceModule("Recovery Wizard", "Пошаговое восстановление недостающих зависимостей.", "Существующий модуль"),
                    new CommercialWorkspaceModule("Validation", "Проверка результата перед экспортом или восстановлением.", "План RC28.1"),
                    new CommercialWorkspaceModule("Diagnostics", "Журнал, ошибки, производительность и безопасность путей.", "Подключено")
                }),
            new(
                "ai-center",
                "AI Центр",
                "Единая рабочая область для AI-восстановления, обучения, рекомендаций, диагностики, confidence-оценок и базы знаний.",
                "Открыта рабочая область AI Центра RC28.6. AI-модули собраны в один навигационный экран без отдельных всплывающих окон.",
                "Политика: grouped intelligence. AI-функции отображаются как единая система: Dashboard → Recommendations → Recovery → Learning → Knowledge Base → Diagnostics → Confidence.",
                new[]
                {
                    new CommercialWorkspaceModule("AI Dashboard", "Сводка состояния интеллектуальных модулей, активных рекомендаций и готовности AI Recovery.", "RC28.6"),
                    new CommercialWorkspaceModule("Recommendations", "Коммерческие подсказки по маршрутам, сценариям, missing assets и качеству восстановления.", "RC28.6"),
                    new CommercialWorkspaceModule("Recovery Center", "Подбор кандидатов восстановления, rolling stock replacement и безопасный план действий.", "RC28.6"),
                    new CommercialWorkspaceModule("Learning Center", "Обучение на подтвержденных решениях пользователя и повторяемых паттернах восстановления.", "RC28.6"),
                    new CommercialWorkspaceModule("Knowledge Base", "База знаний восстановлений, типовых решений и истории успешных рекомендаций.", "RC28.6"),
                    new CommercialWorkspaceModule("Diagnostics", "Журнал AI-анализа, предупреждений, отказов Safety Gate и пользовательской диагностики.", "RC28.6"),
                    new CommercialWorkspaceModule("Confidence", "Оценка уверенности, риска автоматического действия и качества кандидатов восстановления.", "RC28.6")
                }),
            new(
                "reports",
                "Отчёты",
                "Рабочая область отчетов: CSV-экспорт, клиентские сводки, readiness-аудиты и диагностические markdown-отчеты.",
                "Открыта рабочая область отчетов. Экспорт доступен как отдельное быстрое действие после появления данных сканирования.",
                "Политика: explicit report workspace. Нажатие Ribbon открывает область отчетов, а не запускает неожиданный экспорт без контекста.",
                new[]
                {
                    new CommercialWorkspaceModule("CSV Results", "Экспорт таблицы missing assets через существующий безопасный обработчик.", "Подключено"),
                    new CommercialWorkspaceModule("Release Readiness", "Сводка RC30/RC31 readiness и финального gate.", "Активно"),
                    new CommercialWorkspaceModule("Navigation Audit", "Отчет по Workspace Manager, истории переходов и привязкам Ribbon.", "Активно"),
                    new CommercialWorkspaceModule("Diagnostics", "Пользовательская диагностика запуска, ошибок и долгих операций.", "Активно"),
                    new CommercialWorkspaceModule("Client Report", "Коммерческий отчет для передачи пользователю/клиенту.", "Готово к RC31.x"),
                    new CommercialWorkspaceModule("Export Queue", "Единая очередь будущих экспортов PDF/JSON/CSV.", "Зарезервировано")
                }),
            new(
                "settings",
                "Настройки",
                "Рабочая область настроек: состояние сессии, сохранение путей, параметры интерфейса и безопасные пользовательские действия.",
                "Открыта рабочая область настроек. Текущее сохранение рабочей области остается совместимым с RC26.6.",
                "Политика: non-destructive settings. Ribbon показывает настройки и текущее состояние без изменения данных проекта.",
                new[]
                {
                    new CommercialWorkspaceModule("Сессия", "Сохраняются выбранный маршрут, Assets, Library Roots, размер и положение окна.", "Активно"),
                    new CommercialWorkspaceModule("Интерфейс", "Коммерческая темная тема и текущие Ribbon-команды.", "Активно"),
                    new CommercialWorkspaceModule("Безопасность", "Проверка путей и защита от недоступных файловых операций.", "Активно"),
                    new CommercialWorkspaceModule("Диагностика", "Сводка RuntimeDiagnosticsService и состояние readiness gate.", "Активно"),
                    new CommercialWorkspaceModule("Локализация", "Русский пакет активен; подготовлены en/de/es словари.", "Активно"),
                    new CommercialWorkspaceModule("Профили", "Будущие пользовательские профили Workspace и Ribbon.", "Зарезервировано")
                }),
            new(
                "help",
                "Справка",
                "Справочная область с картой интерфейса, назначением разделов и диагностикой текущей сборки.",
                "Открыта рабочая область справки. Подробное системное окно справки остается доступным через текущий обработчик.",
                "Политика: explainable UX. Пользователь должен понимать, что делает каждая вкладка Ribbon.",
                new[]
                {
                    new CommercialWorkspaceModule("Карта интерфейса", "Описание рабочих областей и логики Ribbon.", "Каркас готов"),
                    new CommercialWorkspaceModule("Горячие действия", "Сканирование, экспорт, отмена и обновление.", "План RC28.1"),
                    new CommercialWorkspaceModule("Диагностика", "Состояние запуска, ошибки и readiness gate.", "Существующий модуль")
                })
        };
    }

    public IReadOnlyList<CommercialWorkspaceDefinition> GetWorkspaces() => _workspaces;

    public CommercialWorkspaceDefinition? GetWorkspace(string id) =>
        _workspaces.FirstOrDefault(w => w.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

public sealed record CommercialWorkspaceDefinition(
    string Id,
    string Title,
    string Description,
    string StatusMessage,
    string NavigationPolicy,
    IReadOnlyList<CommercialWorkspaceModule> Modules);

public sealed record CommercialWorkspaceModule(string Title, string Description, string State);
