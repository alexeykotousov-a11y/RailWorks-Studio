# RC21.6 — Route Analysis Performance & Stability

## Scope
Stabilization and performance pass for the existing RC21 Route Analysis workspace. No new feature module was added.

## Changes
- Added in-memory cache for route analysis workspace data.
- Reuses previously calculated Route Information, Structure, Health and Content Intelligence summaries when the selected route has not changed.
- Added lightweight route change stamp based on standard route folders and RouteProperties.xml timestamps.
- Reduced repeated full-file counts during route switching by storing the calculated file count with the cached route snapshot.
- Optimized route thumbnail loading:
  - avoids reloading the same thumbnail repeatedly;
  - uses frozen BitmapImage instances;
  - limits decode width for lower memory usage in the workspace preview.
- Kept all existing scan, recovery and route-analysis algorithms intact.

## Compatibility
- WPF only.
- .NET 8 / Visual Studio 2022 compatible code style.
- No WinUI/UWP APIs.
- No unsupported WPF properties such as LetterSpacing.

## Validation notes
- XAML files were parsed successfully as XML in the sandbox.
- Full `dotnet build` could not be executed in the sandbox because the .NET SDK is not installed in this environment.
