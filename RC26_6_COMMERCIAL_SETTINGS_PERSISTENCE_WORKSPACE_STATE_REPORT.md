# RC26.6 — Commercial Settings Persistence, Workspace State & User Session Reliability

## Goal
Improve commercial release candidate reliability by preserving user workspace context between launches without blocking scanning, recovery, or UI workflows.

## Real source changes
- `src/RailWorksStudio.App/MainWindow.xaml.cs`
  - Upgraded workspace persistence file from `workspace-state-rc19.json` to `workspace-state-rc26.json`.
  - Added debounced workspace-state saving through a WPF `DispatcherTimer` to avoid excessive disk writes while the user edits paths.
  - Added resilient workspace restore with fallback to `.bak` backup if the primary state file is corrupted.
  - Added atomic-style state persistence through a temporary file and backup copy.
  - Persisted active ribbon workspace, last status text, route/assets/library paths, selected route name, route file counter, and window bounds.
  - Added safe screen-bound restoration to prevent the window from reopening off-screen after monitor/layout changes.
  - Updated UI version text to `RC26.6`.
- `src/RailWorksStudio.App/CommercialStartupCacheService.cs`
  - Updated startup cache payload version to `RC26.6`.

## Validation performed in sandbox
- Static brace-balance check passed for modified `.cs` files.
- Full build was not executed because `dotnet SDK/MSBuild` is not installed in the sandbox.

## Expected user-visible effect
- Reopening the app should restore the previous route/assets/library context more reliably.
- Workspace state writes should no longer happen on every small text/path change; they are debounced.
- Corrupt state files should not prevent startup; the app will try the backup or skip restore safely.
