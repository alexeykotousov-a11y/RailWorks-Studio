# RC31.5 — Commercial Workflow Integration

## Цель

Завершить связку коммерческого пользовательского сценария RailWorks Studio между Ribbon, Workspace Manager, Route Analysis, Scenario Analysis, AI Center, Database, Tools и Reports.

## Выполнено

- Добавлен `CommercialWorkflowIntegrationService`.
- Создан единый workflow: `Routes → Route Analysis → Scenario Analysis → AI Center → Database → Tools → Reports`.
- Добавлен `CommercialWorkflowSnapshot` с состоянием маршрута, сценария, отчетов, busy-state и процента готовности.
- В Workspace добавлена карточка `Commercial Workflow`.
- Workflow показывает текущий шаг, следующий шаг, готовность и состояние каждого этапа.
- Сохранена интеграция с существующим `CrossWorkspaceIntegrationService`.
- `StatusText`, `RecoverySessionStatusText` и `WorkspaceActivationDetailsText` теперь получают сведения о workflow.
- Внутренние действия Workspace обновляют workflow-status после выполнения.
- Завершение сканирования маршрута обновляет коммерческий workflow.
- Версия приложения обновлена до `31.5.0`.

## Архитектурный принцип

RC31.5 не заменяет существующие рабочие области и не ломает проверенный UI. Новый слой работает как безопасная orchestration-надстройка над уже стабильными сервисами RC28–RC31.

## Результат

RailWorks Studio получил единый коммерческий поток работы: пользователь выбирает маршрут, переходит к анализу, сценариям, AI, базе, инструментам и отчетам без потери контекста выбранного маршрута.
