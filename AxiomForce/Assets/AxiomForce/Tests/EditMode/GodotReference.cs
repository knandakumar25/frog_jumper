using System;
using System.IO;

/// <summary>
/// Locates the Godot reference copy (<c>reference/godot/</c>) for tests that read shipped files:
/// cue JSON, audio gain tables, art manifests and the Godot sources themselves.
/// </summary>
/// <remarks>
/// UNITY PORT HELPER (Phase 3, new file). In Godot the NUnit tests walk up from the test output
/// folder until they find <c>project.godot</c>. Under Unity the tests run inside
/// <c>axiom_force_unity/AxiomForce</c>, which has no such ancestor, so they ask this class instead.
/// Order: the <c>AXIOM_GODOT_ROOT</c> environment variable, then the <c>reference/godot</c> folder
/// found by walking up from the current directory (the Unity project folder).
/// </remarks>
public static class GodotReference
{
    private static string? _root;

    /// <summary>The folder that contains the Godot project's <c>project.godot</c>.</summary>
    /// <exception cref="DirectoryNotFoundException">No Godot reference checkout could be found.</exception>
    public static string Root => _root ??= Locate();

    /// <summary>Resolves the root once; see the class remarks for the search order.</summary>
    private static string Locate()
    {
        string? fromEnv = Environment.GetEnvironmentVariable("AXIOM_GODOT_ROOT");
        if (!string.IsNullOrEmpty(fromEnv) && File.Exists(Path.Combine(fromEnv, "project.godot"))) return Path.GetFullPath(fromEnv);

        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "reference", "godot");
            if (File.Exists(Path.Combine(candidate, "project.godot"))) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Godot reference copy (reference/godot/project.godot) not found; set AXIOM_GODOT_ROOT.");
    }
}
