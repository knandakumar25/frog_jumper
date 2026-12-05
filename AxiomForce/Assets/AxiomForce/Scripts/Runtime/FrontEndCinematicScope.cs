#nullable enable
using System;
using System.Linq;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Restores cursor, banner, prompt context, and sleep behavior after one cinematic.</summary>
    internal sealed class FrontEndCinematicScope : MonoBehaviour
    {
        private CinematicOwnership? _ownership;
        private InputPromptService? _prompts;
        private string _context = "menu";
        private string[] _actions = Array.Empty<string>();
        private int _sleep;

        /// <summary>Captures shared presentation before the cinematic changes it.</summary>
        internal static void Acquire(FrontEndScreen screen, bool keepAwake, params string[] actions)
        {
            var scope = screen.gameObject.AddComponent<FrontEndCinematicScope>();
            scope._ownership = new CinematicOwnership(new UnityCinematicUiHost(screen.transform.parent.gameObject));
            scope._prompts = InputPromptService.Instance;
            scope._context = scope._prompts?.Context ?? "menu";
            scope._actions = scope._prompts?.ContextActions.ToArray() ?? Array.Empty<string>();
            scope._sleep = Screen.sleepTimeout;
            if (keepAwake) Screen.sleepTimeout = SleepTimeout.NeverSleep;
            scope._prompts?.SetContext("cinematic", actions);
            GameManager.Instance?.SetGameState(GameManager.State.StoryIntro);
        }

        /// <summary>Restores the previous UI state before the destination binds its own.</summary>
        private void OnDisable()
        {
            if (_ownership == null) return;
            Screen.sleepTimeout = _sleep;
            _ownership.Restore();
            _prompts?.SetContext(_context, _actions);
            _ownership = null;
        }
    }
}
