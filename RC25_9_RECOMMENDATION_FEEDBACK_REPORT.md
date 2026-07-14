# RC25.9 — Recommendation Feedback

## Goal
Add a safe recommendation feedback layer to the RC25 AI Learning & Knowledge Platform.

## Implemented
- Added `RecoveryRecommendationFeedbackService`.
- Added persistent feedback store at `%AppData%/RailWorksStudio/RecoveryRecommendationFeedback_RC25_9.json`.
- Added operator feedback events: `Accepted`, `Rejected`, `Applied`, `Ignored`.
- Added per-recommendation feedback state with acceptance/rejection rates, operator trust score and feedback-adjusted score.
- Integrated feedback snapshot into `RecoveryKnowledgeOrchestratorService`.
- Extended orchestration quality gate with a recommendation feedback review check.
- Extended `RecoveryKnowledgeBaseViewModel` with feedback collections and KPIs for future WPF visualization.

## Compatibility
- WPF/classic .NET 8 compatible.
- No WinUI/UWP APIs used.
- No changes to RC21-RC24 recovery algorithms.
- Feedback layer is observational and does not execute file operations.

## Validation note
`dotnet build` is not available in this sandbox. Final build validation must be performed in Visual Studio 2022.
