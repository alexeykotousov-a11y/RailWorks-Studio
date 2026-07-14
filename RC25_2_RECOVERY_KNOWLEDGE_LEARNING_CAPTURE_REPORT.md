# RC25.2 — Recovery Knowledge Learning Capture

## Goal
Create the second layer of the RC25 AI Learning & Knowledge Platform: a safe learning capture mechanism that remembers repeated recovery observations and successful resolution patterns.

## Implemented

### 1. Learning Service
Added `RecoveryKnowledgeLearningService` in `RailWorksStudio.Core.Application`.

The service:
- builds a current knowledge base from RC24 result summaries using the RC25.1 foundation service;
- captures repeated problem patterns;
- tracks successful, failed, and unresolved resolution attempts;
- stores reusable confidence trends;
- persists the accumulated learning store under the user application data folder.

### 2. Learning Models
Added:
- `RecoveryKnowledgeLearningStore`
- `RecoveryKnowledgeLearningProfile`
- `RecoveryKnowledgeLearningSignal`
- `RecoveryKnowledgePattern`
- `RecoveryKnowledgeLearningSnapshot`

### 3. Confidence Learning
The learning layer calculates:
- best known confidence per problem pattern;
- success rate;
- confidence trend: Stable / Improving / Needs review / No resolution data;
- learned status: Reusable fix candidate / Probable learned fix / Learning required / Observed.

### 4. ViewModel Preparation
Extended `RecoveryKnowledgeBaseViewModel` with:
- `LearnedPatterns`
- `LearningSignals`
- `LearnedProblemCount`
- `LearnedSuccessCount`
- `LearnedFailureCount`
- `AverageLearnedConfidence`
- `LearningSummary`

This prepares RC25.3+ UI visualization without forcing UI changes in RC25.2.

## Compatibility Notes
- Existing RC21-RC24 algorithms are not modified.
- The learning layer is observational and additive.
- No WinUI/UWP APIs are used.
- All code is compatible with WPF/.NET 8 and Visual Studio 2022.
