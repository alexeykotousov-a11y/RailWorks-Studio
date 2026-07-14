# RC31.2 — Workspace Functional Activation

## Цель
Активировать рабочие области RailWorks Studio через Ribbon и Workspace Manager, исключить пустые реакции и обеспечить понятное состояние для каждой ключевой команды.

## Реализовано

- Ribbon-команды продолжают использовать единую систему `RoutedUICommand` / `CommandBinding`, созданную в RC31.1.
- Команда **Библиотека** теперь открывает отдельную рабочую область `library`, а не перенаправляется в `database`.
- Команда **Отчёты** теперь открывает рабочую область `reports`; CSV-экспорт остается отдельным явным быстрым действием.
- Команда **Настройки** теперь открывает рабочую область `settings` без обязательного всплывающего окна.
- Workspace Manager синхронизирует активную рабочую область, историю переходов, статусную строку и панель аудита.
- Для активированной рабочей области обновляются:
  - `StatusAppStateText`;
  - `RecoverySessionStatusText`;
  - `WorkspaceActivationStatusText`;
  - `WorkspaceActivationDetailsText`.
- Левая навигация Commercial Workspace Framework автоматически включает новые Workspace.

## Новые Workspace

### library
Рабочая область библиотек RailWorks: корни Assets, Content\\Routes, установленные маршруты, обновление индекса и быстрый переход к выбранным папкам.

### reports
Рабочая область отчетов: CSV Results, Release Readiness, Navigation Audit, Diagnostics, Client Report и Export Queue.

### settings
Рабочая область настроек: состояние сессии, интерфейс, безопасность, диагностика, локализация и будущие профили.

## Измененные файлы

- `src/RailWorksStudio.App/MainWindow.xaml.cs`
- `src/RailWorksStudio.App/CommercialWorkspaceFrameworkService.cs`
- `ABOUT_RC31_2.txt`
- `RC31_2_WORKSPACE_FUNCTIONAL_ACTIVATION_REPORT.md`

## Совместимость

- Бизнес-логика сканирования маршрутов не изменялась.
- Существующие обработчики сканирования, экспорта, обновления и отмены сохранены.
- Legacy Workspace для маршрутов остается совместимым и открывается без переноса проверенных XAML-элементов.
- Commercial Workspace Overlay используется только для новых и модульных рабочих областей.

## Проверка сборки

В текущей среде отсутствует `.NET SDK`, поэтому локальная команда `dotnet build` недоступна. Изменения выполнены как компиляционно-безопасный C# patch: добавлены только строки, record-compatible определения и обработчики без изменения сигнатур существующих сервисов.
