using System.IO;
using UnityEngine;

/// <summary>Folders that edit-mode tests read shipped files and reference data from.</summary>
public static class ProjectFiles
{
    /// <summary>The <c>Resources</c> folder, so that <c>assets/...</c> paths resolve to shipped files.</summary>
    public static string Resources => Path.GetFullPath(Path.Combine(Application.dataPath, "AxiomForce", "Resources"));

    /// <summary>The repository root, which holds <c>docs/</c> and the art manifests.</summary>
    public static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    /// <summary>The runtime and core script folder.</summary>
    public static string Scripts => Path.GetFullPath(Path.Combine(Application.dataPath, "AxiomForce", "Scripts"));

    /// <summary>The full path of one recorded reference-data file under <c>Tests/Fixtures</c>.</summary>
    public static string Fixture(string name) => Path.GetFullPath(Path.Combine(Application.dataPath, "AxiomForce", "Tests", "Fixtures", name));
}
