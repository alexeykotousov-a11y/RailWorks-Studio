# RC34.5 — Intelligent Replacement Recommendation Engine

## Цель
Добавить реальный движок интеллектуального подбора возможных замен для недостающих объектов маршрута RailWorks Studio.

## Реализовано

### Core.Application
- Добавлен `IntelligentReplacementRecommendationEngineService`.
- Реализован скоринг кандидатов из индекса `Assets` по признакам:
  - совпадение поставщика;
  - совпадение продукта;
  - совместимость типа объекта;
  - совпадение имени Blueprint-файла;
  - похожие токены имени;
  - похожая родительская папка Blueprint.
- Добавлены DTO:
  - `IntelligentReplacementRecommendationSummary`;
  - `ReplacementRecommendationItem`.

### Core.Domain
- Расширена модель `AssetItem` полями RC34.5:
  - `ReplacementProvider`;
  - `ReplacementProduct`;
  - `ReplacementBlueprint`;
  - `ReplacementPath`;
  - `ReplacementScore`;
  - `ReplacementConfidence`;
  - `ReplacementReason`;
  - `ReplacementCandidates`;
  - `ReplacementAction`;
  - `ReplacementSummary`.

### App / ViewModel
- `MainViewModel` подключает новый движок после построения индекса `Assets` и до публикации таблицы недостающих объектов.
- Добавлены счетчики готовности рекомендаций:
  - всего рекомендаций;
  - сильные кандидаты;
  - вероятные кандидаты;
  - кандидаты для ручной проверки;
  - объекты без кандидата;
  - коммерческая готовность.

### UI / Missing Asset Workspace
- В таблицу **«Недостающие объекты»** добавлены колонки:
  - **Возможная замена**;
  - **Совпадение**;
  - **Оценка**;
  - **Причина**.
- В правую панель выбранного объекта добавлен блок **«Возможная замена»**.
- Кнопка **«Замена»** теперь показывает рассчитанного кандидата, уровень уверенности и действие оператора.
- Контекстное меню таблицы получило команду **«Подобрать замену»**.

## Статус
Код внесен в проект. Локальная сборка в этой среде не запускалась, потому что `dotnet` отсутствует.
