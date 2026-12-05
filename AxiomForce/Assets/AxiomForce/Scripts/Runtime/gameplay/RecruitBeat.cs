#nullable enable
using System;
using System.Linq;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>A story beat that adds an operative to the squad and teaches their signature ability on the spot.</summary>
    public sealed class RecruitBeat : MonoBehaviour
    {
        public Func<bool>? RecruitmentCondition;
        public Func<bool>? LessonCondition;
        public string Operative = "Oceanus";
        public string[] Lines = Array.Empty<string>();
        public float TriggerRadius = 140f;
        public bool Triggered { get; private set; }
        public bool Completed { get; private set; }
        public CodeLevel Level = null!;

        public event Action? LessonCompleted;

        private Vector2 _position;
        private float _time, _promptTimeout;
        private CyberShogun? _player;
        private GodotCanvasItem? _canvasItem;
        private bool _usingPad => InputPromptService.Instance?.IsGamepad ?? false;
        private bool _usingTouch;

        public Vector2 Position
        {
            get => _position;
            set
            {
                _position = value;
                transform.localPosition = Phase11Helper.ToUnity(value.x, value.y);
            }
        }

        private void Start()
        {
            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            _player = Level != null ? Level.Player : null;
            if (OperativeRoster.Current.LessonSeen(Operative))
            {
                Triggered = Completed = true;
                gameObject.SetActive(false);
            }
            else if (_player != null)
            {
                _player.AbilityUsed += OnAbilityUsed;
            }
            Redraw();
        }

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            _time += dt;
            Redraw();
            if (Completed || _player == null) return;
            if (!Triggered)
            {
                Vector2 offset = _player.GlobalPosition - Position;
                if (Mathf.Abs(offset.x) <= TriggerRadius && Mathf.Abs(offset.y) <= 400f) Trigger();
                return;
            }
            _promptTimeout -= dt;
            RefreshPrompt();
            if (_promptTimeout <= 0f) Level.HidePrompt();
        }

        public void Trigger()
        {
            if (Triggered || RecruitmentCondition?.Invoke() == false) return;
            Triggered = true;
            OperativeRoster.Current.Unlock(Operative);
            foreach (string line in Lines) Level.ShowDialogue(line, 6f);
            _promptTimeout = 45f;
            RefreshPrompt();
        }

        private void RefreshPrompt()
        {
            if (_player == null) return;
            string tag = OperativeRoster.AbilityTagOf(Operative) ?? "";
            var (name, hint) = Describe(tag);
            string binding = _usingTouch
                ? WildfireText.Get("WF_TOUCH_ABILITY", "Ability")
                : _usingPad
                    ? InputPromptService.Instance?.MarkedBinding("karate", true) ?? WildfireText.Binding("karate", true)
                    : WildfireText.Binding("karate", false);
            hint = WildfireText.Get("ABILITY_HINT_" + tag.ToUpperInvariant(), hint.Replace("Q", "{ability}")).Replace("{ability}", binding);
            name = WildfireText.Get("ABILITY_NAME_" + tag.ToUpperInvariant(), name);
            string active = _player.ActiveProfile.DisplayName;
            if (active == OperativeRoster.Normalize(Operative))
            {
                Level.ShowPrompt($"{name}: {hint}");
            }
            else
            {
                int slot = OperativeRoster.RosterOrder.ToList().IndexOf(OperativeRoster.Normalize(Operative)) + 1;
                string swap = _usingTouch
                    ? WildfireText.Get("WF_TOUCH_SWAP", "Squad")
                    : (InputPromptService.Instance?.MarkedBinding("squad_next") ?? "Tab") + (_usingPad ? "" : " / " + (InputPromptService.Instance?.Binding($"squad_slot_{slot}") ?? slot.ToString()));
                string template = WildfireText.Get("RECRUIT_SWAP_PROMPT", "{operative} JOINED - {swap}: swap, then {name}: {hint}");
                Level.ShowPrompt(template
                    .Replace("{operative}", Operative.ToUpperInvariant())
                    .Replace("{swap}", swap)
                    .Replace("{name}", name)
                    .Replace("{hint}", hint));
            }
        }

        private static (string Name, string Hint) Describe(string tag) => tag switch
        {
            LevelCatalog.Parry => ("KINETIC PARRY", "press Q just as an enemy shot lands to throw it back"),
            LevelCatalog.Douse => ("TIDAL TORRENT", "face the flames and press Q to put them out"),
            LevelCatalog.Slam => ("TECTONIC SLAM", "stand beside heavy rubble and press Q to shatter it"),
            LevelCatalog.Resonate => ("HARMONIC PULSE", "press Q near a sonic lock to open it"),
            LevelCatalog.Phase => ("PHASE BLINK", "press Q to slip through lasers and hazards"),
            _ => ("SOLAR BULWARK", "press Q to absorb heat and incoming fire")
        };

        private void OnAbilityUsed(string tag)
        {
            if (!Triggered || Completed || _player == null) return;
            if (_player.ActiveProfile.DisplayName != OperativeRoster.Normalize(Operative) || tag != OperativeRoster.AbilityTagOf(Operative)) return;
            if (LessonCondition?.Invoke() == false) return;
            CompleteLesson();
        }

        public void CheckLessonSuccess()
        {
            if (Triggered && !Completed && LessonCondition?.Invoke() == true) CompleteLesson();
        }

        private void CompleteLesson()
        {
            Completed = true;
            OperativeRoster.Current.MarkLessonSeen(Operative);
            Level.HidePrompt();
            Level.ShowDialogue(WildfireText.Get("RECRUIT_LESSON_COMPLETE", "Ability ready. Swap operatives using your squad controls."), 5f);
            LessonCompleted?.Invoke();
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_player != null) _player.AbilityUsed -= OnAbilityUsed;
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(GodotCanvas _canvas)
        {
            if (Triggered) return;
            var tc = OperativeRegistry.GetProfile(Operative).ThemeColor;
            float pulse = 1f + Mathf.Sin(_time * 3f) * 0.12f;
            for (int i = 0; i < 4; i++)
                _canvas.DrawRect(-14f - i * 6f, -420f, 28f + i * 12f, 420f, Phase11Helper.ToCanvasColor(tc.R, tc.G, tc.B, 0.07f * pulse));
            _canvas.DrawCircle(0f, -60f, 26f * pulse, Phase11Helper.ToCanvasColor(tc.R, tc.G, tc.B, 0.35f));
            _canvas.DrawArc(0f, -60f, 40f * pulse, 0f, Mathf.PI * 2f, 36, Phase11Helper.ToCanvasColor(tc.R, tc.G, tc.B, 0.8f), 3f);
        }
    }
}
