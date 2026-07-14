# RC21.5.1 — Workspace Polish Hotfix

## Purpose
Fix startup crash introduced in RC21.5 by a missing WPF StaticResource.

## Fixed
- `GreenBrush` was referenced by the Route Health status UI but was not declared in `MainWindow.xaml` resources.
- Added `GreenBrush` as a classic WPF `SolidColorBrush` resource.
- Updated application window title to RC21.5.1.

## Compatibility
- No WinUI/UWP APIs.
- No unsupported WPF properties.
- No changes to route scanning or analysis algorithms.
- No new functional modules added.

## Validation
- XAML parsed as XML successfully in sandbox.
- StaticResource audit for MainWindow.xaml: all local references are now declared.
- Full `dotnet build` was not available in the sandbox environment because .NET SDK is not installed.
