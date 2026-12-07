#nullable enable
using NUnit.Framework.Interfaces;
using UnityEngine.InputSystem;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(AxiomForce.Tests.FocusIndependentInput))]

namespace AxiomForce.Tests
{
    /// <summary>
    /// Makes queued keyboard, gamepad and touch events reach the game while the Editor window is not in front. With the
    /// default settings the Input System disables or reroutes those devices on focus loss, so every input test failed
    /// whenever the run was started from a terminal. The previous values are restored when the run finishes, and
    /// nothing is written to the project: only the live settings object changes.
    /// </summary>
    public sealed class FocusIndependentInput : ITestRunCallback
    {
        private InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editor;
#endif

        /// <summary>Remembers the focus rules and relaxes them for the whole run.</summary>
        public void RunStarted(ITest testsToRun)
        {
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editor = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        }

        /// <summary>Restores the focus rules that were active before the run.</summary>
        public void RunFinished(ITestResult testResults)
        {
            var settings = InputSystem.settings;
            settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = _editor;
#endif
        }

        /// <summary>No per-test setup is needed.</summary>
        public void TestStarted(ITest test) { }

        /// <summary>No per-test cleanup is needed.</summary>
        public void TestFinished(ITestResult result) { }
    }
}
