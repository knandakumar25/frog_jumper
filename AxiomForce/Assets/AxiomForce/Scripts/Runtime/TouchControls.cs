using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace AxiomForce
{
    /// <summary>A scene-owned touch overlay that routes one joystick and independent button fingers into GameActions.</summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class TouchControls : MonoBehaviour
    {
        [SerializeField] private RectTransform _surface = null!;
        [SerializeField] private GoHudGraphic _joystick = null!;
        [SerializeField] private TouchButtonView _buttonPrefab = null!;

        private readonly HashSet<string> _hidden = new();
        private readonly Dictionary<string, TouchButtonView> _buttons = new();
        private readonly Dictionary<long, string> _fingers = new();
        private long? _stickFinger;
        private Vector2 _stickOrigin;
        private Vector2 _stickOffset;
        private GameActions? _actions;
        private LocaleService? _locale;
        private GameManager? _game;
        private TouchScreenMetrics? _forcedMetrics;
        private TouchScreenMetrics _metrics;
        private bool _wanted;
        private bool _suppressed;
        private bool _focused = true;
        private bool _applicationPaused;
        private bool _listening;

        /// <summary>The current play mode's reference control layout.</summary>
        public TouchLayout Layout { get; private set; } = TouchLayout.Platformer;

        /// <summary>The current logical geometry, useful for layout verification and scene-owned hints.</summary>
        public TouchGeometry Geometry { get; private set; } = null!;

        /// <summary>Whether this scene's control surface is visible.</summary>
        public bool Shown => _surface != null && _surface.gameObject.activeSelf;

        /// <summary>Notifies scene-owned hints when touch presentation changes.</summary>
        public event Action<bool>? ShownChanged;

        /// <summary>Instantiates the reusable prefab for a gameplay scene and binds it to Boot's services.</summary>
        public static TouchControls Create(TouchLayout layout, Transform? parent = null)
        {
            var prefab = Resources.Load<TouchControls>("Phase7/TouchControls");
            var controls = Instantiate(prefab, parent);
            controls.Bind(InputPromptService.Instance!.Actions, LocaleService.Instance);
            controls.UseLayout(layout);
            return controls;
        }

        /// <summary>Attaches the controls to the shared action service and locale of the owning scene.</summary>
        public void Bind(GameActions actions, LocaleService? locale)
        {
            Unsubscribe();
            _actions = actions;
            _locale = locale;
            if (isActiveAndEnabled) Subscribe();
        }

        /// <summary>Changes gameplay modes, releasing each previous finger before replacing the controls.</summary>
        public void UseLayout(TouchLayout layout)
        {
            ReleaseAll();
            Layout = layout;
            _hidden.Clear();
            foreach (var button in _buttons.Values)
            {
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }
            _buttons.Clear();
            foreach (var spec in layout.Buttons)
            {
                var button = Instantiate(_buttonPrefab, _surface);
                button.name = "Touch_" + spec.Action;
                _buttons.Add(spec.Action, button);
            }
            Reflow(_forcedMetrics ?? TouchScreenMetrics.Current);
        }

        /// <summary>Uses explicit viewport metrics for fixture capture or a host-provided display surface.</summary>
        public void SetMetrics(TouchScreenMetrics? metrics)
        {
            _forcedMetrics = metrics;
            Reflow(metrics ?? TouchScreenMetrics.Current);
        }

        /// <summary>Suppresses touch while an overlay covers the game, releasing every held action.</summary>
        public void SetSuppressed(bool suppressed)
        {
            _suppressed = suppressed;
            UpdateShown();
        }

        /// <summary>Hides or shows one button and compacts the arc and row around the remaining controls.</summary>
        public void SetButtonVisible(string action, bool visible)
        {
            if (!_buttons.ContainsKey(action)) return;
            if (visible ? _hidden.Remove(action) : _hidden.Add(action)) Reflow(_metrics);
        }

        /// <summary>Updates the visibility preference, used by touches and deliberate hardware input.</summary>
        public void SetWanted(bool wanted)
        {
            _wanted = wanted;
            UpdateShown();
        }

        /// <summary>Reveals touch controls, then captures the finger for an unoccupied round button or joystick zone.</summary>
        public void TouchBegan(long finger, Vector2 point)
        {
            SetWanted(true);
            if (!Shown || Geometry == null || finger == _stickFinger || _fingers.ContainsKey(finger)) return;
            foreach (var (action, rect) in Geometry.Buttons)
            {
                if ((point - rect.center).sqrMagnitude > rect.width * rect.width * .25f || _fingers.ContainsValue(action)) continue;
                _fingers.Add(finger, action);
                Publish();
                Redraw();
                return;
            }
            if (_stickFinger != null || !Geometry.Joystick.Contains(point)) return;
            _stickFinger = finger;
            _stickOrigin = point;
            DrawStick();
        }

        /// <summary>Follows the joystick's owning finger even if the drag leaves its initial zone.</summary>
        public void TouchMoved(long finger, Vector2 point)
        {
            if (!Shown || finger != _stickFinger) return;
            _stickOffset = Vector2.ClampMagnitude(point - _stickOrigin, Geometry.Radius);
            Publish();
            DrawStick();
        }

        /// <summary>Releases just the supplied finger, including canceled native touches.</summary>
        public void TouchEnded(long finger)
        {
            if (finger == _stickFinger)
            {
                _stickFinger = null;
                _stickOffset = Vector2.zero;
            }
            else if (!_fingers.Remove(finger)) return;
            Publish();
            Redraw();
        }

        /// <summary>Discards all pointer ownership and releases this overlay's contributions in one action update.</summary>
        public void ReleaseAll()
        {
            _fingers.Clear();
            _stickFinger = null;
            _stickOffset = Vector2.zero;
            _actions?.SetVirtualSource(this, null);
            Redraw();
        }

        /// <summary>Initializes platform visibility and binds the native pointer callbacks while the prefab is enabled.</summary>
        private void OnEnable()
        {
            _wanted = TouchVisibility.Initial(Application.isMobilePlatform);
            Subscribe();
            UpdateShown();
        }

        /// <summary>Releases held actions and event ownership on scene removal or deactivation.</summary>
        private void OnDisable() => Unsubscribe();

        /// <summary>Applies a resize, orientation, safe area, or pause change before the next draw.</summary>
        private void Update()
        {
            var metrics = _forcedMetrics ?? TouchScreenMetrics.Current;
            if (metrics != _metrics) Reflow(metrics);
            UpdateShown();
        }

        /// <summary>Releases ownership when the matching finger-up events might never arrive.</summary>
        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (!focused) ReleaseAll();
        }

        /// <summary>Clears active fingers before the mobile app is backgrounded.</summary>
        private void OnApplicationPause(bool paused)
        {
            _applicationPaused = paused;
            UpdateShown();
        }

        /// <summary>Subscribes to EnhancedTouch without installing touch-to-mouse simulation.</summary>
        private void Subscribe()
        {
            if (_listening) return;
            _listening = true;
            _game = GameManager.Instance;
            if (_game != null) _game.StateChanged += OnGameState;
            if (_locale != null) _locale.LanguageChanged += OnLanguageChanged;
            if (_actions != null)
            {
                _actions.HardwareObserved += OnHardware;
                _actions.DeviceChanged += OnDeviceChange;
            }
            EnhancedTouchSupport.Enable();
            Touch.onFingerDown += OnFingerDown;
            Touch.onFingerMove += OnFingerMove;
            Touch.onFingerUp += OnFingerUp;
        }

        /// <summary>Unwires the active scene callbacks and releases only this overlay's actions.</summary>
        private void Unsubscribe()
        {
            ReleaseAll();
            if (!_listening) return;
            _listening = false;
            if (_game != null) _game.StateChanged -= OnGameState;
            if (_locale != null) _locale.LanguageChanged -= OnLanguageChanged;
            if (_actions != null)
            {
                _actions.HardwareObserved -= OnHardware;
                _actions.DeviceChanged -= OnDeviceChange;
            }
            Touch.onFingerDown -= OnFingerDown;
            Touch.onFingerMove -= OnFingerMove;
            Touch.onFingerUp -= OnFingerUp;
            EnhancedTouchSupport.Disable();
        }

        /// <summary>Maps native IDs so two digitizers with matching touch IDs cannot claim the same finger.</summary>
        private static long Id(Finger finger) => ((long)finger.screen.deviceId << 32) | (uint)finger.currentTouch.touchId;

        /// <summary>Converts the actual screen point at touch start and honors focus state.</summary>
        private void OnFingerDown(Finger finger)
        {
            if (!_focused) return;
            var metrics = _forcedMetrics ?? TouchScreenMetrics.Current;
            if (metrics != _metrics) Reflow(metrics);
            TouchBegan(Id(finger), _metrics.ToCanvas(finger.screenPosition));
        }

        /// <summary>Routes native movement through the same pointer-ownership path as deterministic fixtures.</summary>
        private void OnFingerMove(Finger finger) => TouchMoved(Id(finger), _metrics.ToCanvas(finger.screenPosition));

        /// <summary>Ends ownership for normal releases and cancellations from EnhancedTouch.</summary>
        private void OnFingerUp(Finger finger) => TouchEnded(Id(finger));

        /// <summary>Hides and releases touch holds for deliberate keyboard, pad and real mouse events.</summary>
        private void OnHardware(HardwareInput input)
        {
            if (InputPromptService.HidesTouch(input)) SetWanted(false);
        }

        /// <summary>Clears fingers if a touchscreen disappears before it sends its final releases.</summary>
        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Touchscreen && change is InputDeviceChange.Removed or InputDeviceChange.Disconnected or InputDeviceChange.Disabled)
                ReleaseAll();
        }

        /// <summary>Applies gameplay pause immediately instead of waiting for the next frame.</summary>
        private void OnGameState(GameManager.State _) => UpdateShown();

        /// <summary>Refreshes touch labels alone on a locale change, preserving every finger hold.</summary>
        private void OnLanguageChanged(string _) => Redraw();

        /// <summary>Applies desired, host and pause visibility while releasing hidden controls.</summary>
        private void UpdateShown()
        {
            if (_surface == null) return;
            bool show = _wanted && !_suppressed && !_applicationPaused && Time.timeScale != 0 &&
                _game?.CurrentState != GameManager.State.Paused;
            if (Shown == show) return;
            if (!show) ReleaseAll();
            _surface.gameObject.SetActive(show);
            ShownChanged?.Invoke(show);
        }

        /// <summary>Rebuilds layout from current measurements and drops holds anchored to the previous geometry.</summary>
        private void Reflow(TouchScreenMetrics metrics)
        {
            ReleaseAll();
            _metrics = metrics;
            Geometry = TouchGeometry.Calculate(Layout, metrics, _hidden);
            GetComponent<Canvas>().scaleFactor = metrics.Scale;
            TouchGeometry.Place((RectTransform)_joystick.transform, Geometry.Joystick);
            foreach (var (action, button) in _buttons)
            {
                bool visible = Geometry.Buttons.TryGetValue(action, out var position);
                button.gameObject.SetActive(visible);
                if (visible) TouchGeometry.Place(button.Rect, position);
            }
            Redraw();
        }

        /// <summary>Feeds the original stick and the held buttons into a single coherent action source.</summary>
        private void Publish()
        {
            var vector = _stickOffset / Geometry.Radius;
            if (vector.magnitude < .12f) vector = Vector2.zero;
            var strengths = Layout.StickStrengths(vector);
            foreach (string action in _fingers.Values) strengths[action] = 1;
            _actions?.SetVirtualSource(this, strengths);
        }

        /// <summary>Redraws the joystick and updates the localized held or idle button captions.</summary>
        private void Redraw()
        {
            if (Geometry == null) return;
            DrawStick();
            foreach (var button in Layout.Buttons)
                if (Geometry.Buttons.TryGetValue(button.Action, out var rect) && _buttons.TryGetValue(button.Action, out var view))
                    view.Draw(button, rect.width, _fingers.ContainsValue(button.Action), _locale);
        }

        /// <summary>Uses the FOLLOW-mode origin while held and the centre of its zone at rest.</summary>
        private void DrawStick()
        {
            Vector2 centre = _stickFinger == null ? Geometry.Joystick.size * .5f : _stickOrigin - Geometry.Joystick.position;
            _joystick.SetStick(centre, centre + _stickOffset, Geometry.Radius, _stickFinger != null);
        }
    }
}
