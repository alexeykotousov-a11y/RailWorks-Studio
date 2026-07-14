# UI40.4 — Adaptive Workspace & Layout Profiles

Implemented four persistent workspace profiles:

- Route Analysis — balanced route tree, central analysis, properties.
- Recovery — wider recovery/details area and Recovery Ribbon context.
- Library — expanded route/library browser and Data Ribbon context.
- Reports — report-oriented proportions and Home/Reporting context.

The selected profile is stored under the current user's LocalApplicationData and restored on application startup. Existing workspace commands, business logic, route scanning, recovery and reporting handlers remain unchanged.
