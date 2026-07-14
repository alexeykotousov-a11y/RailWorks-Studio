# RailWorks Studio — Project Structure

## Current solution layout

- `RailWorksStudio.sln` — Visual Studio solution.
- `src/RailWorksStudio.App` — WPF desktop application and UI layer.
- `src/RailWorksStudio.Core.Application` — application services, scanners, recovery engines and orchestration logic.
- `src/RailWorksStudio.Core.Domain` — domain models and shared domain contracts.
- `Directory.Build.props` — common build settings for all projects.
- `.editorconfig` — baseline code formatting rules.

## Architectural direction

RC16 keeps the existing product behavior and focuses on stabilization:

1. WPF UI remains in `RailWorksStudio.App`.
2. Heavy scanning, diagnostics, recovery and reporting logic remains outside the UI layer.
3. Domain models remain independent from WPF and application services.
4. New commercial features should be added only after the current codebase stays build-clean after stabilization passes.

## Dependency rule

Expected dependency flow:

`RailWorksStudio.App` -> `RailWorksStudio.Core.Application` -> `RailWorksStudio.Core.Domain`

The reverse direction should not be introduced.
