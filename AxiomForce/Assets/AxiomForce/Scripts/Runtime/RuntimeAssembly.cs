namespace AxiomForce
{
    /// <summary>
    /// Marker for the AxiomForce.Runtime assembly, which will hold the Unity-side port of the
    /// The original scripts (folders mirror frog_jumper/scripts: actors, gameplay, input, main_menu,
    /// managers, ui, world). Empty of gameplay until Phase 5.
    /// </summary>
    public static class RuntimeAssembly
    {
        /// <summary>Assembly name, checked by the EditMode tests to confirm the assembly exists.</summary>
        public const string Name = "AxiomForce.Runtime";
    }
}
