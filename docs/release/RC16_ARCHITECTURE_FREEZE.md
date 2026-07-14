# RC16 Architecture Freeze

## Purpose
RC16.9 freezes the architecture baseline after the RC16 stabilization sequence.
No large product features were added during this phase. The goal of RC16 was to make the existing codebase safer for commercial polishing.

## Frozen baseline
- UI layer: `RailWorksStudio.App`
- Application/service layer: `RailWorksStudio.Core.Application`
- Domain layer: `RailWorksStudio.Core.Domain`
- Shared build settings: `Directory.Build.props`
- Code style baseline: `.editorconfig`

## Freeze rules for next stages
1. Do not introduce large new modules until the current solution builds cleanly.
2. Keep WPF-only UI dependencies in the App project.
3. Keep domain models independent from WPF and infrastructure concerns.
4. Prefer shared file-system helpers over repeated recursive directory code.
5. Add a short report for each release candidate.
6. If a hotfix is required, test it before continuing the release line.

## Current readiness
RC16.9 is intended as a stable technical baseline for RC17 commercial polish, UI consistency, release packaging, and controlled QA.
