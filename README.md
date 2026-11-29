# Axiom Force (Unity)

This is the Unity rebuild of Axiom Force. It must match the Godot game in `../frog_jumper` exactly: every position, design, timing value and rule. Only the code may differ.

Status (2026-11-29): planning only. No Unity project exists yet.

- Plan: [docs/UNITY_CONVERSION_PLAN.md](docs/UNITY_CONVERSION_PLAN.md) (15 phases, parity rules, and a scene and script appendix).
- Repository:
  - This folder holds the game's git repo (`origin` is GitHub `knandakumar25/frog_jumper`, branch `main`). It moved here from `../frog_jumper` on 2026-11-29.
  - `../frog_jumper` is now a plain folder with no git, kept as the Godot reference.
  - Until the first Unity commit, `git status` lists the Godot files as deleted. Commit nothing without the owner's permission.
- Engine: Unity 6000.3.29f1, the same Editor as Drift Circuit.
