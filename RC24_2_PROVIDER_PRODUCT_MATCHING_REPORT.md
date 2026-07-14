# RC24.2 — Provider/Product Matching

## Цель этапа

Добавлен второй слой Intelligent Asset Resolution Platform: движок сопоставления отсутствующих зависимостей с наиболее вероятными Provider/Product пакетами Train Simulator.

## Что добавлено

- `ProviderProductMatchingEngineService` в `RailWorksStudio.Core.Application`.
- Модель `ProviderProductMatchingSummary`.
- Модель строки сопоставления `ProviderProductMatchItem`.
- Модель действий по провайдерам `ProviderProductProviderAction`.
- Модель очереди проверки `ProviderProductReviewQueueItem`.

## Принцип работы

RC24.2 использует уже подготовленные данные RC24.1:

- список missing assets;
- confidence/priority/mode из Missing Asset Resolution Engine;
- существующий `AssetDatabaseIndex`;
- опционально данные `DependencyGraphResult`.

Алгоритмы сканирования RC21–RC23 не изменялись.

## Совместимость

- WPF .NET 8 совместимость сохранена.
- WinUI/UWP API не используются.
- Изменения добавлены как новый backend-сервис без изменения существующих алгоритмов сканирования.
- Nullable-safe обработка строк применена во всех новых местах.

## Результат

RC24.2 готовит пакетные Provider/Product рекомендации для следующего этапа RC24.3 — Blueprint Candidate Engine.
