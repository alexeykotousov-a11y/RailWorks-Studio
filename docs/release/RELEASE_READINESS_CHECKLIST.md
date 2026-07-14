# RailWorks Studio — Release Readiness Checklist

Use this checklist before every commercial release candidate.

## Build

- Visual Studio opens `RailWorksStudio.sln` without project load errors.
- Debug build completes without errors.
- Release build completes without errors.
- No warnings were introduced by the latest change.

## UI smoke test

- Application starts without startup exceptions.
- Main window opens correctly.
- Route/game folder selection works.
- Main scan action starts and can be cancelled safely.
- Statistics/cards update after operation completion.
- Tables/lists remain responsive on larger data sets.

## Data and scanning

- Missing asset scan works on a real route.
- Large `Assets` folders do not crash the application because of inaccessible directories.
- Reports/export actions complete successfully.
- Empty input paths are handled gracefully.

## Commercial readiness

- No temporary debug text is visible to the end user.
- No internal TODO/FIXME markers remain in production-facing UI.
- Documentation for the current RC is included in the archive.
- The previous confirmed stable archive is preserved separately.
