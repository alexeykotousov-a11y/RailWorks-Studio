# RC27.3.3 — XAML Handler Binding Hotfix

## Исправлено

- Исправлен некорректный обработчик события в MainWindow.xaml:
  - `OnСценарийListSelectionChanged` → `OnScenarioListSelectionChanged`
- Исправлена ссылка в MainWindow.xaml.cs на переименованный XAML-элемент:
  - `RouteStructureMixMapText` → `RouteStructureMap_BlendText`
- Выполнена проверка MainWindow.xaml и RailWorksStudio.App.csproj на XML-корректность.
- Выполнен поиск кириллицы/пробелов в критичных XAML-атрибутах `Name`, `x:Name`, `Click`, `SelectionChanged`.

## Примечание

Сборка через Visual Studio/.NET SDK в этой среде не выполнялась, так как `dotnet` SDK недоступен.
