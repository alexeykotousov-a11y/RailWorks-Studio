# RC24.3 — Blueprint Candidate Engine

## Goal
Add a blueprint-level candidate selection layer for the Intelligent Asset Resolution Platform.

## Added
- `BlueprintCandidateEngineService`
- `BlueprintCandidateSummary`
- `BlueprintCandidateItem`
- `BlueprintCandidateDetail`
- `BlueprintCandidateKindBucket`
- `BlueprintCandidatePackageQueueItem`

## Behavior
The engine consumes:
- RC24.1 `MissingAssetResolutionSummary`
- RC24.2 `ProviderProductMatchingSummary`
- existing `AssetDatabaseIndex`
- optional RC23 `DependencyGraphResult`

It produces ranked blueprint candidates with:
- best candidate provider/product/blueprint/path;
- candidate score and level;
- safety level;
- operator action;
- kind buckets;
- package review queues;
- commercial readiness score/status.

## Architecture
- Read-only analysis layer.
- Does not alter RC21-RC23 scanning.
- Does not write route/scenario files.
- Keeps WPF/.NET 8 compatibility.
- Uses only classic .NET libraries.

## Notes
Final compilation should be checked in Visual Studio 2022 with .NET 8 SDK.
