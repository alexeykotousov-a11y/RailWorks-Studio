# RC24.5 — Commercial Resolution Workspace

## Цель
Добавлен коммерческий слой объединения результатов Intelligent Asset Resolution Platform перед подготовкой One Click Recovery.

## Что добавлено
- `CommercialResolutionWorkspaceService` в `RailWorksStudio.Core.Application`.
- `CommercialResolutionWorkspaceSummary` как единая модель состояния RC24.1–RC24.4.
- KPI-панель готовности по Missing Asset Resolution, Provider/Product Matching, Blueprint Candidate Engine, Rolling Stock Replacement и Dependency Validation.
- Provider/Product rows для коммерческой очереди восстановления пакетов.
- Blueprint rows для детальной проверки отсутствующих blueprint.
- Rolling Stock rows для безопасной проверки замен подвижного состава.
- Operator Queue для вывода критических, заблокированных и требующих ручной проверки решений.
- One Click Preparation Score — предварительная оценка готовности к RC24.6.

## Совместимость
- Не изменяет алгоритмы RC21–RC24.4.
- Не выполняет автоматическую замену файлов.
- Не использует WinUI/UWP API.
- Совместимо с классическим WPF и .NET 8.

## Следующий этап
RC24.6 — One Click Recovery Preparation.
