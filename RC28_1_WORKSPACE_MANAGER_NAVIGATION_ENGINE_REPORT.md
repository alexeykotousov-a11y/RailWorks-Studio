# RC28.1 — Workspace Manager & Navigation Engine

## Цель
Перевести RC28.0 Commercial Workspace Framework с прямых обработчиков Ribbon на централизованный Workspace Manager, который управляет активной рабочей областью, историей переходов и состоянием навигации.

## Изменения

### 1. Новый WorkspaceManagerNavigationService
Добавлен файл:

- `src/RailWorksStudio.App/WorkspaceManagerNavigationService.cs`

Сервис отвечает за:

- централизованный переход к рабочей области по `workspaceId`;
- хранение истории переходов;
- команды `NavigateBack()` и `NavigateForward()`;
- состояние `CanGoBack` / `CanGoForward`;
- снимок навигации `WorkspaceNavigationSnapshot` для UI.

### 2. Интеграция в MainWindow
В `MainWindow.xaml.cs` добавлен единый менеджер:

- `_workspaceManager`;
- `RenderManagedWorkspace(...)`;
- `UpdateWorkspaceManagerState(...)`;
- обработчики `OnWorkspaceBackClick(...)` и `OnWorkspaceForwardClick(...)`.

Теперь `ActivateCommercialWorkspace(...)` не открывает рабочие области напрямую, а делегирует переход в Workspace Manager.

### 3. История переходов в UI
В шапку Commercial Workspace добавлены кнопки:

- `← Назад`;
- `Вперед →`.

Также выводится строка состояния Workspace Manager с текущей позицией в истории и последними рабочими областями.

### 4. Сохранена совместимость
Рабочая область `Маршруты` по-прежнему возвращает пользователя в существующий стабильный legacy-safe интерфейс RC27.8 / RC28.0.1 без переноса старых элементов и без риска нарушить уже проверенный UI.

### 5. Версия проекта
`RailWorksStudio.App.csproj` обновлен:

- `Version`: `28.1.0`;
- `AssemblyVersion`: `28.1.0.0`;
- `FileVersion`: `28.1.0.0`;
- `InformationalVersion`: `RC28.1 Workspace Manager & Navigation Engine`.

## Результат
RC28.1 закладывает основу для дальнейших рабочих областей:

- RC28.2 Route Analysis Workspace 2.0;
- RC28.3 Scenario Analysis Workspace 2.0;
- RC28.4 Database Workspace;
- RC28.5 Tools Workspace;
- RC28.6 AI Center Workspace;
- RC28.7 Docking & Layout Persistence.

## Проверка
В текущей среде отсутствует .NET SDK, поэтому автоматическая проверка `dotnet build` недоступна. Выполнена структурная проверка измененных C# файлов: баланс скобок корректный, изменения изолированы в `RailWorksStudio.App` и не затрагивают доменную бизнес-логику.
