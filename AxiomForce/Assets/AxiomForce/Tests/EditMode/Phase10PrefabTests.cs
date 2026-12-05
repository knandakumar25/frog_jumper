using NUnit.Framework;
using UnityEngine;

namespace AxiomForce.Tests
{
    /// <summary>Verifies all five Phase 10 prefabs under <c>Resources/Phase10</c>.</summary>
    public class Phase10PrefabTests
    {
        [TestCase("cyber_drone_2d")]
        [TestCase("cyber_boss_mech_2d")]
        [TestCase("cyber_boss_missile_2d")]
        [TestCase("cyber_hazard_floor_2d")]
        [TestCase("cyber_laser_grid_2d")]
        public void Phase10PrefabLoads(string prefabName)
        {
            var prefab = Resources.Load<GameObject>($"Phase10/{prefabName}");
            Assert.That(prefab, Is.Not.Null, $"Missing Resources/Phase10/{prefabName}.prefab");
        }
    }
}
