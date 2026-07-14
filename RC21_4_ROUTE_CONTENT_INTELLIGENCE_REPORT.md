# RC21.4 — Route Content Intelligence Report

## Goal
Add the next analytical layer to RC21 Intelligent Route Analysis Platform: a content-intelligence summary for the selected Train Simulator route.

## Added files
- `src/RailWorksStudio.Core.Application/RouteContentIntelligenceService.cs`

## Modified files
- `src/RailWorksStudio.App/MainWindow.xaml.cs`
- `src/RailWorksStudio.App/MainWindow.xaml`

## Functional result
After selecting a route, the workspace now displays:

- route content complexity level;
- complexity score;
- scenario density;
- estimated provider signals;
- detected standard route folders;
- top file types;
- content focus;
- recommended scan profile.

## Architecture notes
The implementation is isolated as a new application service and consumes existing route path and RC21 structure summary data. It does not modify existing scan, recovery, restore, asset resolver, or route validation algorithms.

## WPF compatibility
The UI uses classic WPF controls only: `Border`, `Grid`, `StackPanel`, `UniformGrid`, and `TextBlock`. No WinUI/UWP APIs and no unsupported WPF properties were introduced.

## Sandbox validation
`MainWindow.xaml` was parsed successfully as XML. Full `dotnet build` was not available because the sandbox does not contain the .NET SDK.
