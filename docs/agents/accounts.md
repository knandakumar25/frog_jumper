# Accounts server and database

- Run the API from `accounts/backend/` (`.venv\Scripts\python manage.py serve`); restart it after editing. Set `DB_PASSWORD` and `JWT_SIGNING_KEY` in the shell first.
- Back up saves with `accounts/tools/db/backup.ps1` before risky database work.
- Keep existing API paths, JSON shapes and `accounts_*` tables.
- Read the PostgreSQL skills before database work.
- Changes to sign-in or stored data need the store-compliance check.
