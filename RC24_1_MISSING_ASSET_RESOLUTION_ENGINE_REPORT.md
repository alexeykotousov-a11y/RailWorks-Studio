# RC24.1 — Missing Asset Resolution Engine

## Цель этапа

Добавлен первый слой RC24 Intelligent Asset Resolution Platform: внутренний движок подготовки решений по отсутствующим assets на базе уже существующих результатов RC21–RC23.

## Что добавлено

- `MissingAssetResolutionEngineService`
- `MissingAssetResolutionSummary`
- `MissingAssetResolutionItem`
- `MissingAssetResolutionPackage`
- `MissingAssetResolutionBucket`

## Архитектурные принципы

- Старые алгоритмы сканирования RC21–RC23 не изменялись.
- Движок использует готовый `DependencyGraphResult` и `AssetDatabaseIndex`.
- Сервис не изменяет файловую систему и не выполняет restore-операции.
- Все модели совместимы с классическим WPF и .NET 8.

## Коммерческая логика RC24.1

Движок формирует:

- список отсутствующих assets;
- кандидаты на замену/восстановление через существующий `IntelligentMissingAssetResolver`;
- приоритеты Critical / High / Normal;
- режим решения Auto-assisted / Manual review / Unresolved;
- группировку по Provider/Product;
- группировку по типам зависимостей;
- общий readiness score;
- операторскую рекомендацию по каждому элементу.

## Ограничения этапа

RC24.1 только подготавливает интеллектуальное решение. Автоматическая замена, запись файлов и One Click Recovery остаются для следующих этапов RC24.
