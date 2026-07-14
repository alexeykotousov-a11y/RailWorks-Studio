# RC29.1 — Route Analysis Real Data Integration

## Цель этапа

RC29.1 переводит рабочее пространство **Анализ маршрута** из статического каталога модулей в live-workspace, который показывает реальные данные выбранного маршрута.

## Что изменено

- Добавлен специальный рендеринг `route-analysis` внутри `RenderManagedWorkspace`.
- Route Analysis Workspace теперь использует существующий проверенный конвейер:
  - `AnalyzeRouteFolder`
  - `BuildRouteAnalysisInfo`
  - `RouteStructureAnalyzerService`
  - `RouteHealthSummaryService`
  - `RouteContentIntelligenceService`
  - `RouteAnalysisIntegrationService`
- Карточки рабочей области обновляются по выбранной папке маршрута из `RoutePathBox`.
- Поддержано повторное использование кеша `CachedRouteAnalysisWorkspace`.
- Если маршрут не выбран, рабочая область показывает безопасный режим ожидания, а не пустые данные.

## Новые live-карточки

- Route Overview
- KPI / Route Information
- Structure
- Route Health
- Content Intelligence
- Integrated Route Score
- Recommended Actions
- Route Workspace Binding

## Безопасность изменений

Этап не меняет существующий pipeline сканирования и не ломает legacy workspace. Новая логика подключена только к Workspace Framework и использует уже существующие сервисы анализа.

## Следующий этап

После проверки сборки логично перейти к **RC29.2 — Scenario Analysis Real Data Integration**.
