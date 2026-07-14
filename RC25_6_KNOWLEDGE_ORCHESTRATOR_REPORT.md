# RC25.6 — Knowledge Orchestrator

## Status
Implemented as a real source-code update on top of the provided RC25.5 project archive.

## Added

### Core Application
- `RecoveryKnowledgeOrchestratorService.cs`

The orchestrator introduces a central RC25 pipeline:

1. Analyze current RC21-RC24 recovery outputs.
2. Build Recovery Knowledge Base snapshot.
3. Capture and merge learning observations.
4. Rebuild resolution patterns.
5. Prepare recommendation readiness.
6. Run knowledge quality gate.
7. Persist the latest orchestration snapshot.

## Added models

- `RecoveryKnowledgeOrchestrationSnapshot`
- `RecoveryKnowledgeOrchestrationPhase`
- `RecoveryKnowledgeOrchestrationEvent`
- `RecoveryRecommendationReadiness`
- `RecoveryKnowledgeRecommendation`
- `RecoveryKnowledgeQualityGate`
- `RecoveryKnowledgeQualityCheck`

## ViewModel integration

Updated:

- `src/RailWorksStudio.App/ViewModels/RecoveryKnowledgeBaseViewModel.cs`

The ViewModel now uses the orchestrator as the single entry point for RC25 knowledge visualization, avoiding duplicated learning captures in the UI layer.

## Architecture notes

- No WinUI/UWP APIs used.
- No non-classic WPF properties introduced.
- Existing RC21-RC24 algorithms are not modified.
- RC25.6 remains an observer/orchestration layer and does not execute destructive recovery actions.
- The orchestrator persists only its own snapshot under `%AppData%/RailWorksStudio/RecoveryKnowledgeOrchestrator_RC25_6.json`.

## Build note

The execution environment does not include the .NET SDK, so `dotnet build` could not be executed here. The source changes were made against the existing .NET 8 / WPF structure and use implicit SDK-style project compilation.
