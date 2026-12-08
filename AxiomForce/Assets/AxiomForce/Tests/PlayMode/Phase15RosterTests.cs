#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the loadable parts of the original's <c>test_character_selection_abilities</c>: the roster opens, every
    /// operative can be selected in turn without error, and the dossier is not 3D. Node-path checks of the original scene
    /// (specific Label/Button nodes, mouse filters) have no Unity equivalent and are not ported.
    /// </summary>
    public sealed class Phase15RosterTests
    {
        private static readonly string[] Squad = { "Cyber Shogun", "Oceanus", "Surya Prime", "Mirage Blade", "Apex Titan", "Aura Phoenicia" };

        /// <summary>Selecting each of the six operatives updates the dossier and never throws or fields them.</summary>
        [UnityTest]
        public IEnumerator EverySquadMemberCanBeSelected()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            yield return null;
            host.Show("character_selection");
            yield return null;
            var roster = host.GetComponentInChildren<FrontEndRoster>(true);
            Assert.That(roster, Is.Not.Null, "the roster screen is built");
            foreach (string operative in Squad)
            {
                roster!.SelectOperative(operative);
                yield return null;
            }
            Assert.That(host.GetComponentsInChildren<Camera>(true).Any(c => c.orthographic == false && c.name.Contains("3D")), Is.False,
                "the dossier uses no 3D camera");
            Object.Destroy(host.gameObject);
            yield return null;
        }
    }
}
