# RC22.1 — Scenario Information Center

## Scope
RC22.1 starts the Intelligent Scenario Analysis Platform with a read-only Scenario Information Center.

## Implemented
- Added `ScenarioInformationCenterService` in `RailWorksStudio.Core.Application`.
- Added scenario discovery from the selected route `Scenarios` folder.
- Added scenario information rows with name, GUID, type, modified date and size.
- Added selected scenario detail card with author, path, thumbnail placeholder/image and description.
- Integrated the panel into the existing commercial workspace without changing route-analysis algorithms.
- Kept WPF/.NET 8 compatibility and avoided WinUI/UWP APIs.

## Notes
The scenario center is read-only and does not modify route or scenario files.
