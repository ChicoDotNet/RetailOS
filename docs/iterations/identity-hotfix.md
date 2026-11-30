# Hotfix — Autenticación y feedback

Reported: after provisioning, the desktop interface gives no observable authentication outcome. The exact workstation database state is not yet verified.

- Existing SQLite provisioning is transactional; preserve the database and existing credentials.
- Remove recursive visual-tree enable/disable. Only named form controls are changed.
- A persistent InfoBar above the scroll area reports progress, success, validation, rejection, lockout and storage errors; no success when authorization fails.
- Re-read installation after provisioning; verify permission after login. Log operation, outcome and correlation reference without usernames, passwords, tokens or database contents.
- Tests cover notice mapping and SQLite restart + authorization. Physical WinUI QA remains required.
- First check: setup with synthetic data, confirm the InfoBar, try a wrong password once, then the correct password, open Catalog, close/reopen and authenticate again. Verify Logs and database metadata without deleting anything.
