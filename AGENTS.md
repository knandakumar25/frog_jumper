# Axiom Force (game)

A 2D cyber-action platformer in Unity with an Express accounts API. Project facts are in `.kiro/steering/`; open work is in `docs/OPEN_ITEMS.md`.

## Hard rules

- **No Git commit or push** unless the owner asks for it for the current changes. Never force-push.
- **No export** unless the owner names a target. Exports run only through the opt-in Docker `export` service, never GitHub Actions.
- **No paid generation or new external service** (art, voice, cloud resources) without the owner's approval of the items and cost.
- **Secrets:** never open, print, copy or commit `.env` files, keys or licence files. Do not send project files to outside services.
- Never stop containers the owner started. Do not run `wsl --install`.
- Document every class and method you write, in the code.
- After editing code or assets, run the tests in `.kiro/steering/tech.md` and report failures honestly.
- Use plain English. Say what is wrong or unverified before what works.
- Read the relevant installed skills before editing (start with the `router` skill).
- When this repository sits inside the shared workspace, also follow `../AGENTS.md` and update `../HANDOFF.md` and `../MEMORY.MD`.

- `reference/screenshots/` cannot be recreated. Never delete or overwrite it.

## Project facts (every agent)

The files in `.kiro/steering/` are plain Markdown and are the single source of project facts for all agents, not only Kiro.

- Read `product.md`, `tech.md` and `structure.md` there before starting work.
- `.kiro/steering/accounts.md` before changing `accounts/**/*`
- `.kiro/steering/art.md` before changing `AxiomForce/Assets/AxiomForce/Resources/assets/**/*.png`, `docs/ART_REGENERATION.md`, `docs/art_regeneration.json`, `spritecook-assets.json`, `tools/art/**/*`
- `.kiro/steering/store.md` before changing `AxiomForce/ProjectSettings/**/*`, `AxiomForce/Assets/AxiomForce/Editor/ProjectSetup.cs`, `unity-export/**/*`, `compose.yaml`, `accounts/backend/src/**/*`, `AxiomForce/Assets/AxiomForce/Scripts/Runtime/*Auth*.cs`, `AxiomForce/Assets/AxiomForce/Scripts/Runtime/Touch*.cs`
- `.kiro/steering/unity.md` before changing `AxiomForce/**/*.cs`, `AxiomForce/**/*.shader`, `shared/**/*.cs`
