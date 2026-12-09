# Technology and commands

- Unity (URP 2D), C#. The Editor version is in `AxiomForce/ProjectSettings/ProjectVersion.txt`.
- Accounts: Django 6 + Django REST Framework in a venv (`accounts/backend/.venv`), PostgreSQL, run natively (`accounts/`).

Run from this repository's root, with the project open in the Windows Editor:

```powershell
unity open AxiomForce
unity command test run --mode all --async-tests true --project-path AxiomForce
unity command test status --project-path AxiomForce
dotnet test "shared/PixelSpace/Dotnet~/Tests/PixelSpace.Tests.csproj"
accounts/backend/.venv/Scripts/python accounts/backend/manage.py serve
accounts/backend/.venv/Scripts/python accounts/backend/manage.py test
```

All tests must pass and the Unity console must show 0 errors.
