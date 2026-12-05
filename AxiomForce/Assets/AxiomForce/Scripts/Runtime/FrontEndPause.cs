#nullable enable
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Owns the pause overlay and restores the exact time, cursor, prompts and selection it acquired.</summary>
    internal sealed class FrontEndPause : MonoBehaviour
    {
        private const string Panel = "ColorRect2/VBoxContainer/";
        private FrontEndScreen _screen = null!;

        /// <summary>Freezes gameplay, binds pause actions, and returns its one-shot cleanup.</summary>
        internal static Action Bind(FrontEndScreen screen)
        {
            var pause = screen.gameObject.AddComponent<FrontEndPause>();
            pause._screen = screen;
            float timeScale = Time.timeScale;
            var mouse = GodotMouse.Mode;
            var prompt = InputPromptService.Instance;
            string context = prompt?.Context ?? "platformer";
            string[] actions = prompt?.ContextActions.ToArray() ?? Array.Empty<string>();
            var manager = GameManager.Instance;
            var state = manager?.CurrentState ?? GameManager.State.Gameplay;
            Time.timeScale = 0;
            GodotMouse.Mode = GodotMouseMode.Visible;
            manager?.SetGameState(GameManager.State.Paused);
            prompt?.SetContext("menu", "ui_up", "ui_down", "ui_accept", "escape");
            screen.Node("ColorRect2")?.gameObject.SetActive(true);
            // The authored shader samples the underlying screen at LOD zero.
            if (screen.Node("ColorRect")?.GetComponent<Graphic>() is { } overlay)
            {
                overlay.color = Color.clear;
                overlay.raycastTarget = true;
            }
            screen.Back = () => screen.Host.Resume();
            pause.Wire("Resume", () => screen.Host.Resume());
            pause.Wire("Restart", () => screen.Host.Load(SceneManager.GetActiveScene().path));
            pause.Wire("LevelSelection", () => screen.Host.Load("res://scenes/main_menu/level_selection.tscn"));
            pause.Wire("MainMenu", () => screen.Host.Load("res://scenes/main_menu/main_menu.tscn"));
            screen.Focus(screen.Node(Panel + "Resume")?.GetComponent<Button>());
            if (LocaleService.Instance is { } locale) locale.LanguageChanged += pause.Localize;
            pause.Localize("");
            return Restore;

            // Restore ownership before the destination's screen configures its own input and cursor.
            void Restore()
            {
                Time.timeScale = timeScale;
                GodotMouse.Mode = mouse;
                prompt?.SetContext(context, actions);
                manager?.SetGameState(state);
            }
        }

        /// <summary>Connects an authored pause button to the corresponding navigation action.</summary>
        private void Wire(string name, Action action) =>
            _screen.Node(Panel + name)?.GetComponent<Button>()?.onClick.AddListener(() => action());

        /// <summary>Redraws pause captions in the current locale.</summary>
        private void Localize(string _)
        {
            Set("Title", "SYSTEM PAUSED");
            Set("Resume", "Resume Mission");
            Set("Restart", "Restart Level");
            Set("LevelSelection", "Return to Level Selection");
            Set("MainMenu", "Return to Main Menu");
        }

        /// <summary>Translates one caption using its Godot key.</summary>
        private void Set(string name, string source)
        {
            var caption = _screen.Label(Panel + name);
            if (caption != null) caption.text = LocaleService.Instance?.Translate(source) ?? source;
        }

        /// <summary>Stops language updates when the overlay is closed.</summary>
        private void OnDisable()
        {
            if (LocaleService.Instance is { } locale) locale.LanguageChanged -= Localize;
        }
    }
}
