# RC24.7 — Resolution Validation

## Цель
Добавлен слой проверки безопасности и готовности пакета восстановления перед будущим исполнением One Click Recovery.

## Что добавлено
- `ResolutionValidationService`
- `ResolutionValidationSummary`
- KPI-модель проверки RC24.7
- validation gates для подготовки RC24.6
- проверка blueprint operations
- проверка rolling stock replacement operations
- проверка provider/product package batches
- blocking reasons
- operator checklist

## Архитектурные ограничения
- Алгоритмы сканирования RC21–RC22 не изменялись.
- RC24.1–RC24.6 используются как входные read-only данные.
- Файлы маршрутов, сценариев и assets не изменяются.
- WinUI/UWP API не используются.
- Реализация совместима с классическим WPF и .NET 8.

## Назначение этапа
RC24.7 превращает подготовленный RC24.6 пакет восстановления в проверяемый validation-пакет:
- что можно оставить для будущего dry-run;
- что требует ручного подтверждения;
- что должно быть заблокировано;
- какие условия должны быть выполнены до реального восстановления.
