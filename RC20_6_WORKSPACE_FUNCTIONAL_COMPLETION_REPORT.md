# RC20.6 — Workspace Functional Completion

Status: completed

## Scope
This stage completes the practical interaction layer of the commercial workspace while preserving the existing scanning, recovery and analysis logic.

## Implemented
- Quick Access toolbar actions: Quick Scan, Stop, Export, Refresh, Settings.
- Context menu for route library:
  - Open Folder
  - Copy Path
  - Rescan
  - Properties
- Context menu for results grid:
  - Copy Asset Path
  - Copy Provider / Product
  - Open Source Folder
  - Export Results
- Double-click actions:
  - route item opens its folder
  - result row opens its source folder when available
- Drag & Drop handling:
  - route folders
  - Content\\Routes folders
  - Assets folders
  - CSV files recognized
  - ZIP archives recognized
- Keyboard shortcuts:
  - Ctrl+O: select route folder
  - Ctrl+S: save workspace state
  - Ctrl+R: scan selected route
  - Ctrl+F: focus results filter
  - F5: refresh workspace
- Version updated to RC20.6.

## Architecture rule
Business logic, scanning algorithms, AI recovery algorithms, services and models were not changed.
