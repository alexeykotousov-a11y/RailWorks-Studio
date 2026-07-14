# RailWorks Studio — RC16.0 Architecture Audit & Code Quality

Базовая версия: `RailWorksStudio_RC15_0_8_2_WPF_Compatibility_Hotfix.zip`

## Цель этапа

RC16.0 не добавляет новые крупные функции. Этап посвящен стабилизации архитектуры, снижению технического долга и подготовке проекта к коммерческой полировке.

## Выполненные проверки

- Проверена структура решения: `RailWorksStudio.App`, `RailWorksStudio.Core.Application`, `RailWorksStudio.Core.Domain`.
- Проверены проектные ссылки между слоями.
- Выполнен поиск `TODO`, `FIXME`, `NotImplementedException`.
- Проверены места с повышенным риском неоднозначных WPF/WinForms пространств имен.
- Проверены XAML click-handlers: все обработчики из `MainWindow.xaml` найдены в `MainWindow.xaml.cs`.
- Проверены основные WPF code-behind классы на риск конфликта `UserControl`.
- Проверена базовая слоистость: UI зависит от Application/Domain; Application зависит от Domain; Domain не зависит от UI.

## Найденные проблемы

### 1. Некорректные GUID проектов в solution

В `RailWorksStudio.sln` использовались укороченные идентификаторы `{A1}`, `{A2}`, `{A3}`. Для Visual Studio это нестабильная форма файла решения и потенциальный источник проблем при открытии/перезагрузке решения.

**Исправлено:** заменены на полноценные стабильные GUID проектов.

### 2. Несоответствие RootNamespace фактическим namespace приложения

В `RailWorksStudio.App.csproj` был указан `RootNamespace=RailWorksAssetInspectorPro`, тогда как код и XAML используют namespace `RailWorksStudio.App`.

**Исправлено:** `RootNamespace` и `AssemblyName` приведены к `RailWorksStudio.App`.

### 3. Риск неоднозначности `UserControl`

В `AIRecoveryView.xaml.cs` был `using System.Windows.Controls`, при этом проект использует `UseWindowsForms=true`. Сам класс уже наследуется от `System.Windows.Controls.UserControl` полностью квалифицированно.

**Исправлено:** лишний using удален, чтобы снизить риск будущих конфликтов между WPF и WinForms.

## Статус по поиску заглушек

- `TODO`: не найдено.
- `FIXME`: не найдено.
- `NotImplementedException`: не найдено.

## Архитектурные наблюдения

### Сильные стороны

- Слои проекта отделены корректно: Domain не зависит от UI.
- Большинство сервисов находятся в `Core.Application`, что упрощает дальнейшую коммерческую стабилизацию.
- В WPF/WinForms уже применяются алиасы `WpfOpenFileDialog`, `WpfSaveFileDialog`, `WinForms`, что снижает риск неоднозначных ссылок.
- Code-behind уже содержит явную квалификацию `System.Windows.Application` и `System.Windows.Controls.UserControl` в критичных местах.

### Технический долг, который пока не исправлялся в Pass 1

- `MainWindow.xaml.cs` и `MainViewModel.cs` слишком крупные и требуют постепенной декомпозиции.
- ViewModel напрямую создает сервисы через `new`, полноценный DI-контейнер пока не внедрен.
- Существующие сервисы в `Core.Application` требуют дальнейшей группировки по подсистемам: Scanning, Recovery, Library, AI, Reporting.
- Коммерческая полировка потребует отделить UI-сценарии от бизнес-операций и добавить единые интерфейсы сервисов.

## Рекомендация для следующего этапа

Следующий безопасный этап: `RC16.1 — Service Boundary & Dependency Cleanup`.

Цель: без добавления новых функций начать выделять интерфейсы сервисов, подготовить основу DI и постепенно разгрузить `MainViewModel`.
