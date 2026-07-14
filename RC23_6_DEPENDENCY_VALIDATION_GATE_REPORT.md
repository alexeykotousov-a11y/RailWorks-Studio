# RC23.6 — Dependency Validation Gate

## Цель
Добавлен следующий слой Dependency Intelligence Platform после RC23.5: валидационный шлюз, который оценивает готовность графа зависимостей, impact analysis, path explorer и resolution plan перед операторской проверкой маршрута.

## Добавлено
- `DependencyValidationGateService` в `RailWorksStudio.Core.Application`.
- Модель `DependencyValidationGateSummary`.
- Проверки gate-уровня: graph integrity, missing dependency control, critical blocker control, path coverage, provider repair readiness, commercial handoff readiness.
- Очередь валидации `DependencyValidationQueueItem` на основе приоритетов resolution plan.
- Provider-level validation gate items для будущей UI-визуализации.
- Интеграция в `MainViewModel` без изменения алгоритмов сканирования RC21–RC22.

## Совместимость
- WPF .NET 8 compatible.
- WinUI/UWP API не используются.
- Используются только классические C#/.NET коллекции и существующая MVVM-архитектура.

## Проверка
В sandbox отсутствует `dotnet`, поэтому финальную компиляцию необходимо выполнить в Visual Studio 2022.
