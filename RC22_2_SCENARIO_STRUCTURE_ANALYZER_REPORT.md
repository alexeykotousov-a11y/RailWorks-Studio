# RC22.2 — Scenario Structure Analyzer

## Scope
Read-only structural analysis layer for scenarios selected inside the Scenario Information Center.

## Added
- `ScenarioStructureAnalyzerService`
- `ScenarioStructureSummary`
- Scenario structure block inside the existing Scenario Information Center detail panel
- Fast structural counters for:
  - scenario files
  - XML/BIN data files
  - consists
  - services
  - driver instructions
  - timetable signals
  - portal signals
  - player train signal
  - estimated AI trains
- structure readiness score and findings summary

## Compatibility
- Existing route analysis services are unchanged.
- Existing recovery and scanner algorithms are unchanged.
- WPF-only implementation; no WinUI/UWP APIs.
- No unsupported WPF properties were introduced.

## Validation
- XAML XML parsing passed in the packaging environment.
- Full `dotnet build` was not available in the sandbox environment because the .NET SDK is not installed.
