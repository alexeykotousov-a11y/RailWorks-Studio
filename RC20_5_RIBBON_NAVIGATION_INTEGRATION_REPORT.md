# RC20.5 — Ribbon & Navigation Integration

## Goal
Connect the commercial Ribbon buttons to real workspace actions without changing scanning algorithms, services, ViewModels, or domain logic.

## Implemented
- Routes button now activates the route library workspace and focuses the routes list.
- Scan button keeps the existing scan command.
- AI Recovery button activates the AI Recovery workspace and focuses the recovery action panel.
- Library button starts the existing Library Management module.
- Reports button starts the existing CSV report export flow and shows a clear status message when no scan data exists.
- Tools button starts the existing Route Optimizer module.
- Database button starts the existing Asset Intelligence module.
- Help button opens an in-app RC20.5 help dialog explaining Ribbon navigation.
- StatusBar/workspace status is updated on navigation.
- Version updated to RC20.5.

## Architecture
Business logic was not changed. Existing event handlers and existing ViewModel methods are reused.

## Compatibility
No WinUI/UWP-only properties were added. Changes are compatible with classic WPF on .NET 8 / Visual Studio 2022.
