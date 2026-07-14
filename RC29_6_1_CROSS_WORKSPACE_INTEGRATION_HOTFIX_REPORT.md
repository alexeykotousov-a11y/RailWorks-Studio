# RC29.6.1 — Cross Workspace Integration Hotfix

## Цель
Точечно исправить ошибку сборки после RC29.6, связанную с обращением к удалённому или переименованному XAML-элементу `RouteInfoNameText`.

## Исправления
- В `MainWindow.xaml.cs` исправлено обращение к несуществующему `RouteInfoNameText`.
- Для формирования Cross Workspace Context теперь используется существующий `RouteNameText`.
- Версия приложения обновлена до `29.6.1`.
- Informational version обновлена до `RC29.6.1 Cross Workspace Integration Hotfix`.

## Совместимость
Изменение не затрагивает архитектуру `CrossWorkspaceIntegrationService` и не меняет логику переходов между Workspace. Hotfix только восстанавливает корректную компиляцию после изменения структуры XAML.
