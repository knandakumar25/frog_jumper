using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Renders the shipped Phase 7 prefabs and matches the reference fixture's device and touch sequence.</summary>
    public sealed class Phase7UiParityScene : IParityScene
    {
        private static readonly string[] Context = { "ui_up", "ui_down", "ui_accept", "ui_cancel", "iso_primary_attack", "world_defend" };
        private static readonly TouchLayout[] Layouts = { TouchLayout.Platformer, TouchLayout.Isometric, TouchLayout.World };
        private static readonly string[] First = { "jump", "iso_primary_attack", "world_attack" };
        private static readonly string[] Second = { "attack", "iso_special_ability", "world_dodge" };
        private static readonly string[] Left = { "left", "iso_move_left", "world_left" };
        private static readonly string[] Up = { "jump", "iso_move_up", "world_up" };
        private static readonly int[] Styles = { 0, 5, 6, 1, 2, 3, 0 };

        private readonly List<ParityEvent> _events = new();
        private readonly InputPromptService _prompts;
        private readonly PromptBanner _banner;
        private readonly TouchScreenMetrics _metrics;
        private readonly Gamepad _pad;
        private TouchControls? _touch;
        private int _mode;

        /// <inheritdoc/>
        public GameObject Root { get; }

        /// <inheritdoc/>
        public Camera Camera { get; }

        /// <summary>Builds the production UI beneath an independent camera sized by the standard parity runner.</summary>
        public Phase7UiParityScene()
        {
            Root = new GameObject("Phase7Ui");
            var cameraNode = new GameObject("Camera");
            cameraNode.transform.SetParent(Root.transform, false);
            cameraNode.transform.localPosition = new(0, 0, -10);
            Camera = cameraNode.AddComponent<Camera>();
            _pad = InputSystem.AddDevice<Gamepad>();
            Root.AddComponent<Phase7FixtureDevice>().Device = _pad;
            var pixels = GodotViewport.PixelSize!.Value;
            _metrics = ReferenceDisplay(pixels);
            var locale = Root.AddComponent<LocaleService>();
            locale.Initialize();
            _prompts = Root.AddComponent<InputPromptService>();
            _prompts.Initialize();
            _prompts.SetContext("phase7", Context);
            _banner = Object.Instantiate(Resources.Load<PromptBanner>("Phase7/PromptBanner"), Root.transform);
            PutInCamera(_banner.GetComponent<Canvas>());
            _banner.SetMetrics(_metrics);
            _banner.Bind(_prompts);
        }

        /// <summary>Replays the Windows recorder's window-local safe areas in Unity's bottom-left coordinates.</summary>
        private static TouchScreenMetrics ReferenceDisplay(Vector2Int pixels)
        {
            // The Godot fixture's window extends 480 px beyond the usable right edge at 2400x1080,
            // and 72 px below the usable bottom edge at 1600x1200, as recorded by its bounds events.
            Rect safe = pixels switch
            {
                { x: 2400, y: 1080 } => new Rect(0, 0, 1920, 1080),
                { x: 1600, y: 1200 } => new Rect(0, 72, 1600, 1128),
                _ => new Rect(0, 0, pixels.x, pixels.y)
            };
            return new(pixels, safe, 144, ScreenOrientation.LandscapeLeft);
        }

        /// <inheritdoc/>
        public void Tick(int tick)
        {
            if (tick is >= 1 and <= 7)
            {
                if (tick > 1) _prompts.ObserveInput(new(_pad));
                _prompts.SetStyle(Styles[tick - 1], false);
                Add("prompt", ("text", _prompts.GetContextText()), ("rich", _prompts.GetRichContextText(18)));
                var glyphs = _banner.GetComponentsInChildren<RawImage>();
                Assert.That(glyphs, Has.Length.EqualTo(tick is >= 2 and <= 6 ? 8 : 0));
                foreach (var glyph in glyphs)
                    Assert.That(((Texture2D)glyph.texture).mipmapCount, Is.GreaterThan(1));
            }
            if (tick == 8) _banner.gameObject.SetActive(false);
            if (tick >= 9)
            {
                switch ((tick - 9) % 4)
                {
                    case 0: Place((tick - 9) / 4); break;
                    case 1: Hold(); break;
                    case 2: Cancel(); break;
                    case 3:
                        _touch!.gameObject.SetActive(false);
                        _touch.transform.SetParent(null);
                        Object.Destroy(_touch.gameObject);
                        break;
                }
            }
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Instantiates the production touch prefab and records all measured logical rectangles.</summary>
        private void Place(int mode)
        {
            _mode = mode;
            _touch = TouchControls.Create(Layouts[mode], Root.transform);
            PutInCamera(_touch.GetComponent<Canvas>());
            var trace = _touch.gameObject.AddComponent<ParityNode2D>();
            trace.TypeName = "CanvasLayer";
            trace.ParityPath = "TouchControls";
            // Godot records the CanvasLayer, which remains enabled when its child surface is suppressed.
            trace.Extra = node => { node.Visible = true; node.Extra["layer"] = 20; };
            _touch.SetMetrics(_metrics);
            _touch.SetWanted(true);
            Add("layout", ("name", Layouts[mode].Name), ("dpi", (int)_metrics.Dpi));
            Bounds("Joystick", _touch.Geometry.Joystick);
            foreach (var spec in Layouts[mode].Buttons)
                Bounds("Touch_" + spec.Action, _touch.Geometry.Buttons[spec.Action]);
        }

        /// <summary>Holds two action buttons and a diagonal drag using the same positions and indices as Godot.</summary>
        private void Hold()
        {
            var touch = _touch!;
            var centre = touch.Geometry.Joystick.center;
            touch.TouchBegan(10, centre);
            touch.TouchMoved(10, centre + new Vector2(-.6f, -.8f) * touch.Geometry.Radius);
            touch.TouchBegan(11, touch.Geometry.Buttons[First[_mode]].center);
            touch.TouchBegan(12, touch.Geometry.Buttons[Second[_mode]].center);
            Strengths("held");
        }

        /// <summary>Cancels one finger, then suppresses the remaining active fingers in the overlay.</summary>
        private void Cancel()
        {
            _touch!.TouchEnded(11);
            Strengths("canceled");
            _touch.SetSuppressed(true);
            Strengths("suppressed");
        }

        /// <summary>Converts an overlay canvas to the same camera coordinates for the off-screen screenshot.</summary>
        private void PutInCamera(Canvas canvas)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera;
            var rect = (RectTransform)canvas.transform;
            rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = _metrics.View;
            rect.localScale = Vector3.one / 100;
            rect.localPosition = new Vector3(-_metrics.View.x / 200, _metrics.View.y / 200, 0);
        }

        /// <summary>Emits the rounding used by the native reference for each uGUI position.</summary>
        private void Bounds(string action, Rect rect) =>
            Add("bounds", ("action", action), ("x", Mathf.RoundToInt(rect.x * 10)), ("y", Mathf.RoundToInt(rect.y * 10)),
                ("w", Mathf.RoundToInt(rect.width * 10)), ("h", Mathf.RoundToInt(rect.height * 10)));

        /// <summary>Emits representative held and strength values after each simultaneous or interrupted touch.</summary>
        private void Strengths(string step)
        {
            foreach (string action in new[] { First[_mode], Second[_mode], Left[_mode], Up[_mode] })
                Add("hold", ("step", step), ("action", action), ("held", _prompts.Actions.IsHeld(action)),
                    ("strength_milli", Mathf.RoundToInt(_prompts.Actions.Strength(action) * 1000)));
        }

        /// <summary>Collects the passive events that the parity runner writes at the current tick.</summary>
        private void Add(string type, params (string Key, object Value)[] fields)
        {
            var item = new ParityEvent { Type = type };
            foreach (var field in fields) item.Fields.Add(field.Key, field.Value);
            _events.Add(item);
        }

        /// <inheritdoc/>
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var result = _events.ToArray();
            _events.Clear();
            return result;
        }

        /// <inheritdoc/>
        public void Input(string action, bool pressed, float strength) =>
            Assert.Fail($"Unexpected generic parity input for Phase 7: {action}");
    }
}
