# RC25.8 — Adaptive Confidence

## Goal

RC25.8 adds an adaptive confidence layer to the RailWorks Studio Recovery Knowledge Platform. The goal is to make confidence values evolve from accumulated evidence instead of remaining static after the first learned observation.

## Implemented changes

### New application service

Added:

- `RecoveryAdaptiveConfidenceService.cs`

The service performs an observational calibration pass over resolution patterns produced by the RC25.3 pattern engine.

It does not execute recovery actions, does not modify Train Simulator files, and does not change RC21-RC24 recovery algorithms.

### New models

Added adaptive confidence models:

- `AdaptiveConfidenceStore`
- `AdaptiveConfidencePatternState`
- `AdaptiveConfidenceSnapshot`
- `AdaptiveConfidenceRecord`
- `ConfidenceHistoryPoint`

### Confidence calibration logic

Each learned pattern is recalibrated using:

- previous calibrated confidence;
- current evidence confidence;
- success rate;
- failure rate;
- stability score;
- usage frequency score;
- reuse score from the pattern engine;
- bounded confidence delta per run.

The delta limiter prevents abrupt confidence jumps and makes the learning behavior safer for future One-Click Recovery integration.

### Persistent history

RC25.8 stores confidence history in the user application data folder:

`RailWorksStudio/RecoveryAdaptiveConfidence_RC25_8.json`

Each pattern keeps recent calibration history so the application can show whether confidence is improving, declining, stabilizing, or requires review.

### Orchestrator integration

`RecoveryKnowledgeOrchestratorService` now includes an adaptive confidence phase:

1. Analyze
2. Learn
3. Update Patterns
4. Calibrate Confidence
5. Generate Recommendations
6. Validate Knowledge

The adaptive confidence snapshot is stored inside `RecoveryKnowledgeOrchestrationSnapshot`.

### ViewModel extension

`RecoveryKnowledgeBaseViewModel` now exposes adaptive confidence data for future UI visualization:

- `AdaptiveConfidenceRecords`
- `AdaptiveConfidenceSummary`
- `AdaptiveConfidenceStatus`
- `AdaptiveConfidencePatternCount`
- `AdaptiveTrustedPatternCount`
- `AdaptiveReviewPatternCount`
- `AdaptiveImprovingPatternCount`
- `AdaptiveDecliningPatternCount`
- `AverageAdaptiveConfidence`
- `AverageAdaptiveStabilityScore`

## Compatibility

- WPF compatible.
- .NET 8 compatible.
- No WinUI/UWP APIs.
- No classic WPF-incompatible properties.
- Existing RC21-RC24 recovery algorithms are not changed.
- RC25.6 Knowledge Orchestrator remains the central integration point.

## Build note

The current execution environment does not include the .NET SDK, so `dotnet build` could not be executed here. The project should be opened and checked in Visual Studio 2022.
