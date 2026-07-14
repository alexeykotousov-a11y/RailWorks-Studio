# RC27.3.2 — XAML Name Validation & UI Command Audit Stabilization

## Цель
Стабилизировать RC27.3 после ошибки загрузки/сборки WPF XAML, вызванной некорректными значениями `Name` / `x:Name`.

## Реальные изменения в исходниках

### 1. Исправлены некорректные WPF-имена элементов
В `src/RailWorksStudio.App/MainWindow.xaml` исправлены все найденные значения `Name` / `x:Name`, содержащие кириллицу, пробелы или недопустимые символы.

Примеры исправлений:
- `RouteStructureКарта смешенияText` → `RouteStructureMap_BlendText`
- `СценарийListGrid` → `ScenarioListGrid`
- `СценарийHealthПредупрежденияText` → `ScenarioHealthWarningsText`
- `RecoveryУверенностьText` → `RecoveryConfidenceText`
- `ResultsПредупрежденияBadgeText` → `ResultsWarningsBadgeText`

### 2. Синхронизированы ссылки из code-behind
Все совпадающие ссылки на переименованные элементы обновлены в C#-исходниках, чтобы имена XAML и code-behind оставались согласованными.

### 3. Проверка XAML-имен
Проведена текстовая валидация всех `.xaml` файлов проекта на правило WPF:

```regex
^[A-Za-z_][A-Za-z0-9_]*$
```

Результат: некорректных `Name` / `x:Name` не найдено.

### 4. Проверка XML-структуры
Проведена XML-проверка `.csproj` и `.xaml` файлов на корректность разбора.

Результат: XML-ошибок не найдено.

## Ограничение проверки
Сборка через Visual Studio 2022 / `dotnet build` в этой среде не выполнялась, так как `dotnet` SDK в контейнере отсутствует.
