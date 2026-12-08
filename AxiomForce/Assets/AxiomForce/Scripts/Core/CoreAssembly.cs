namespace AxiomForce
{
    /// <summary>
    /// Marker for the engine-free AxiomForce.Core assembly (noEngineReferences: true).
    /// Phase 3 of the Unity conversion copies the 44 the original-free rule files here (roster, level
    /// catalog, saves, world rules); code in this assembly must never reference UnityEngine, so
    /// the 526 existing NUnit tests can run against it unchanged.
    /// </summary>
    public static class CoreAssembly
    {
        /// <summary>Assembly name, checked by the EditMode tests to confirm the assembly exists.</summary>
        public const string Name = "AxiomForce.Core";
    }
}
