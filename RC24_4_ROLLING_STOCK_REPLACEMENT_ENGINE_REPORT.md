# RC24.4 — Rolling Stock Replacement Engine

## Status
Implemented as a read-only application-layer service compatible with the RC16 architecture freeze, WPF and .NET 8.

## Added
- `RollingStockReplacementEngineService`
- `RollingStockReplacementSummary`
- `RollingStockReplacementItem`
- `RollingStockReplacementCandidate`
- `RollingStockReplacementFamilyBucket`
- `RollingStockReplacementPackageQueueItem`

## Purpose
RC24.4 ranks replacement candidates for missing rolling-stock references using:
- RC24.1 Missing Asset Resolution output;
- RC24.2 Provider/Product Matching output;
- RC24.3 Blueprint Candidate output;
- existing `AssetDatabaseIndex`;
- optional RC23 dependency graph context.

## Safety
The engine is read-only. It does not edit route/scenario files, does not auto-replace consists and does not change scan algorithms from RC21-RC23.

## Build notes
No WinUI/UWP APIs are used. No classic WPF-incompatible properties are introduced.
