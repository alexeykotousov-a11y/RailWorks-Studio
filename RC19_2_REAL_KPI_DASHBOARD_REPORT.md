# RC19.2 — Real KPI Dashboard

## Scope
Connected the commercial KPI cards to the already existing application counters without changing scan algorithms, services, ViewModel contracts, AI Recovery logic, or domain models.

## Changes
- Updated KPI card values through the existing `UpdateCounters(...)` flow.
- Installed card now prefers real installed/indexed asset counts and shows selected route file count as context.
- Missing card now uses existing missing asset and not-found counters.
- Problems card aggregates existing conflict, health and intelligence issue counters.
- Restored card aggregates existing repair and auto-recovery counters.
- Added live detail captions under KPI cards.

## Compatibility
- WPF .NET 8 compatible.
- No WinUI/UWP-only properties were added.
- Business logic was not changed.

## Validation
- XAML parsed successfully as XML.
- Full `dotnet build` could not be executed in this environment because .NET SDK is unavailable.
