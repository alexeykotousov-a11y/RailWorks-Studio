# RC27.1 — Commercial Localization Framework & Russian Language Pack

## Scope
Commercial localization pass for RailWorks Studio after RC26.10.1.

## Real code changes
- Added `RussianLocalizationPack` with centralized ru-RU UI translations and WPF traversal-based localization application.
- Set default application culture and UI culture to `ru-RU` at startup.
- Applied Russian localization during main window initialization and after deferred startup initialization.
- Updated user-facing diagnostics, release-readiness messages and final-freeze status text to Russian.
- Updated commercial version metadata to `RC27.1 / 27.1.0`.
- Localized high-visibility XAML shell labels directly for design-time and startup display.

## Not changed
- Scanner algorithms.
- Recovery engine logic.
- Route/scenario analysis business logic.
- WPF/.NET 8 target framework.

## Build note
This archive was prepared in the sandbox. Full Visual Studio/MSBuild build was not executed here.
