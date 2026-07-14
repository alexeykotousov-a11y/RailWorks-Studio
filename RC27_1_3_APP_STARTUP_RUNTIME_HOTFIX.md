# RC27.1.3 — App Startup Runtime Hotfix

## Purpose
Fix WPF application startup failure introduced during RC27.1 localization stabilization while preserving Russian localization.

## Real code changes
- Replaced StartupUri-based launch with guarded manual MainWindow startup in App.xaml.cs.
- Registered runtime exception handlers before creating MainWindow.
- Wrapped culture initialization and localization startup in safe diagnostics-aware blocks.
- Deferred Russian UI localization until after the WPF window has loaded.
- Added recursion protection and exception guards to RussianLocalizationPack visual/logical tree traversal.
- Updated application version to RC27.1.3 / 27.1.3.0.

## Notes
Build was not executed in sandbox because dotnet SDK/MSBuild is unavailable.
