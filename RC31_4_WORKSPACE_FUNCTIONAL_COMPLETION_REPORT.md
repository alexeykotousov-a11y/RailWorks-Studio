# RC31.4 — Workspace Functional Completion

## Цель
Завершить функциональную активацию рабочих областей RailWorks Studio после RC31.1–RC31.3.

## Выполнено
- Добавлен `WorkspaceFunctionalCompletionService`.
- Для управляемых Workspace добавлена карточка `Действия рабочей области`.
- Подключены действия:
  - Обновить;
  - Анализ;
  - Экспорт;
  - Проверить;
  - переходы между Route Analysis, Scenario Analysis, AI Center, Database, Reports, Settings, Help.
- Для действий добавлены безопасные состояния `IsEnabled`:
  - анализ недоступен без выбранного маршрута;
  - экспорт учитывает наличие данных отчета или выбранного маршрута;
  - операции блокируются при активном busy-состоянии;
  - справка остается доступной.
- Добавлен статус выполнения последнего Workspace-действия.
- Обновлены диагностические сообщения RC31.4.
- Обновлены версии проекта до `31.4.0`.

## Измененные файлы
- `src/RailWorksStudio.App/MainWindow.xaml`
- `src/RailWorksStudio.App/MainWindow.xaml.cs`
- `src/RailWorksStudio.App/RailWorksStudio.App.csproj`
- `src/RailWorksStudio.App/WorkspaceFunctionalCompletionService.cs`

## Совместимость
Изменения выполнены поверх проверенной RC31.3 без изменения доменной архитектуры и без переноса legacy-областей.
