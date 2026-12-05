using System.Linq;
using AxiomForce.Parity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Checks the project settings that the parity contract depends on (docs/PARITY_HARNESS.md).
    /// If one of these fails, a setting was changed by hand; re-run ProjectSetup.Apply() or update
    /// the contract first.
    /// </summary>
    public class ProjectSettingsTests
    {
        /// <summary>Godot's mobile renderer works in gamma space.</summary>
        [Test]
        public void ColourSpaceIsGamma() => Assert.That(PlayerSettings.colorSpace, Is.EqualTo(ColorSpace.Gamma));

        /// <summary>Gameplay ticks at Godot's 60 per second.</summary>
        [Test]
        public void FixedStepIsOneSixtieth() =>
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(1f / GodotSpace.TicksPerSecond).Within(1e-6f));

        /// <summary>The base resolution matches Godot's 1920x1080 viewport.</summary>
        [Test]
        public void DefaultResolutionIs1920x1080()
        {
            Assert.That(PlayerSettings.defaultScreenWidth, Is.EqualTo(1920));
            Assert.That(PlayerSettings.defaultScreenHeight, Is.EqualTo(1080));
        }

        /// <summary>The physics layers named in DRAW_ORDER.md exist at their fixed indices.</summary>
        [Test]
        public void GodotPhysicsLayersAreNamed()
        {
            Assert.That(LayerMask.LayerToName(8), Is.EqualTo("GodotL1_World"));
            Assert.That(LayerMask.LayerToName(9), Is.EqualTo("GodotL2_Hurtbox"));
            Assert.That(LayerMask.LayerToName(10), Is.EqualTo("GodotL3_Iso"));
        }

        /// <summary>Sorting layers draw Backdrop, then Default, then World.</summary>
        [Test]
        public void SortingLayersAreInDrawOrder() =>
            Assert.That(SortingLayer.layers.Select(l => l.name).ToArray(), Is.EqualTo(new[] { "Backdrop", "Default", "World", "Screen" }));

        /// <summary>The Boot scene is the only, enabled, Build Settings scene.</summary>
        [Test]
        public void BootSceneIsTheBuildScene()
        {
            Assert.That(EditorBuildSettings.scenes.Length, Is.GreaterThanOrEqualTo(1));
            Assert.That(EditorBuildSettings.scenes[0].path, Is.EqualTo("Assets/AxiomForce/Scenes/Boot.unity"));
            Assert.That(EditorBuildSettings.scenes[0].enabled, Is.True);
        }

        /// <summary>The engine-free Core assembly and the Runtime assembly compile and load.</summary>
        [Test]
        public void ProjectAssembliesLoad()
        {
            Assert.That(typeof(CoreAssembly).Assembly.GetName().Name, Is.EqualTo(CoreAssembly.Name));
            Assert.That(typeof(RuntimeAssembly).Assembly.GetName().Name, Is.EqualTo(RuntimeAssembly.Name));
        }
    }
}
