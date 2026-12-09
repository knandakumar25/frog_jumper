# Accounts API

## System overview

Django 6 and Django REST Framework serve password sign-in, Clerk browser sign-in, onboarding,
profiles, emailed security codes and per-account game saves. It replaces the Express (Node) API
and keeps its `/api/auth/` and `/api/game/` paths, JSON shapes, `accounts_*` and `game_*` table
names and PBKDF2 password hashes. Tokens are signed with `JWT_SIGNING_KEY`; tokens from the old
Django backend (signed with its source-code key) are rejected.

## Setup and commands

Run from this folder, in PowerShell. Requires Python 3.12 or newer and a local PostgreSQL.

```powershell
python -m venv .venv
.\.venv\Scripts\python -m pip install -r requirements.txt
# environment (see ..\.env.example): DB_PASSWORD, JWT_SIGNING_KEY (32+ characters), ...
.\.venv\Scripts\python manage.py serve          # migrate, then serve on PORT (default 8000)
.\.venv\Scripts\python manage.py test           # needs CREATEDB; uses its own test_accounts_db
.\.venv\Scripts\python manage.py cleanup        # one expired-data cleanup pass
```

The database (`DB_NAME`, default `accounts_db`) must exist; create it once with
`createdb accounts_db`. `serve` applies migrations with `--fake-initial`, so a database first made
by the Express or older Django version is adopted in place instead of recreated.

## Other repositories

This backend runs on its own. Two other repositories relate to it: the racing game's backend
(`axiom_force_racing/backend`) holds a copy of `accounts/` and checks it with `tools/sync_shared.py`, so a
change here should be synced there; and the website repository's `start.ps1` expects this folder beside it
(override with `-GameRoot`). Built website files are served from `WEBSITE_DIST` (default
`../../../axiom_force_website/dist`, optional).

## Layout

- `config/`: settings (all from environment variables), URLs, WSGI, and `e2e_*` for the browser test.
- `accounts/`: users, tokens (`tokens.py`), 2FA (`twofactor.py`), Clerk (`clerk.py`), mail (`mail.py`,
  `emails.py`), rate limits (`throttles.py`), authentication (`auth.py`), views (`views.py`,
  `browser.py`, `onboarding.py`), account deletion, and the `serve`, `cleanup`, `e2e_server` commands.
- `game/`: save slots, retry-safe commits, account documents and the leaderboard.
- `scripts/`: the browser-test proxy ([README](./scripts/README.md)).

## Invariants

- `JWT_SIGNING_KEY` of 32+ characters is required; settings refuse to load without it (tests use a throwaway key).
- Refresh tokens are single use; replaying one revokes its whole sign-in family. Account rows are locked
  (`SELECT ... FOR UPDATE`) before token, code or deletion work, in that order.
- Only the newest 2FA code counts and allows five guesses; codes per user and purpose are capped.
- Error bodies keep DRF's shapes: `{detail}`, `{error}` and `{field: [messages]}`.
- `X-Forwarded-For` is trusted only from `TRUSTED_PROXY_HOST` / `TRUSTED_PROXY_ADDRESSES`.
- Rate-limit counts live in process memory; a restart clears them.

## Side effects

- `serve` opens a listener, applies migrations, and runs an hourly thread that purges expired rows and retries queued Clerk deletions.
- Clerk and Resend calls are outgoing HTTP. Without `RESEND_API_KEY` mail is printed to the console.
- When `axiom_force_website/dist` exists, non-API paths serve the built website (`WEBSITE_DIST` overrides).

## Verification

`manage.py test` runs 69 tests against PostgreSQL. A passing run proves the API behaves as the tests describe; it does not exercise real Clerk or Resend.
