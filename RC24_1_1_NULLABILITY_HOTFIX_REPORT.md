# RC24.1.1 — Missing Asset Resolution Engine Nullability Hotfix

## Fixed

- Updated `MissingAssetResolutionEngineService.BuildAssetIdentity(...)` to accept nullable `string?` parameters for `provider`, `product`, and `blueprint`.
- Updated `NormalizeBlueprint(...)` to accept nullable input safely.
- Updated `BuildPackageKey(...)` to accept nullable provider/product values.
- The fix removes nullable analyzer warnings caused by RC24.1 calls where dependency graph or asset scan data may contain missing provider/product values.

## Compatibility

- WPF compatible.
- .NET 8 compatible.
- No WinUI/UWP APIs added.
- No scan algorithms changed.
- Existing RC21–RC23 dependency intelligence flow preserved.

## Build note

The sandbox environment does not include the `dotnet` SDK, so the final compile check should be performed in Visual Studio 2022.
