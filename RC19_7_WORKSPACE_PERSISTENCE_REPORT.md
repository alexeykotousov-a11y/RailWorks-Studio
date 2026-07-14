# RC19.7 — Workspace Persistence

## Scope
Commercial Workspace Integration stage.

## Implemented
- Added lightweight workspace persistence for the commercial shell.
- Saves and restores:
  - selected route path;
  - Assets path;
  - library roots field;
  - selected route display name;
  - window position;
  - window size;
  - maximized state.
- Restores the previous route on application startup when the folder still exists.
- Reloads the route library from the parent Routes folder when possible.
- Keeps persistence failures non-blocking so scanning and AI Recovery workflows are not affected.
- Updated UI version labels to RC19.7.

## Architecture Notes
- No scanning algorithms were changed.
- No AI Recovery algorithms were changed.
- No domain models or core services were changed.
- Changes are limited to WPF shell integration and safe local UI state storage.

## Storage
Workspace state is stored under the current user's ApplicationData folder:
`RailWorksStudio/workspace-state-rc19.json`

## Compatibility
Classic WPF / .NET 8 compatible. No WinUI/UWP APIs were used.
