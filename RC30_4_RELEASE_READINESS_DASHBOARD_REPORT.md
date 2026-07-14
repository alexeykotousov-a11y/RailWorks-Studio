# RC30.4 — Release Readiness Dashboard

## Цель этапа
RC30.4 добавляет единый слой коммерческой оценки готовности релиза RailWorks Studio.

## Реальные изменения в коде
- Добавлен `ReleaseReadinessDashboardService`.
- Добавлены модели:
  - `ReleaseReadinessDashboardContext`;
  - `ReleaseReadinessDashboardSnapshot`;
  - `ReleaseReadinessDashboardModule`;
  - `ReleaseReadinessDashboardStatus`.
- `MainWindow.xaml.cs` подключает новый dashboard к существующему release readiness flow.
- Dashboard агрегирует результаты:
  - Build Health / runtime readiness;
  - Architecture Audit RC30.0;
  - UI & Ribbon Audit RC30.1;
  - Navigation & Workspace Audit RC30.2;
  - Performance & Memory Audit RC30.3;
  - Localization readiness;
  - AI Center readiness;
  - Database readiness.
- Добавлен экспорт runtime-отчета в `%AppData%/RailWorksStudio/ReleaseReadiness/RC30_4_Release_Readiness_Dashboard.md`.
- Версия приложения обновлена до `30.4.0`.

## Принцип реализации
Dashboard реализован как read-only слой. Он не изменяет состояние сканирования, навигации, кэшей, команд или UI-данных, а только агрегирует уже существующие показатели готовности.

## Ожидаемый результат
После построения release readiness snapshot приложение получает общий индекс готовности, число подсистем Ready / Review / Blocked и primary action для следующего шага.
