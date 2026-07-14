using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RailWorksStudio.App;

/// <summary>
/// RC27.3 commercial localization layer.
/// Applies the default Russian language pack over the existing WPF shell without
/// touching scanner, recovery or Train Simulator domain logic. The pack is intentionally
/// centralized so future language packs can reuse the same UI traversal pipeline.
/// </summary>
public static class RussianLocalizationPack
{
    public const string CultureName = "ru-RU";
    public const string DisplayName = "Русский";

    private static readonly Dictionary<string, string> Ui = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RailWorks Studio Pro • RC27.3 UI Command Audit"] = "RailWorks Studio Pro • RC27.3 Аудит команд интерфейса",
        ["Commercial Workspace"] = "Коммерческая рабочая область",
        ["Navigation"] = "Навигация",
        ["Routes"] = "Маршруты",
        ["Scan"] = "Сканирование",
        ["AI Recovery"] = "AI-восстановление",
        ["Library"] = "Библиотека",
        ["Reports"] = "Отчёты",
        ["Tools"] = "Инструменты",
        ["Database"] = "База данных",
        ["Help"] = "Справка",
        ["Cancel"] = "Отмена",
        ["Quick Scan"] = "Быстрый скан",
        ["Stop"] = "Стоп",
        ["Export"] = "Экспорт",
        ["Refresh"] = "Обновить",
        ["Settings"] = "Настройки",
        ["ROUTES LIBRARY"] = "БИБЛИОТЕКА МАРШРУТОВ",
        ["Search routes..."] = "Поиск маршрутов...",
        ["All Countries  ˅"] = "Все страны  ˅",
        ["All Authors  ˅"] = "Все авторы  ˅",
        ["Manual folders"] = "Папки вручную",
        ["Route folder"] = "Папка маршрута",
        ["Assets folder"] = "Папка Assets",
        ["Library roots"] = "Корни библиотеки",
        ["Open Folder"] = "Открыть папку",
        ["Copy Path"] = "Копировать путь",
        ["Rescan"] = "Пересканировать",
        ["Properties"] = "Свойства",
        ["No route selected"] = "Маршрут не выбран",
        ["INSTALLED"] = "УСТАНОВЛЕНО",
        ["MISSING"] = "ОТСУТСТВУЕТ",
        ["PROBLEMS"] = "ПРОБЛЕМЫ",
        ["RESTORED"] = "ВОССТАНОВЛЕНО",
        ["Indexed assets"] = "Проиндексированные объекты",
        ["Missing assets"] = "Отсутствующие объекты",
        ["Issues"] = "Проблемы",
        ["Recovery"] = "Восстановление",
        ["  • waiting for scan"] = "  • ожидание сканирования",
        ["  • no scan data"] = "  • нет данных сканирования",
        ["  • no actions yet"] = "  • действий пока нет",
        ["ROUTE ANALYSIS WORKSPACE"] = "РАБОЧАЯ ОБЛАСТЬ АНАЛИЗА МАРШРУТА",
        ["RC21.8 FREEZE"] = "RC21.8 ЗАФИКСИРОВАНО",
        ["ROUTE"] = "МАРШРУТ",
        ["Route information"] = "Информация о маршруте",
        ["Select a Train Simulator route to read metadata, route size and content counters."] = "Выберите маршрут Train Simulator, чтобы прочитать метаданные, размер и счётчики содержимого.",
        ["Waiting for route"] = "Ожидание маршрута",
        ["Author"] = "Автор",
        ["Country"] = "Страна",
        ["Version"] = "Версия",
        ["Provider"] = "Provider",
        ["Product"] = "Product",
        ["Blueprint"] = "Blueprint",
        ["Type"] = "Тип",
        ["Status"] = "Статус",
        ["Confidence"] = "Уверенность",
        ["Recommendation"] = "Рекомендация",
        ["Source"] = "Источник",
        ["Score"] = "Оценка",
        ["Risk"] = "Риск",
        ["Action"] = "Действие",
        ["SCENARIO INFORMATION CENTER"] = "ИНФОРМАЦИОННЫЙ ЦЕНТР СЦЕНАРИЕВ",
        ["SCENARIO STRUCTURE ANALYZER"] = "АНАЛИЗАТОР СТРУКТУРЫ СЦЕНАРИЯ",
        ["SCENARIO HEALTH SUMMARY"] = "СВОДКА СОСТОЯНИЯ СЦЕНАРИЯ",
        ["SCENARIO CONTENT INTELLIGENCE"] = "ИНТЕЛЛЕКТУАЛЬНЫЙ АНАЛИЗ СОДЕРЖИМОГО СЦЕНАРИЯ",
        ["Select a scenario to calculate its health summary."] = "Выберите сценарий для расчёта сводки состояния.",
        ["Select a scenario to calculate content intelligence."] = "Выберите сценарий для анализа содержимого.",
        ["Select a scenario from the list to display its information."] = "Выберите сценарий из списка, чтобы показать информацию о нём.",
        ["Waiting for scenario"] = "Ожидание сценария",
        ["Description"] = "Описание",
        ["Path"] = "Путь",
        ["Name"] = "Название",
        ["GUID"] = "GUID",
        ["Size"] = "Размер",
        ["Files"] = "Файлы",
        ["Folders"] = "Папки",
        ["Scenarios"] = "Сценарии",
        ["Passed"] = "Пройдено",
        ["Metadata"] = "Метаданные",
        ["Data"] = "Данные",
        ["Preview"] = "Предпросмотр",
        ["Large files"] = "Крупные файлы",
        ["Temp files"] = "Временные файлы",
        ["TS load"] = "Нагрузка TS",
        ["Load score"] = "Оценка нагрузки",
        ["Profile"] = "Профиль",
        ["Analysis time"] = "Время анализа",
        ["Train signals"] = "Сигналы поездов",
        ["AI signals"] = "AI-сигналы",
        ["Instructions"] = "Инструкции",
        ["Stops"] = "Остановки",
        ["Traffic"] = "Трафик",
        ["Operations"] = "Операции",
        ["File groups"] = "Группы файлов",
        ["SCAN PROGRESS WORKSPACE"] = "ПРОГРЕСС СКАНИРОВАНИЯ",
        ["Prepared placeholder for real route scanning progress"] = "Подготовленная панель прогресса реального сканирования маршрута",
        ["Elapsed: 00:00:00"] = "Прошло: 00:00:00",
        ["Remaining: --:--"] = "Осталось: --:--",
        ["Current Step: Ready for scanning"] = "Текущий шаг: готово к сканированию",
        ["Stage 0 / 5"] = "Этап 0 / 5",
        ["Read RouteProperties"] = "Чтение RouteProperties",
        ["Scan Assets"] = "Сканирование Assets",
        ["Resolve Dependencies"] = "Разрешение зависимостей",
        ["Search Library"] = "Поиск в библиотеке",
        ["Finalize Results"] = "Финализация результатов",
        ["AI RECOVERY ASSISTANT"] = "AI-АССИСТЕНТ ВОССТАНОВЛЕНИЯ",
        ["Commercial recovery cockpit"] = "Коммерческая панель восстановления",
        ["Ready • Real Routes Workspace"] = "Готово • Реальная рабочая область маршрутов",
        ["Awaiting scan data and recovery candidates"] = "Ожидание данных сканирования и кандидатов восстановления",
        ["Missing"] = "Отсутствует",
        ["Plans"] = "Планы",
        ["High"] = "Высокая",
        ["Review"] = "Проверка",
        ["Low confidence: 0"] = "Низкая уверенность: 0",
        ["Validation: 0 / 0 / 0"] = "Проверка: 0 / 0 / 0",
        ["Auto readiness: 0%"] = "Готовность авто: 0%",
        ["Ready"] = "Готово",
        ["Starting"] = "Запуск",
        ["Select route folder"] = "Выберите папку маршрута",
        ["Route selected"] = "Маршрут выбран",
        ["Scan results ready"] = "Результаты сканирования готовы",
        ["Recovery data ready"] = "Данные восстановления готовы",
        ["Ready for scanning"] = "Готово к сканированию",
        ["Commercial Release Candidate"] = "Кандидат в коммерческий релиз",
        ["Select Train Simulator route folder or Content\\Routes folder"] = "Выберите папку маршрута Train Simulator или папку Content\\Routes"
    };

    public static string Translate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text ?? string.Empty;
        }

        var value = text.Trim();
        return Ui.TryGetValue(value, out var translated) ? PreserveOuterWhitespace(text, translated) : text;
    }

    public static void ApplyTo(Window window)
    {
        if (window == null)
        {
            return;
        }

        try
        {
            window.Language = System.Windows.Markup.XmlLanguage.GetLanguage(CultureName);
            window.Title = Translate(window.Title);
            ApplyToDependencyObject(window, new HashSet<DependencyObject>(ReferenceEqualityComparer.Instance));
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException("Localization", ex);
        }
    }

    private static void ApplyToDependencyObject(DependencyObject root, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(root))
        {
            return;
        }

        try
        {
            ApplyToSingle(root);
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException("LocalizationItem", ex);
        }

        try
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root))
            {
                if (child is DependencyObject dependencyChild)
                {
                    ApplyToDependencyObject(dependencyChild, visited);
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException)
        {
            RuntimeDiagnosticsService.RecordWarning("Localization", ex.Message);
        }

        int visualChildren;
        try
        {
            visualChildren = VisualTreeHelper.GetChildrenCount(root);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            RuntimeDiagnosticsService.RecordWarning("Localization", ex.Message);
            return;
        }

        for (var i = 0; i < visualChildren; i++)
        {
            try
            {
                ApplyToDependencyObject(VisualTreeHelper.GetChild(root, i), visited);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                RuntimeDiagnosticsService.RecordWarning("Localization", ex.Message);
            }
        }
    }

    private static void ApplyToSingle(DependencyObject item)
    {
        switch (item)
        {
            case TextBlock textBlock when !string.IsNullOrWhiteSpace(textBlock.Text):
                textBlock.Text = Translate(textBlock.Text);
                break;
            case ContentControl contentControl when contentControl.Content is string content:
                contentControl.Content = Translate(content);
                break;
            case HeaderedContentControl headeredContentControl when headeredContentControl.Header is string headerContent:
                headeredContentControl.Header = Translate(headerContent);
                break;
            case HeaderedItemsControl headeredItemsControl when headeredItemsControl.Header is string headerItems:
                headeredItemsControl.Header = Translate(headerItems);
                break;
            case ToolTip toolTip when toolTip.Content is string tooltip:
                toolTip.Content = Translate(tooltip);
                break;
            case DataGrid dataGrid:
                foreach (var column in dataGrid.Columns)
                {
                    if (column.Header is string columnHeader)
                    {
                        column.Header = Translate(columnHeader);
                    }
                }
                break;
        }

        if (item is FrameworkElement element && element.ToolTip is string tooltipText)
        {
            element.ToolTip = Translate(tooltipText);
        }
    }

    private static string PreserveOuterWhitespace(string source, string translated)
    {
        var prefixLength = source.Length - source.TrimStart().Length;
        var suffixLength = source.Length - source.TrimEnd().Length;
        return source[..prefixLength] + translated + source[(source.Length - suffixLength)..];
    }
}
