# RC23.5 — Dependency Resolution Plan Engine

## Goal
Prepare the next Dependency Intelligence layer after graph/path analysis: a prioritized operator-ready resolution plan for missing and high-impact Train Simulator dependencies.

## Implemented
- Added `DependencyResolutionPlanService`.
- Added `DependencyResolutionPlanSummary`.
- Added `DependencyResolutionPlanItem`.
- Added `DependencyProviderResolutionAction`.
- Added `DependencyProductResolutionAction`.
- Integrated the service into `MainViewModel` after `DependencyPathExplorerService`.
- Added observable collections for future WPF visualization:
  - `DependencyResolutionPlanItems`
  - `DependencyProviderResolutionActions`
  - `DependencyProductResolutionActions`
- Added KPI properties:
  - `DependencyResolutionCriticalPlanCount`
  - `DependencyResolutionHighPlanCount`
  - `DependencyResolutionAutoResolvableCount`
  - `DependencyResolutionManualReviewCount`
  - `DependencyResolutionReadinessAfterPlanScore`
  - `DependencyResolutionSummary`
  - `DependencyResolutionCommercialStatus`

## Architecture Notes
The implementation uses only the already-built RC23 dependency graph outputs. It does not change route/scenario scanning behavior from RC21-RC22 and does not alter the dependency graph engine from RC23.1.

## WPF Compatibility
The implementation is pure C# application-layer and ViewModel code. It does not use WinUI, UWP, or unsupported WPF properties.

## Build Note
The sandbox environment used for packaging does not include the .NET SDK, so final compilation should be verified in Visual Studio 2022.
