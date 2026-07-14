# RC33.2 — Stability & Memory Optimization

## Цель этапа
Подготовить RailWorks Studio к финальной Release Candidate стадии за счет дополнительного слоя контроля стабильности, памяти, кэшей и долгих операций.

## Реальные изменения в коде

### 1. StabilityMemoryOptimizationService
Добавлен новый сервис `StabilityMemoryOptimizationService` в проект `RailWorksStudio.App`.

Он выполняет безопасный read-only анализ:
- Working Set процесса;
- Private Memory процесса;
- managed memory без принудительного полного GC;
- объем видимых UI-коллекций;
- размер временных кэшей workspace;
- состояние долгих операций;
- наличие cancellation lifecycle;
- готовность политики очистки disposable-ресурсов;
- связь с release readiness score.

### 2. Stability snapshot
Добавлены immutable-модели:
- `StabilityMemoryOptimizationContext`;
- `StabilityMemoryOptimizationSnapshot`;
- `StabilityMemoryOptimizationCheck`;
- `StabilityMemoryOptimizationAdvice`;
- `StabilityMemoryOptimizationSeverity`.

### 3. Markdown export
Добавлен экспорт отчета в:

`%APPDATA%/RailWorksStudio/ReleaseReadiness/RC33_2_Stability_Memory_Optimization.md`

### 4. Версия приложения
Обновлена версия проекта:
- `Version`: 33.2.0
- `AssemblyVersion`: 33.2.0.0
- `FileVersion`: 33.2.0.0
- `InformationalVersion`: RC33.2 Stability & Memory Optimization

## Почему изменения безопасны
- Сервис не меняет UI напрямую.
- Сервис не запускает принудительный `GC.Collect()`.
- Сервис не удаляет данные пользователя.
- Сервис не вмешивается в рабочие операции.
- Все результаты возвращаются через snapshot/advice модели.

## Ожидаемый результат
После RC33.2 приложение получает дополнительный production-readiness слой для оценки рисков памяти и стабильности перед большими сканированиями маршрутов, сценариев и workspace-переходами.
