# RC22.6 — Scenario Analysis Performance & Stability

Base: RC22.5 — Scenario Analysis Workspace Polish

## Цель

Стабилизировать и оптимизировать уже созданный модуль Scenario Analysis без добавления новых функциональных блоков.

## Выполнено

- Добавлено кэширование результатов анализа выбранного сценария в `MainWindow.xaml.cs`.
- Повторный выбор того же сценария больше не запускает повторный полный расчет Structure / Health / Content, если сценарий не изменился.
- Добавлена проверка актуальности кэша по timestamp ключевых файлов сценария.
- Добавлено ограничение размера кэша сценариев до 64 элементов.
- Ограничено количество файлов, индексируемых быстрыми scenario-сервисами, чтобы UI не блокировался на тяжелых сценариях.
- Ограничено рекурсивное сканирование миниатюр сценария до первых 250 файлов.
- Ограничено безопасное вычисление размера папки сценария до 5000 файлов.
- Сохранена совместимость с WPF (.NET 8) и Visual Studio 2022.
- Новые модули и новые пользовательские функции не добавлялись.

## Затронутые файлы

- `src/RailWorksStudio.App/MainWindow.xaml.cs`
- `src/RailWorksStudio.Core.Application/ScenarioInformationCenterService.cs`
- `src/RailWorksStudio.Core.Application/ScenarioStructureAnalyzerService.cs`
- `src/RailWorksStudio.Core.Application/ScenarioHealthSummaryService.cs`
- `src/RailWorksStudio.Core.Application/ScenarioContentIntelligenceService.cs`

## Проверка

- XAML проверен на корректность XML.
- В текущей sandbox-среде .NET SDK недоступен, поэтому `dotnet build` локально не выполнялся.
