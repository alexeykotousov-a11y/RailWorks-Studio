# RC29.6 — Cross Workspace Integration

RC29.6 связывает основные рабочие области RailWorks Studio через единый контекст выбранного маршрута и сценария.

## Реализовано

- Добавлен `CrossWorkspaceIntegrationService`.
- Введен `CrossWorkspaceContextSnapshot` для передачи состояния между Route Analysis, Scenario Analysis, Database, Tools и AI Center.
- Рабочие области получают карточку **Cross Workspace Context**.
- Контекст включает выбранный маршрут, выбранный сценарий, путь маршрута, путь сценария и список связанных рабочих областей.
- Интеграция выполнена поверх существующего `WorkspaceManagerNavigationService` без открытия дополнительных окон.

## Назначение

Пользователь сможет переходить между разделами приложения без потери текущего маршрута и сценария. Это подготавливает RC30.x к полноценным сквозным сценариям работы: анализ маршрута → сценарии → база данных → инструменты → AI Center.

## Следующий этап

RC29.7 — Workspace Context Actions & Quick Links.
