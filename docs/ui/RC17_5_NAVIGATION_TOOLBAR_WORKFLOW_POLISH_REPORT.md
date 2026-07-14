# RC17.5 — Navigation, Toolbar & Workflow Polish

## Goal
Improve the commercial workflow feel of the main application window without changing business logic, data processing, scanning, restore services or project references.

## Changes made

- Updated main window title to `RailWorks Studio • RC17.5 Workflow Navigation`.
- Updated product header subtitle to describe the application as a professional workspace for route analysis, recovery and control.
- Updated dashboard status pill from previous KPI wording to `RC17.5 Workflow Navigation`.
- Changed the third status pill to `Guided workflow` to better reflect the commercial UI direction.
- Added user-facing tooltips to key toolbar actions:
  - route scan;
  - CSV export;
  - HTML export;
  - operation cancel.
- Reworded the route validation strip into a clearer 4-step workflow:
  1. route selection;
  2. structure validation;
  3. scanning;
  4. recovery readiness.
- Updated the main workspace title to show the intended flow: `Route → Scan → Resolve → Restore`.

## Safety notes

- No C# business logic was changed.
- No service layer changes were made.
- No project references were changed.
- No package references were changed.
- No ViewModel contracts were changed.
- Existing `x:Name` identifiers and click handlers were preserved.

## Validation performed in this environment

- XAML files were parsed as XML successfully.
- Static inspection confirmed that updated button names and handlers remain intact.
- Full `dotnet build` was not available in this environment; Visual Studio build confirmation is required.
