---
inclusion: always
---

# Technology and commands

- Unity (URP 2D), C#. The Editor version is in `AxiomForce/ProjectSettings/ProjectVersion.txt`.
- Accounts: Express 5 on Node, PostgreSQL, in Docker (`accounts/`).

Run from this repository's root, with the project open in the Windows Editor:

```powershell
unity open AxiomForce
unity command test run --mode all --async-tests true --project-path AxiomForce
unity command test status --project-path AxiomForce
dotnet test "shared/PixelSpace/Dotnet~/Tests/PixelSpace.Tests.csproj"
docker compose --project-directory accounts up -d
docker compose --project-directory accounts exec -T backend npm test
```

All tests must pass and the Unity console must show 0 errors.
