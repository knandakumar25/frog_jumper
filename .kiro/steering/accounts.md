---
inclusion: fileMatch
fileMatchPattern: ["accounts/**/*"]
---

# Accounts server and database

- Run everything from `accounts/`. Rebuild after editing: `docker compose up -d --build backend`.
- Back up saves with `accounts/tools/db/backup.ps1` before risky database work.
- The Compose project name stays `axiom-force` so the existing data volume is reused.
- Keep existing API paths, JSON shapes and `accounts_*` tables.
- Read the PostgreSQL skills before database work and the Docker skills before Docker work.
- Changes to sign-in or stored data need the store-compliance check.
