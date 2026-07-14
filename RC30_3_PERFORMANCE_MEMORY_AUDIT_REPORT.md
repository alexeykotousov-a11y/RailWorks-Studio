# RC30.3 — Performance & Memory Audit

## Цель этапа

RC30.3 добавляет отдельный слой контроля производительности и памяти в Release Readiness Audit без переписывания существующей навигации, Ribbon и рабочих областей.

## Реальные изменения в коде

- Добавлен `PerformanceMemoryAuditService`.
- Добавлены модели:
  - `PerformanceMemoryAuditContext`;
  - `PerformanceMemoryAuditSnapshot`;
  - `PerformanceMemoryAuditCheck`;
  - `PerformanceMemoryAuditSeverity`.
- `MainWindow.xaml.cs` получил интеграцию RC30.3:
  - поле `_performanceMemoryAudit`;
  - поле `_latestPerformanceMemoryAudit`;
  - метод `UpdatePerformanceMemoryAudit()`;
  - экспорт markdown-отчета в `%AppData%/RailWorksStudio/ReleaseReadiness/RC30_3_Performance_Memory_Audit.md`;
  - запись результата в `RuntimeDiagnosticsService`;
  - включение результата RC30.3 в общий текст Release Readiness.
- Обновлена версия приложения в `RailWorksStudio.App.csproj` до `30.3.0`.

## Что проверяет RC30.3

- Working Set процесса.
- Private Memory процесса.
- Managed Heap через `GC.GetTotalMemory(false)`.
- Количество видимых UI-элементов маршрутов, результатов и сценариев.
- Наличие активного режима больших данных.
- Состояние WPF-виртуализации из `PerformanceStabilityPassService`.
- Размер кэша Route Analysis Workspace.
- Размер кэша Scenario Analysis Workspace.
- Состояние фоновых операций и `CancellationTokenSource`.
- Размер истории Workspace Manager.
- Текущий активный Workspace.
- Согласованность входных показателей Release Readiness и Navigation Readiness.

## Принцип безопасности

Сервис работает в режиме read-only:

- не вызывает принудительный `GC.Collect()`;
- не останавливает фоновые операции;
- не меняет данные пользователя;
- не вмешивается в существующую бизнес-логику;
- только собирает диагностический snapshot и формирует отчет.

## Ожидаемый эффект

После RC30.3 проект получает основу для финального Release Readiness Dashboard, где можно будет отображать не только статус UI/Navigation/Architecture, но и состояние памяти, кэшей и фоновых операций.
