# RC18.3 — Routes Library Panel

## Scope
Commercial UI-only update for the left Routes Library panel.

## Changed
- Updated MainWindow title to RC18.3.
- Rebuilt the left Routes Library panel to better match the approved commercial mockup.
- Added a styled search row with search icon placeholder.
- Added country/author filter controls.
- Moved manual folder inputs into a collapsed Manual folders section to preserve existing logic without occupying the main visual area.
- Added commercial-style route cards with thumbnail placeholders, provider, country and flag.
- Preserved existing controls and x:Name fields used by code-behind:
  - RoutePathBox
  - AssetsPathBox
  - LibraryRootsBox
  - OnBrowseRouteClick
  - OnBrowseAssetsClick
  - OnAddLibraryRootClick

## Architecture
No business logic, services, algorithms, models or ViewModels were changed.

## Validation
- XAML parsed successfully as XML.
- dotnet build could not be executed in this environment because the dotnet SDK is not installed.
