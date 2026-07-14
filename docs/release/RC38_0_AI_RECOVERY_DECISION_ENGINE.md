# RC38.0 — AI Recovery Decision Engine

- Added multi-strategy recovery evaluation.
- Scores conservative, balanced and maximum-automation strategies.
- Uses route health, issue priority, expected Health Score gain, automation coverage and safety.
- Explains why a strategy was selected and shows the nearest alternative.
- Applies the selected decision through the existing repair queue and RC37.4 transaction-safe recovery pipeline.
- Existing recovery handlers and rollback architecture remain unchanged.
