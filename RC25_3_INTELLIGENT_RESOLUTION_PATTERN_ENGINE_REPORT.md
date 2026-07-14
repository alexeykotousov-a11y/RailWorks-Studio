# RC25.3 — Intelligent Resolution Pattern Engine

## Goal
Build the next safe self-learning layer for RailWorks Studio: an intelligent engine that converts accumulated RC25.2 learning records into reusable resolution patterns.

## Added

### Core Application
- `RecoveryResolutionPatternEngineService`
- `ResolutionPatternEngineSnapshot`
- `IntelligentResolutionPattern`

### ViewModel Integration
Extended `RecoveryKnowledgeBaseViewModel` with:
- `IntelligentResolutionPatterns`
- `RecommendedResolutionPatterns`
- `PatternEngineSummary`
- `ResolutionPatternCount`
- `ReusableResolutionPatternCount`
- `ReviewResolutionPatternCount`
- `AveragePatternReuseScore`

## Behavior
- Groups similar learned recovery cases into stable pattern signatures.
- Calculates `SuccessRate`, `ConfidenceScore`, and `ReuseScore`.
- Marks patterns as `Reusable`, `Candidate`, `Needs review`, or `Observed`.
- Produces recommended patterns for future commercial UI visualization.
- Uses RC25.2 learning snapshots without changing RC21-RC24 recovery algorithms.

## Compatibility
- WPF classic compatible.
- .NET 8 compatible.
- No WinUI/UWP APIs.
- No unsupported WPF properties.
- RC16 architecture remains unchanged.
- RC17-RC24 commercial interface remains untouched.

## Safety Notes
This stage is observational only. It does not edit route files, does not change recovery decisions, and does not mutate RC21-RC24 analysis/resolution logic.
