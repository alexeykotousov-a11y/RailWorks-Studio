# RC19.1 — Real Routes Workspace

## Scope
Integrated the RC18 commercial shell with the existing route-folder validation logic.

## Changed files
- `src/RailWorksStudio.App/MainWindow.xaml`
- `src/RailWorksStudio.App/MainWindow.xaml.cs`

## What was added
- Real routes library list in the left panel.
- Route discovery from either a concrete route folder or a `Content\\Routes` folder.
- Display of real route names from `RouteProperties.xml` instead of GUID folder names.
- Selection of a route from the left panel updates the current route workspace.
- Scenario count and route GUID metadata are shown in the route list.
- Existing `RouteProperties.xml` route validation logic is reused.

## Not changed
- Route scanning algorithms.
- AI Recovery algorithms.
- Services.
- ViewModels.
- Core business logic.

## Compatibility
- Uses classic WPF controls only.
- No WinUI/UWP APIs.
- No unsupported WPF properties such as LetterSpacing.

## Validation
- XAML was parsed as valid XML in the sandbox.
- `dotnet build` was not available in the sandbox environment.
