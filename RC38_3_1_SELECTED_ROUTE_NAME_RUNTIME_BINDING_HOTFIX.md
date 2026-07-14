# RC38.3.1 — SelectedRouteName Runtime Binding Hotfix

- Removed obsolete `SelectedRouteNameText` reference from AI explanation export.
- Uses the active `SelectedRouteText` value instead.
- Added a safe fallback to the selected route folder name when no display name is available.
- Preserved RC38.3 explainability, HTML export, simulation, learning and recovery behavior.
