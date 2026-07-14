# RC20.0 — Commercial UI Defect Elimination

## Scope
UI-only hotfix/polish stage after RC19.8.

## Fixed
- Removed white WPF default visual areas caused by untemplated buttons and scrollbars.
- Added commercial dark Button template for regular and Ribbon buttons.
- Added dark DataGrid styling for headers, rows, cells, selected rows and grid lines.
- Disabled horizontal scrollbars in the routes list and results grid where they created white placeholder strips.
- Added dark ProgressBar template.
- Updated visible version labels to RC20.0.

## Not changed
- Business logic.
- Route scanning algorithms.
- AI Recovery algorithms.
- Services and ViewModel architecture.

## Compatibility
- WPF .NET 8 compatible.
- No WinUI/UWP-only properties.
- No LetterSpacing usage.
