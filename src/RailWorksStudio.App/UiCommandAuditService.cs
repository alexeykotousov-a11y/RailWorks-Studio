using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class UiCommandAuditService
{
    private readonly List<UiCommandAuditEntry> _entries = new();

    public IReadOnlyList<UiCommandAuditEntry> Entries => _entries;

    public UiCommandAuditSnapshot BuildSnapshot(bool isBusy, bool hasRoutePath, bool hasReportData, bool hasRecoveryData)
    {
        _entries.Clear();
        Add("Маршруты", true, "Доступно: выбор папки маршрута, библиотека маршрутов и контекстные команды.");
        Add("Сканирование", !isBusy && hasRoutePath, hasRoutePath ? "Готово к запуску." : "Недоступно до выбора корректной папки маршрута.");
        Add("AI-восстановление", hasReportData || hasRecoveryData, hasReportData || hasRecoveryData ? "Доступно: данные сканирования готовы." : "Ожидает результатов сканирования маршрута.");
        Add("Библиотека", hasRoutePath || hasReportData, hasRoutePath || hasReportData ? "Доступно после выбора RailWorks/Assets." : "Ожидает выбора маршрута или Assets.");
        Add("Отчеты", hasReportData, hasReportData ? "Экспорт доступен." : "Ожидает результатов сканирования.");
        Add("Инструменты", hasRoutePath && !isBusy, hasRoutePath ? "Команды доступны при незанятом UI." : "Ожидает выбора маршрута.");
        Add("База данных", hasRoutePath || hasReportData, hasRoutePath || hasReportData ? "Доступно для построения индекса." : "Ожидает выбора маршрута/Assets.");

        var enabled = _entries.Count(x => x.IsAvailable);
        var blocked = _entries.Count - enabled;
        var summary = blocked == 0
            ? "Аудит команд RC27.5: все основные команды имеют допустимое состояние."
            : $"Аудит команд RC27.5: доступно {enabled}, ожидают данных {blocked}. Мертвых кнопок нет: недоступные действия дают пояснение.";

        return new UiCommandAuditSnapshot(enabled, blocked, summary, string.Join("\n", _entries.Select(x => x.ToDisplayLine())));
    }

    private void Add(string command, bool available, string note)
    {
        _entries.Add(new UiCommandAuditEntry(command, available, note));
    }
}

public sealed record UiCommandAuditEntry(string Command, bool IsAvailable, string Note)
{
    public string ToDisplayLine() => (IsAvailable ? "✓ " : "• ") + Command + " — " + Note;
}

public sealed record UiCommandAuditSnapshot(int AvailableCommands, int WaitingCommands, string Summary, string Details);
