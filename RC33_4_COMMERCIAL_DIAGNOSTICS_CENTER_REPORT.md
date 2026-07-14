# RC33.4 — Commercial Diagnostics Center

## Цель этапа

RC33.4 добавляет коммерческий диагностический слой перед финальной заморозкой Release Candidate. Этап направлен на проверку состояния приложения, рабочих пространств, долгих операций, памяти, журналирования и готовности к RC33.5.

## Реальные изменения в коде

### Новый сервис

Добавлен файл:

`src/RailWorksStudio.App/CommercialDiagnosticsCenterService.cs`

Сервис выполняет read-only диагностику без привязки к конкретному UI-элементу и без блокировки WPF-интерфейса.

### Что анализируется

- состояние runtime-процесса;
- working set и managed memory;
- доступность рабочих пространств;
- наличие активного workspace;
- состояние долгих операций;
- наличие отмены долгих операций;
- состояние последней операции;
- готовность release-readiness audit;
- подтверждение performance polish;
- доступность диагностического журнала.

### Новые модели

Добавлены типы:

- `CommercialDiagnosticsContext`;
- `CommercialDiagnosticsSnapshot`;
- `CommercialDiagnosticsAdvice`;
- `CommercialDiagnosticsCheck`;
- `CommercialDiagnosticsSeverity`.

### Экспорт диагностики

Сервис умеет экспортировать Markdown-отчёт в пользовательскую папку:

`%APPDATA%/RailWorksStudio/DiagnosticsCenter/RC33_4_Commercial_Diagnostics_Center.md`

### Строка статуса

Добавлен метод `BuildStatusLine(...)`, который формирует короткий статус для будущего вывода в status bar или diagnostics workspace:

`Diagnostics Center: READY/WARNINGS/BLOCKED • Score ...`

## Версия проекта

`RailWorksStudio.App.csproj` обновлён до:

- Version: `33.4.0`
- AssemblyVersion: `33.4.0.0`
- FileVersion: `33.4.0.0`
- InformationalVersion: `RC33.4 Commercial Diagnostics Center`

## Риск изменений

Риск низкий:

- существующий XAML не изменялся;
- существующие обработчики Ribbon не затронуты;
- существующие workspace-связи не переподключались;
- новый сервис изолирован и не ломает текущую архитектуру;
- диагностика не должна падать вместе с UI.

## Проверка после сборки

Рекомендуемая проверка:

1. Clean Solution.
2. Rebuild Solution.
3. Запуск приложения.
4. Проверить открытие главного окна.
5. Проверить переключение основных Workspace.
6. Проверить отсутствие регрессий в Ribbon-командах.

## Следующий этап

После успешной сборки RC33.4 логичный следующий этап:

`RC33.5 — Release Candidate Freeze`
