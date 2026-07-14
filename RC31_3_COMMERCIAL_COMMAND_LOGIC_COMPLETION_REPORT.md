# RC31.3 — Commercial Command Logic Completion

## Status
Completed.

## Goal
Connect Ribbon commands to real commercial command logic, eliminate empty command paths, and keep the current RC31 workspace/navigation architecture stable.

## Implemented
- Added commercial project commands to `RibbonCommands`:
  - NewProject
  - OpenProject
  - SaveProject
  - SaveProjectAs
  - CloseProject
  - ImportProject
  - ExportProject
- Registered all new commands through the same central `CommandBinding` pipeline used by RC31.1 and RC31.2.
- Added contextual `CanExecute` logic:
  - scan commands require a valid route path;
  - cancel is enabled only during long operations;
  - export/project commands use safe availability rules;
  - most navigation commands stay available when the app is idle.
- Added real project-state logic:
  - create new project;
  - open `.rwstudio.json` project state;
  - save current workspace/project state;
  - save as;
  - close project while preserving local workspace state;
  - import project via the open-project path;
  - export report when report data exists, otherwise save/export project state.
- Added File command controls to the Ribbon:
  - Новый
  - Открыть
  - Сохр.
  - Закрыть
- Added quick Import and Project export buttons to the right-side command area.
- Updated `RibbonCommandCompletionService` expected command list from 15 to 22 commercial Ribbon commands.
- Updated Ribbon command status text from RC31.2 to RC31.3.

## Files changed
- `src/RailWorksStudio.App/RibbonCommands.cs`
- `src/RailWorksStudio.App/RibbonCommandCompletionService.cs`
- `src/RailWorksStudio.App/MainWindow.xaml`
- `src/RailWorksStudio.App/MainWindow.xaml.cs`

## Compatibility notes
- No existing scanner, recovery, database, AI, route-analysis, or scenario-analysis service contracts were changed.
- Project save/open uses the existing workspace state model to avoid introducing a new incompatible persistence format.
- Existing workspace persistence remains active.
- Existing RC31.2 workspace activation flow remains intact.

## Build validation
The execution environment does not include the .NET SDK, so `dotnet build` could not be run here. Static checks performed:
- XAML parses as valid XML.
- C# brace/parenthesis balance is valid.
- All new command handlers are present.
- All new Ribbon commands are declared and registered.
