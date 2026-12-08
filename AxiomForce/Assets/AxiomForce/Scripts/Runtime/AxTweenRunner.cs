using System.Collections.Generic;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Steps every live <see cref="AxTween"/> once per frame and flushes the deferred-call queue,
    /// the Unity side of the original's idle-frame tween processing and <c>CallDeferred</c>.
    /// </summary>
    /// <remarks>
    /// Phase 5a. One hidden instance is created on first use and survives scene loads. Tweens advance by
    /// <see cref="Time.deltaTime"/> (the parity harness fixes this at 1/60, like the original's movie mode).
    /// It runs early in the frame (<c>DefaultExecutionOrder(-1000)</c>) so a tween's output is in place
    /// before game scripts read it; the deferred queue is flushed in <c>LateUpdate</c>, the end of the frame.
    /// Finished or killed tweens are dropped; a tween created during a step starts on the next frame.
    /// </remarks>
    [DefaultExecutionOrder(-1000)]
    public sealed class AxTweenRunner : MonoBehaviour
    {
        private static AxTweenRunner? _instance;
        private readonly List<AxTween> _tweens = new List<AxTween>();
        private readonly List<AxTween> _added = new List<AxTween>();

        /// <summary>The deferred-call queue flushed at the end of each frame (<c>call_deferred</c>).</summary>
        public static AxDeferredQueue Deferred { get; } = new AxDeferredQueue();

        /// <summary>Creates a tween that this runner will step (<c>create_tween</c>).</summary>
        public static AxTween CreateTween()
        {
            var tween = new AxTween();
            Instance._added.Add(tween);
            return tween;
        }

        /// <summary>Number of tweens being stepped; used by tests.</summary>
        public static int ActiveCount => _instance == null ? 0 : _instance._tweens.Count + _instance._added.Count;

        private static AxTweenRunner Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("AxTweenRunner") { hideFlags = HideFlags.HideAndDontSave };
                if (Application.isPlaying) DontDestroyOnLoad(go);
                _instance = go.AddComponent<AxTweenRunner>();
                return _instance;
            }
        }

        /// <summary>Steps all tweens now by <paramref name="delta"/> (used by the parity harness and tests).</summary>
        public static void StepNow(float delta) => Instance.StepAll(delta);

        private void Update() => StepAll(Time.deltaTime);

        private void LateUpdate() => Deferred.Flush();

        /// <summary>Advances every tween by <paramref name="delta"/> seconds and drops finished ones.</summary>
        public void StepAll(float delta)
        {
            // Tweens made during a step wait for the next frame, so the list is not changed while iterating.
            _tweens.AddRange(_added);
            _added.Clear();
            // The original steps tweens in creation order, so walk forward and compact the list in place.
            int keep = 0;
            for (int i = 0; i < _tweens.Count; i++)
            {
                if (_tweens[i].Step(delta)) _tweens[keep++] = _tweens[i];
            }
            _tweens.RemoveRange(keep, _tweens.Count - keep);
        }
    }
}
