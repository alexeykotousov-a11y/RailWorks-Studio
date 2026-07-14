# RC25.10 — One Click Learning

## Цель этапа

RC25.10 добавляет слой One Click Learning поверх RC25.6–RC25.9. Новый слой связывает подготовленные операции One Click Recovery с адаптивной уверенностью, обратной связью оператора и накопленной историей успешных/неуспешных результатов.

## Реальные изменения в исходниках

### Добавлено

- `src/RailWorksStudio.Core.Application/RecoveryOneClickLearningService.cs`
  - `RecoveryOneClickLearningService`
  - `OneClickLearningSnapshot`
  - `OneClickLearningItem`
  - `OneClickLearningOutcomeRequest`
  - `OneClickLearningOutcomeEvent`
  - `OneClickLearningState`
  - `OneClickLearningStore`

### Обновлено

- `RecoveryKnowledgeOrchestratorService.cs`
  - подключен `RecoveryOneClickLearningService`;
  - добавлена фаза `Update One Click Learning`;
  - snapshot оркестратора расширен свойством `OneClickLearning`;
  - quality gate расширен проверкой One Click learning;
  - итоговый статус учитывает failed outcomes и trusted One Click learning candidates;
  - storage path обновлен до `RecoveryKnowledgeOrchestrator_RC25_10.json`.

- `RecoveryKnowledgeBaseViewModel.cs`
  - добавлены коллекции `OneClickLearningItems` и `OneClickLearningOutcomes`;
  - добавлены KPI для One Click Learning;
  - данные One Click Learning подключены к обновлению ViewModel.

## Архитектурный принцип

RC25.10 не выполняет реальное изменение файлов маршрута/сценария. Это безопасный learning-only слой:

1. берет подготовленные операции из `OneClickRecoveryPreparationSummary`;
2. сопоставляет их с `RecommendationFeedbackSnapshot`;
3. сопоставляет их с `AdaptiveConfidenceSnapshot`;
4. строит One Click learning candidates;
5. принимает outcome-события: `Succeeded`, `Failed`, `Skipped`, `ManualReview`;
6. пересчитывает trust score и learning status;
7. сохраняет историю в `%APPDATA%/RailWorksStudio/RecoveryOneClickLearning_RC25_10.json`.

## Совместимость

- WPF classic compatible;
- .NET 8 compatible;
- без WinUI/UWP;
- без изменения алгоритмов RC21–RC24;
- без выполнения recovery-действий;
- работает как наблюдательный слой поверх существующей архитектуры RC16.

## Следующий этап

Логичный следующий шаг: RC26 — AI Intelligence Platform integration.
