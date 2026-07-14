# RC21.3 — Route Health Summary

Base: `RailWorksStudio_RC21_2_Route_Structure_Analyzer.zip`

## Goal
Add a quick route health layer for the Intelligent Route Analysis Platform. The feature evaluates whether the selected Train Simulator route is structurally ready for deeper scans without changing the existing scanner algorithms.

## Added
- New core service: `RouteHealthSummaryService`.
- New immutable result model: `RouteHealthSummary`.
- New WPF panel in the main commercial workspace: **ROUTE HEALTH SUMMARY**.
- Automatic refresh after route selection.

## Health signals
The quick analyzer checks:
- `RouteProperties.xml` presence;
- `Networks` folder/files;
- `Scenery` folder/files;
- scenario folder/scenario count;
- blueprint count;
- largest sampled route files;
- readiness for deep route scan.

## UI output
The panel displays:
- health status;
- health score;
- deep-scan readiness;
- finding count;
- largest files sample;
- detected issues;
- recommended actions.

## Compatibility
- WPF .NET 8 compatible.
- No WinUI/UWP APIs.
- No unsupported WPF properties such as `LetterSpacing`.
- Existing route scan and recovery algorithms were not changed.

## Validation
- XAML parsed successfully as XML in the build environment.
- `dotnet build` could not be executed in sandbox because .NET SDK is not installed there.
