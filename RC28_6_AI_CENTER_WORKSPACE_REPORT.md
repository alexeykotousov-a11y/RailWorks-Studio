# RC28.6 — AI Center Workspace

## Цель

RC28.6 объединяет интеллектуальные функции RailWorks Studio в единую рабочую область **AI Центр**. Раздел больше не должен восприниматься как набор разрозненных кнопок или отдельных окон.

## Изменения в коде

- Добавлен `AiCenterWorkspaceService`.
- `MainWindow` получил отдельную отрисовку AI Center через `RenderAiCenterWorkspaceModules`.
- Рабочая область `ai-center` расширена до семи разделов:
  - AI Dashboard;
  - Recommendations;
  - Recovery Center;
  - Learning Center;
  - Knowledge Base;
  - Diagnostics;
  - Confidence.
- AI Center интегрирован в существующий `WorkspaceManagerNavigationService`.
- Версия приложения обновлена до `28.6.0.0`.

## Коммерческий результат

AI-модули теперь представлены как единая профессиональная рабочая среда внутри главного окна приложения. Это подготавливает проект к дальнейшему этапу RC28.7 — сохранение компоновки и docking/layout persistence.
