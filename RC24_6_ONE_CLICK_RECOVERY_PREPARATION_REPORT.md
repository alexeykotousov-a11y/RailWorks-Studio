# RC24.6 — One Click Recovery Preparation

## Goal
Prepare the output of RC24.5 Commercial Resolution Workspace for a future One Click Recovery execution layer.

## Added
- `OneClickRecoveryPreparationService`
- `OneClickRecoveryPreparationSummary`
- One Click KPI model
- provider/product package batches
- blueprint candidate recovery operations
- rolling stock replacement recovery operations
- preflight checks
- phased dry-run preparation plan

## Compatibility
- Classic WPF compatible
- .NET 8 compatible
- No WinUI/UWP APIs
- Read-only preparation layer: no route, scenario or asset files are modified
- Existing RC21-RC24 scan and analysis algorithms are not changed

## Notes
RC24.6 does not execute recovery. It prepares a safe, inspectable dry-run package for the future execution stage.
