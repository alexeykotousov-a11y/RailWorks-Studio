# RC22.4 — Scenario Content Intelligence

## Scope
RC22.4 adds a read-only content intelligence layer for selected Train Simulator scenarios. It extends the RC22 scenario analysis workspace without changing existing route scanning, route analysis, asset recovery, or repair algorithms.

## Added
- `ScenarioContentIntelligenceService`
- `ScenarioContentIntelligenceSummary`
- `ScenarioFileTypeGroup`
- Scenario content panel in `MainWindow.xaml`
- Scenario content update flow in `MainWindow.xaml.cs`

## Workspace Output
The selected scenario now shows:
- complexity level and score;
- estimated Train Simulator load and score;
- recommended analysis profile;
- estimated analysis time;
- train, AI, instruction, stop, operation, and traffic signals;
- dominant scenario file groups;
- content findings and recommendations.

## Compatibility
- WPF only; no WinUI/UWP APIs.
- No unsupported WPF properties were added.
- Existing RC16 architecture and RC21 route analysis workflow remain unchanged.
- Existing RC22.1–RC22.3 scenario information, structure, and health panels remain intact.

## Validation
- XAML parsed successfully as XML in the sandbox.
- .NET SDK is not available in this sandbox, so Visual Studio build validation must be performed locally.
