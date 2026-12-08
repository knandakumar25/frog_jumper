using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Plays the title screen's entrance, observes title input, and opens the main menu.</summary>
    public sealed class FrontEndHome : MonoBehaviour
    {
        private const string Center = "CenterContainer/VBoxContainer/";
        private const string Title = "app://assets/images/axiom_force_title_2d";
        private static readonly Color PromptColor = new(0f, .94f, 1f, .95f);
        private FrontEndScreen _screen;
        private TMP_Text _prompt;
        private Graphic _fade;
        private bool _transitioning;
        private float _elapsed;

        /// <summary>Attaches the presentation to the converted the original title layout.</summary>
        public static void Bind(FrontEndScreen screen)
        {
            var home = screen.gameObject.AddComponent<FrontEndHome>();
            home._screen = screen;
            home._prompt = screen.Node(Center + "PromptLabel")?.GetComponent<TMP_Text>();
            home._fade = screen.Node("FadeOverlay")?.GetComponent<Graphic>();
            screen.Submit = home.BeginTransition;
            screen.SubmitAction = "home_start";
            Global.Instance?.PlayHomeMusic();
            var prompts = InputPromptService.Instance;
            prompts?.SetContext("menu", "home_start");
            if (prompts != null) prompts.PromptsChanged += home.RefreshPrompt;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged += home.RefreshLocale;
            home.RefreshLocale("");
            home.StartCoroutine(home.FadeTo(1f, 0f, .6f));
        }

        /// <summary>Refreshes text and selects the shipped localized logo, with the English asset as fallback.</summary>
        private void RefreshLocale(string _)
        {
            var locale = LocaleService.Instance;
            var logo = _screen.Node(Center + "TitleLogo")?.GetComponent<RawImage>();
            if (logo != null)
            {
                string translated = $"{Title}_{locale?.Language.Key}.png";
                logo.texture = AssetPaths.Load<Texture2D>(translated) ?? AssetPaths.Load<Texture2D>(Title + ".png");
                logo.enabled = logo.texture != null;
            }
            var version = _screen.Node("BottomMarginContainer/VersionLabel")?.GetComponent<TMP_Text>();
            if (version != null)
            {
                version.font = AssetPaths.LoadTmpFont("app://assets/fonts/Rajdhani-Bold.ttf") ?? version.font;
                version.fontSize = 14;
                version.color = new Color(.7f, .8f, .95f, .6f);
                version.text = $"v1.0.4  |  {FrontEndMenuWidgets.Translate("RESISTANCE PROTOCOL ACTIVE")}  |  {FrontEndMenuWidgets.Translate("AXIOM FORCE")}";
            }
            if (_prompt != null)
            {
                _prompt.font = AssetPaths.LoadTmpFont("app://assets/fonts/Orbitron-VariableFont.ttf") ?? _prompt.font;
                _prompt.fontSize = 20;
            }
            RefreshPrompt();
        }

        /// <summary>Renders a keyboard prompt or the controller family associated with the latest input.</summary>
        private void RefreshPrompt()
        {
            if (_transitioning || _prompt == null) return;
            var prompts = InputPromptService.Instance;
            string select = FrontEndMenuWidgets.Translate("Select");
            string marked = prompts == null ? "Enter" : prompts.MarkedBinding("home_start");
            FrontEndMenuWidgets.SetPrompt(_prompt, $"{select}: [ {marked} ]", PromptColor, 27);
        }

        /// <summary>Pulses the prompt and accepts a new key, click, touch, or controller actuation.</summary>
        private void Update()
        {
            if (_transitioning) return;
            _elapsed += Time.unscaledDeltaTime;
            float alpha = .35f + .65f * (Mathf.Sin(_elapsed * 3.5f) * .5f + .5f);
            if (_prompt != null) FrontEndMenuWidgets.SetPromptOpacity(_prompt, alpha);

            bool pressed = Keyboard.current?.allKeys.Any(key => key.wasPressedThisFrame) == true
                || Mouse.current?.leftButton.wasPressedThisFrame == true
                || Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true
                || Gamepad.all.Any(Activated);
            if (pressed) BeginTransition();
        }

        /// <summary>Checks controller buttons and the reference's half-travel axis threshold.</summary>
        private static bool Activated(Gamepad pad) => pad.allControls.Any(control =>
            control is ButtonControl button && button.wasPressedThisFrame)
            || Mathf.Abs(pad.leftStick.x.ReadValue()) > .5f || Mathf.Abs(pad.leftStick.y.ReadValue()) > .5f
            || Mathf.Abs(pad.rightStick.x.ReadValue()) > .5f || Mathf.Abs(pad.rightStick.y.ReadValue()) > .5f
            || pad.leftTrigger.ReadValue() > .5f || pad.rightTrigger.ReadValue() > .5f;

        /// <summary>Consumes further title input while the single confirmation and transition are playing.</summary>
        private void BeginTransition()
        {
            if (_transitioning || !isActiveAndEnabled) return;
            _transitioning = true;
            UISoundManager.Instance?.PlayClickSound();
            UISoundManager.Instance?.PlayTransitionSound();
            if (_prompt != null) FrontEndMenuWidgets.SetPrompt(_prompt,
                FrontEndMenuWidgets.Translate("// SYSTEM INITIALIZED //"), new Color(1f, 0f, .5f), 27);
            StopAllCoroutines();
            StartCoroutine(OpenMenu());
        }

        /// <summary>Waits for the authored fade before transferring navigation to the menu.</summary>
        private IEnumerator OpenMenu()
        {
            yield return FadeTo(_fade == null || !_fade.gameObject.activeSelf ? 0f : _fade.color.a, 1f, .4f);
            _screen.Host.Show("main_menu");
        }

        /// <summary>Interpolates the black overlay using unscaled UI time.</summary>
        private IEnumerator FadeTo(float start, float end, float seconds)
        {
            if (_fade == null) yield break;
            _fade.transform.SetAsLastSibling();
            _fade.gameObject.SetActive(true);
            _fade.raycastTarget = end > 0f;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                _fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(start, end, t / seconds));
                yield return null;
            }
            _fade.color = new Color(0f, 0f, 0f, end);
            _fade.gameObject.SetActive(end > 0f);
        }

        /// <summary>Detaches persistent presentation services when the title closes.</summary>
        private void OnDestroy()
        {
            if (InputPromptService.Instance is { } prompts) prompts.PromptsChanged -= RefreshPrompt;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged -= RefreshLocale;
        }
    }
}
