#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using AxiomForce.GodotCompat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Records guest menu focus, modal ownership and synthesized audio after real device input.</summary>
    public sealed class Phase8InputParityTests
    {
        /// <summary>Exercises the same device sequence as the p8_input native Godot job.</summary>
        [UnityTest]
        public IEnumerator GuestMenuRoutesKeyboardControllerAndTouch()
        {
            if (ManagerRoot.Instance != null) UnityEngine.Object.Destroy(ManagerRoot.Instance.gameObject);
            if (FrontEndHost.Instance != null) UnityEngine.Object.Destroy(FrontEndHost.Instance.gameObject);
            yield return null;

            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var touch = InputSystem.AddDevice<Touchscreen>();
            var checkpoints = new List<string>();
            var expected = new List<(string Step, string Focus, string Panel, string Cues)>();
            var actual = new List<(string Step, string Focus, string Panel, string Cues)>();
            var previous = new GodotAudioPlayback?[8];
            bool driveAudio = GodotAudio.DriveFromUpdate;
            try
            {
                yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
                Assert.That(InputPromptService.Instance, Is.Not.Null, "Boot must own the input service for this capture.");
                FrontEndHost.Open("main_menu");
                var menu = FrontEndHost.Instance!.GetComponentInChildren<FrontEndMainMenu>();
                var soundRoot = UISoundManager.Instance!.transform;
                // Inspect started playbacks without letting a slow editor frame expire a 40 ms cue.
                GodotAudio.DriveFromUpdate = false;
                Canvas.ForceUpdateCanvases();
                yield return null;

                Assert.That(menu.GetButton("ButtonContainer/Play").IsInteractable(), Is.False);
                Assert.That(menu.GetButton("ButtonContainer/Roster").IsInteractable(), Is.False);
                Sample(2, "guest", "Play", "", "");
                yield return KeyTap(Key.DownArrow);
                Sample(8, "keyboard_roster", "Roster", "", "");
                yield return KeyTap(Key.DownArrow);
                Sample(14, "keyboard_instructions", "Instructions", "", "40");
                yield return KeyTap(Key.DownArrow);
                Sample(20, "keyboard_settings", "Settings", "", "40");
                yield return KeyTap(Key.Enter);
                Sample(26, "keyboard_open", "ApplyButton", "SettingsPopup", "40,40,60,60");

                yield return ControllerTap(GamepadButton.East);
                Sample(32, "controller_cancel", "Play", "", "40");
                var instructions = menu.GetButton("ButtonContainer/Instructions");
                var rect = (RectTransform)instructions.transform;
                var raycaster = menu.GetComponentInParent<GraphicRaycaster>();
                var point = RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, rect.TransformPoint(rect.rect.center));
                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = TouchPhase.Began, position = point });
                yield return null;
                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = TouchPhase.Ended, position = point });
                yield return null;
                yield return null;
                Sample(38, "touch_open", "CloseButton", "InstructionsPopup", "40,40,40,40,60,60");

                yield return ControllerTap(GamepadButton.South);
                Sample(44, "controller_submit", "Play", "", "60");

                string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                string output = Path.Combine(repo, "parity", "runs", "p8", "unity_input", "p8_input");
                Directory.CreateDirectory(output);
                File.WriteAllLines(Path.Combine(output, "events.jsonl"), checkpoints);
                CollectionAssert.AreEqual(expected, actual);

                // Captures each operation in the same logical frame as the native fixture.
                void Sample(int frame, string step, string focus, string panel, string cues)
                {
                    var emitted = new List<int>();
                    for (int i = 0; i < previous.Length; i++)
                    {
                        var player = soundRoot.Find($"UIAudioPlayer_{i}").GetComponent<GodotAudioStreamPlayer>();
                        var playbacks = player.State.Playbacks;
                        if (playbacks.Count == 0) continue;
                        var playback = playbacks[playbacks.Count - 1];
                        if (ReferenceEquals(playback, previous[i])) continue;
                        previous[i] = playback;
                        emitted.Add((int)Math.Round(player.Stream!.GetLength() * 1000));
                    }
                    emitted.Sort();
                    var selected = EventSystem.current?.currentSelectedGameObject?.name ?? "";
                    string currentPanel = menu.CurrentPanel ?? "";
                    string durations = step == "guest" ? "" : string.Join(",", emitted);
                    expected.Add((step, focus, panel, cues));
                    actual.Add((step, selected, currentPanel, durations));
                    checkpoints.Add(JsonSerializer.Serialize(new
                    {
                        f = frame, type = "query", scenario = "guest_menu_input", step,
                        focus = selected, panel = currentPanel, cues_ms = durations,
                    }));
                    GodotAudio.MixFrame();
                }
            }
            finally
            {
                GodotAudio.DriveFromUpdate = driveAudio;
                InputSystem.RemoveDevice(touch);
                InputSystem.RemoveDevice(gamepad);
                InputSystem.RemoveDevice(keyboard);
            }

            // Allows the Input System and the front-end host one full update for press and release.
            IEnumerator KeyTap(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
            }

            // Allows physical controller bindings to drive the same route as a connected gamepad.
            IEnumerator ControllerTap(GamepadButton button)
            {
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(button));
                yield return null;
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return null;
                yield return null;
            }
        }
    }
}
