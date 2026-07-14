# RC17.1 — Professional Dashboard Redesign

Base version: RC17.0 — Commercial UI Baseline  
Goal: improve the commercial dashboard presentation without changing business logic.

## Scope

This pass focuses only on WPF/XAML visual polish of the main application window.
No domain models, scanners, recovery services, file operations, or AI recovery logic were changed.

## Changes applied

1. Updated main window title to `RailWorks Studio • RC17.1 Commercial Dashboard`.
2. Increased default window size from 1280x760 to 1360x820 for a more professional desktop layout.
3. Reworked the application header:
   - product name simplified to `RailWorks Studio`;
   - commercial positioning subtitle added;
   - status pills added for RC17.1, architecture freeze, and commercial polish state.
4. Improved action toolbar stability:
   - the long horizontal button strip is now inside a horizontal `ScrollViewer`;
   - actions are hosted in a `WrapPanel` to avoid hard clipping on smaller screens;
   - existing button names and click handlers were preserved.
5. Added reusable UI resources:
   - `HeaderBrush`;
   - `HeaderTextBrush`;
   - `HeaderMutedBrush`;
   - `StatusPill` style;
   - `KpiValue` style.
6. Standardized dashboard KPI value typography through the reusable `KpiValue` style.
7. Renamed the main workspace heading to `Commercial Analysis Workspace`.

## Compatibility notes

- No event handler names were changed.
- No bindings were removed.
- No code-behind methods were changed.
- No service-layer logic was changed.
- No new external packages were added.

## Expected result

The application should retain the same behavior as RC17.0 while the main screen becomes cleaner, more stable at different window widths, and better aligned with the commercial UI direction.

## Build status

Static XAML XML validation passed in the preparation environment. Full Visual Studio build must be confirmed locally.
