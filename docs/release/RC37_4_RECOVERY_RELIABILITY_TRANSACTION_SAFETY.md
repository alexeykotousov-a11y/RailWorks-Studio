# RC37.4 — Recovery Reliability & Transaction Safety

- Durable JSON transaction journal for every recovery session.
- Atomic temporary-file write and replace for route files.
- SHA-256 validation of every backup before transaction completion.
- Explicit Prepared, Committed, Interrupted and RolledBack states.
- Crash-recovery API that removes abandoned temporary files and restores committed files from verified backups.
- Transaction identifiers and integrity status stored in the recovery session and audit output.
