# Technology and commands

- Unity (URP 2D), C#. The Editor version is in `AxiomForce/ProjectSettings/ProjectVersion.txt`.
- Accounts: Express 5 on Node, PostgreSQL, run natively (`accounts/`).

Run from this repository's root, with the project open in the Windows Editor:

```powershell
unity open AxiomForce
unity command test run --mode all --async-tests true --project-path AxiomForce
unity command test status --project-path AxiomForce
dotnet test "shared/PixelSpace/Dotnet~/Tests/PixelSpace.Tests.csproj"
npm --prefix accounts/backend start
npm --prefix accounts/backend test
```

All tests must pass and the Unity console must show 0 errors.
