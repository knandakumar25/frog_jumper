# Axiom Force

A 2D cyber-action platformer with a twelve-mission campaign and a top-down open world, built in Unity.

## Layout

| Folder | What it holds |
|---|---|
| `AxiomForce/` | The Unity project (URP 2D). `ProjectSettings/ProjectVersion.txt` names the Editor version. |
| `shared/PixelSpace/` | Coordinate converter (1 unit = 100 pixels, pixel Y points down), a local Unity package also built by plain .NET from `Dotnet~/`. |
| `accounts/` | Django accounts API and PostgreSQL. |
| `tools/` | Art, audio, cutscene and screenshot scripts. |
| `unity-export/` | Local Unity export script. |
| `docs/` | Open items, draw order, art list and translation sources. |
| `reference/screenshots/` | Pictures of how each screen should look. Local only, not in Git: keep a backup. |

## Run

- Open with `unity open AxiomForce` or from Unity Hub, then run the `Boot` scene.
- The account service needs the accounts stack. Set `AXIOM_API_BASE_URL` (including `/api`) to use another endpoint.
- Accounts stack: in `accounts/`, copy `.env.example` to `.env`, set its variables in the shell, start a local PostgreSQL, create the `accounts_db` database, then run `.\.venv\Scripts\python manage.py serve` in `backend/` (first time: `python -m venv .venv` and `pip install -r requirements.txt`; see `accounts/backend/README.md`).

## Test

- Unity: `unity command test run --mode all --async-tests true --project-path AxiomForce`, then `unity command test status --project-path AxiomForce`.
- Coordinate library: `dotnet test "shared/PixelSpace/Dotnet~/Tests/PixelSpace.Tests.csproj"`.
- Accounts API: in `accounts/backend/`, `.\.venv\Scripts\python manage.py test`.

## Export

Opt-in and only on the owner's instruction: see [unity-export/README.md](unity-export/README.md).

## Status

The game has not been signed off. See [docs/OPEN_ITEMS.md](docs/OPEN_ITEMS.md).
