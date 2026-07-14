# RC30.2 — Navigation & Workspace Audit

## Цель
RC30.2 добавляет отдельный слой аудита навигации и рабочих областей поверх уже стабильной ветки RC30.1.2.

## Что добавлено

### Новый сервис
`src/RailWorksStudio.App/NavigationWorkspaceAuditService.cs`

Сервис проверяет:

- регистрацию обязательных Workspace;
- уникальность Workspace ID;
- соответствие Ribbon navigation targets зарегистрированным Workspace;
- корректность текущего состояния Workspace Manager;
- bounded history для последних рабочих областей;
- готовность Workspace Activation snapshot;
- наличие Cross Workspace Context;
- наличие NavigationPolicy и module contracts у Workspace.

### Интеграция в MainWindow
В `MainWindow.xaml.cs` добавлены:

- поле `NavigationWorkspaceAuditService`;
- поле последнего снимка `NavigationWorkspaceAuditSnapshot`;
- построение RC30.2 audit snapshot при release readiness update;
- обновление аудита при переходах между Workspace;
- запись markdown-отчета в `%AppData%/RailWorksStudio/ReleaseReadiness/RC30_2_Navigation_Workspace_Audit.md`;
- добавление статуса RC30.2 в общий command/readiness summary.

### Версия приложения
`RailWorksStudio.App.csproj` обновлен до:

- Version: `30.2.0`
- AssemblyVersion: `30.2.0.0`
- FileVersion: `30.2.0.0`
- InformationalVersion: `RC30.2 Navigation and Workspace Audit`

## Принцип безопасности
RC30.2 не переписывает существующую навигацию и не меняет бизнес-логику сканирования. Новый аудит встроен как безопасный runtime-слой поверх текущих сервисов:

- `CommercialWorkspaceFrameworkService`
- `WorkspaceManagerNavigationService`
- `WorkspaceActivationBindingService`
- `CrossWorkspaceIntegrationService`
- `RibbonUiAuditService`

## Ожидаемый результат
После запуска приложения RC30.2 должен:

- сохранить рабочую сборку RC30.1.2;
- показывать текущее состояние Navigation & Workspace Audit в диагностике;
- экспортировать отчет аудита навигации;
- помогать выявлять пустые, неподключенные или неконсистентные Workspace до финального коммерческого релиза.
