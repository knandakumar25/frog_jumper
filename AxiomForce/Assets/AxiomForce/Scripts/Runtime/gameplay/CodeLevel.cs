#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using AxiomForce.GodotCompat;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Common contract for arrival intros and aftermath epilogues attached by missions.</summary>
    public interface IMissionOverlay
    {
        event Action Finished;
    }

    /// <summary>
    /// Base class for the campaign's code-built side-scrolling missions.
    /// Owns backdrop/parallax, world/actor containers, squad-aware player and camera, combat HUD, mission HUD,
    /// checkpoint shrines, chasm recovery, optional memory fragments, music, pause routing, and mission completion.
    /// </summary>
    public abstract class CodeLevel : MonoBehaviour
    {
        // ─── Level definition (override in subclasses) ───────────────────────────
        protected virtual bool IsCityOperation => false;
        protected virtual string CityOperationTitle => "";
        protected virtual void OnCityOperationFinished(int score) { }
        protected abstract int MissionNumber { get; }
        protected virtual RectInt WorldBounds => new RectInt(0, -1300, 9460, 2120);
        protected abstract Vector2 StartPosition { get; }
        protected virtual string? BackdropPath => null;
        protected virtual SkylinePalette SkylinePalette => SkylinePalette.Night;
        protected virtual Color PlatformTint => Color.white;
        public virtual string MusicPath => "res://assets/music/Sakura-Girl-Yay-chosic.com_.mp3";
        protected virtual IEnumerable<(string Name, Vector2 Position)> Shrines => Array.Empty<(string, Vector2)>();
        protected virtual IEnumerable<Vector2> FragmentPositions => Array.Empty<Vector2>();
        protected abstract void BuildGeometry();
        protected virtual void BuildObjectives() { }
        protected virtual void BuildHazards() { }
        protected virtual void SpawnEnemies() { }
        protected virtual void OnLevelReady() { }
        protected virtual void UpdateMission() { }
        protected virtual void OnRecoveryStarting() { }
        protected virtual void OnRecoveryCompleted() { }
        protected virtual bool CanActivateCheckpoint(PalaceObjective shrine) => true;
        protected virtual string ComputeObjective() => "Reach the end of the mission";
        protected virtual string IntroLine() => "";
        protected virtual string TitleCardTitle(string narrativeTitle) => narrativeTitle;
        protected virtual string TitleCardObjective(string narrativeObjective) => narrativeObjective;
        protected virtual string CompletionLine => "MISSION COMPLETE";

        // ─── Public state ────────────────────────────────────────────────────────
        public PalaceOperative Player => _player;
        public bool MissionComplete { get; protected set; }
        public int MemoryFragmentsFound { get; private set; }
        public int FragmentTotal => _fragments.Count;
        public string CurrentObjective { get; protected set; } = "";
        public Vector2 CheckpointPosition => _checkpoint;
        protected LevelGameManager Score => _gameManager;
        protected GodotCamera2D Camera => _camera;
        public MissionSpeechQueue Speech { get; private set; } = null!;
        public bool ArrivalActive { get; private set; }

        public bool SpeechSuspended => !gameObject.activeInHierarchy || ArrivalActive || _recovering ||
            MissionComplete || Time.timeScale == 0f || _player == null || _player.CurrentHealth <= 0f;

        protected const float FeetOffset = 46f;
        private const float KillMargin = 130f;

        private PalaceOperative _player = null!;
        private GodotCamera2D _camera = null!;
        protected Transform World = null!;
        protected Transform Actors = null!;
        private LevelGameManager _gameManager = null!;
        private SkylineBackdrop? _skyline;
        private PaintedBackdrop? _painted;
        private GodotAudioStreamPlayer? _musicPlayer;
        private TMP_Text? _objectiveLabel;
        private TMP_Text? _fragmentLabel;
        private TMP_Text? _dialogueLabel;
        private GameObject? _dialoguePanel;
        private TMP_Text? _controlsLabel;
        private TMP_Text? _promptLabel;
        private GameObject? _promptPanel;
        private TouchControls? _touchControls;
        private readonly List<PalaceObjective> _fragments = new List<PalaceObjective>();
        private readonly List<PalaceObjective> _checkpoints = new List<PalaceObjective>();
        private Vector2 _checkpoint;
        private float _dialogueRemaining;
        private bool _finishing;
        private bool _recovering;
        private bool _usingPad => InputPromptService.Instance?.IsGamepad ?? false;
        private bool _usingTouch;
        private OperativeRoster? _hintRoster;
        private CyberVictoryScorecard? _scorecard;
        private int _maxCombo = 1;
        private bool _initialized;

        protected string ContextBinding(string action) => _usingTouch
            ? WildfireText.Get("WF_TOUCH_" + action.ToUpperInvariant(), action == "karate" ? "Ability" : action)
            : WildfireText.Binding(action, _usingPad);

        protected string ContextGlyph(string action) => _usingTouch || !_usingPad
            ? ContextBinding(action)
            : InputPromptService.Instance?.MarkedBinding(action, true) ?? ContextBinding(action);

        // ─── Lifecycle ───────────────────────────────────────────────────────────

        protected virtual void Start() => EnsureInitialized();

        /// <summary>Builds backdrop, geometry, player, HUD, props, enemies, and audio once.</summary>
        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (!IsCityOperation)
                CampaignProgress.PrepareMission(MissionNumber, OperativeRoster.Current.Active);
            _checkpoint = StartPosition;

            GameplayCamera.EnsureFor(transform);
            BuildBackdrop();

            var worldGo = new GameObject("PalaceGeometry");
            worldGo.transform.SetParent(transform, false);
            World = worldGo.transform;

            var actorsGo = new GameObject("Actors");
            actorsGo.transform.SetParent(transform, false);
            Actors = actorsGo.transform;

            BuildGeometry();
            AddCeiling();
            BuildPlayer();

            var gmGo = new GameObject("GameManager");
            gmGo.transform.SetParent(transform, false);
            _gameManager = gmGo.AddComponent<LevelGameManager>();

            var hudPrefab = Resources.Load<GameObject>("Phase9/cyber_combat_hud");
            if (hudPrefab != null)
            {
                var hudGo = Instantiate(hudPrefab, transform, false);
                hudGo.name = "CyberCombatHud";
            }

            var scorePrefab = Resources.Load<GameObject>("Phase9/cyber_victory_scorecard");
            if (scorePrefab != null)
            {
                var scoreGo = Instantiate(scorePrefab, transform, false);
                scoreGo.name = "CyberVictoryScorecard";
                _scorecard = scoreGo.GetComponent<CyberVictoryScorecard>();
            }
            _player.ComboChanged += combo => _maxCombo = Mathf.Max(_maxCombo, combo);

            BuildObjectives();
            BuildShrines();
            BuildFragments();
            BuildHazards();
            SpawnEnemies();
            BuildUserInterface();
            BuildAudioAndPause();

            var speechGo = new GameObject("MissionSpeechQueue");
            speechGo.transform.SetParent(transform, false);
            Speech = speechGo.AddComponent<MissionSpeechQueue>();
            Speech.Mission = this;

            if (!IsCityOperation) PlayStoryCue($"m{MissionNumber:00}.intro");
            ShowSpeechSubtitle(IntroLine(), 11f);
            OnLevelReady();
        }

        protected virtual void Update() => StepVisual(Time.deltaTime);

        public void StepVisual(float dt)
        {
            UpdateBackdrop();
            if (MissionComplete || Time.timeScale == 0f) return;
            _dialogueRemaining = Mathf.Max(0f, _dialogueRemaining - dt);
            if (_dialoguePanel != null) _dialoguePanel.SetActive(_dialogueRemaining > 0f);
        }

        protected virtual void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (!_initialized || Time.timeScale == 0f || MissionComplete || _player == null || _recovering || _player.CurrentHealth <= 0f)
                return;
            UpdateShrines();
            CollectFragments();
            UpdateMission();
            string objective = WildfireText.Translate(ComputeObjective());
            CurrentObjective = InputGlyphText.ToPlain(objective);
            if (_objectiveLabel != null)
                Phase11Helper.SetText(_objectiveLabel, WildfireText.Format("HUD_OBJECTIVE", "OBJECTIVE / {objective}", ("objective", objective)));
            if (_player.GlobalPosition.y > WorldBounds.yMax + KillMargin)
                RecoverFromFall();
        }

        protected virtual void OnDestroy()
        {
            Speech?.Cancel();
            if (_hintRoster != null) _hintRoster.OperativeUnlocked -= OnOperativeUnlocked;
        }

        private void OnOperativeUnlocked(string _) => RefreshControlsHint();

        // ─── Arrival presentation ────────────────────────────────────────────────

        protected void BeginArrivalPresentation(GameObject overlayGo)
        {
            if (ArrivalActive)
            {
                Destroy(overlayGo);
                return;
            }
            ArrivalActive = true;
            if (_musicPlayer != null) _musicPlayer.StreamPaused = true;
            overlayGo.transform.SetParent(transform, false);
            if (overlayGo.TryGetComponent<IMissionOverlay>(out var overlay))
                overlay.Finished += RestoreArrivalState;
            else
                RestoreArrivalState();
        }

        private void RestoreArrivalState()
        {
            if (!ArrivalActive) return;
            ArrivalActive = false;
            if (_musicPlayer != null) _musicPlayer.StreamPaused = false;
            ShowSpeechSubtitle(IntroLine(), 11f);
        }

        // ─── World construction helpers ──────────────────────────────────────────

        protected PalacePlatform AddPlatform(float x, float top, float width, float height, PalaceSurface surface = PalaceSurface.Stone, bool oneWay = false, string? name = null)
        {
            var go = new GameObject(name ?? "PalacePlatform");
            go.transform.SetParent(World, false);
            var platform = go.AddComponent<PalacePlatform>();
            platform.SetSpawnPosition(new Vector2(x, top));
            platform.Configure(new Vector2(width, height), surface, oneWay, PlatformTint);
            return platform;
        }

        private void AddCeiling()
        {
            var bounds = WorldBounds;
            var ceiling = AddPlatform(bounds.x - 200f, bounds.y - 40f, bounds.width + 400f, 40f, PalaceSurface.Wall, false, "WorldCeiling");
            ceiling.gameObject.SetActive(true);
            var canvas = ceiling.GetComponent<GodotCanvasItem>();
            if (canvas != null) canvas.Draw = null;
        }

        protected float FullHeightFrom(float feetY) => feetY - WorldBounds.y;

        protected PalaceMovingPlatform AddMover(string name, Vector2 position, Vector2 travel, float period)
        {
            var go = new GameObject(name);
            go.transform.SetParent(World, false);
            var mover = go.AddComponent<PalaceMovingPlatform>();
            mover.Travel = travel;
            mover.Period = period;
            mover.SetSpawnPosition(position);
            return mover;
        }

        protected AbilityGate AddGate(string name, GateKind kind, Vector2 position, Vector2? size = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var gate = go.AddComponent<AbilityGate>();
            gate.Kind = kind;
            if (size.HasValue) gate.Size = size.Value;
            gate.SetSpawnPosition(position);
            return gate;
        }

        protected CyberLaserGrid2D AddLaserField(Vector2 topPosition, float length, float damage = 999f)
        {
            var prefab = Resources.Load<GameObject>("Phase10/cyber_laser_grid_2d");
            var go = prefab != null ? Instantiate(prefab, Actors, false) : new GameObject("CyberLaserGrid2D");
            if (prefab == null) go.transform.SetParent(Actors, false);
            var laser = go.GetComponent<CyberLaserGrid2D>() ?? go.AddComponent<CyberLaserGrid2D>();
            laser.BeamLength = length;
            laser.AlwaysActive = true;
            laser.Damage = damage;
            go.transform.localPosition = Phase11Helper.ToUnity(topPosition.x, topPosition.y);
            return laser;
        }

        protected PalaceSentry AddSentry(string name, Vector2 position, float health)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var sentry = go.AddComponent<PalaceSentry>();
            sentry.MaxHealth = health;
            sentry.Target = _player;
            sentry.SetSpawnPosition(position);
            sentry.Defeated += () => _gameManager.AddPoint();
            return sentry;
        }

        // ─── Backdrop ────────────────────────────────────────────────────────────

        protected virtual void BuildBackdrop()
        {
            var layer = new GameObject("BackdropLayer");
            layer.transform.SetParent(transform, false);
            // Godot puts the backdrop on CanvasLayer -10: screen space, behind the world, unaffected by the camera.
            layer.AddComponent<GodotCanvasLayer>().Layer = -10;
            // A declared and present painted backdrop replaces the procedural skyline, as in Godot.
            if (BackdropPath != null && GodotRes.Exists(BackdropPath))
            {
                _painted = layer.AddComponent<PaintedBackdrop>();
                _painted.TexturePath = BackdropPath;
                return;
            }
            _skyline = layer.AddComponent<SkylineBackdrop>();
            _skyline.Palette = SkylinePalette;
        }

        protected virtual void UpdateBackdrop()
        {
            if (_camera == null) return;
            if (_painted != null) { _painted.CameraCenter = _camera.GetScreenCenterPosition(); return; }
            if (_skyline == null) return;
            _skyline.CameraCenter = _camera.GetScreenCenterPosition();
            _skyline.ViewSize = new Vector2(Screen.width > 0 ? Screen.width : 1920f, Screen.height > 0 ? Screen.height : 1080f);
        }

        // ─── Player, shrines, fragments ──────────────────────────────────────────

        private void BuildPlayer()
        {
            var prefab = Resources.Load<GameObject>("Phase9/palace_operative");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, Actors, false);
            }
            else
            {
                go = new GameObject("CyberShogun");
                go.transform.SetParent(Actors, false);
                go.AddComponent<PalaceOperative>();
            }
            go.name = "CyberShogun";
            _player = go.GetComponent<PalaceOperative>();
            _player.ResetAtCheckpoint(StartPosition);
            _player.PlayerDefeated += OnPlayerDefeated;

            var camGo = new GameObject("Camera2D");
            camGo.transform.SetParent(go.transform, false);
            _camera = camGo.AddComponent<GodotCamera2D>();
            var bounds = WorldBounds;
            _camera.LimitLeft = bounds.x;
            _camera.LimitRight = bounds.xMax;
            _camera.LimitTop = bounds.y;
            _camera.LimitBottom = bounds.yMax;
            _camera.PositionSmoothingEnabled = true;
            _camera.PositionSmoothingSpeed = 7f;
            _camera.Offset = new Vector2(0f, -80f);
            _camera.Zoom = Vector2.one * 0.95f;
            _camera.GlobalPositionSource = () => _player != null ? _player.GlobalPosition : Vector2.zero;
            _camera.MakeCurrent();
        }

        private void BuildShrines()
        {
            foreach (var (name, position) in Shrines)
            {
                var go = new GameObject(name);
                go.transform.SetParent(Actors, false);
                var shrine = go.AddComponent<PalaceObjective>();
                shrine.Kind = "Checkpoint";
                shrine.SetSpawnPosition(position);
                _checkpoints.Add(shrine);
            }
        }

        private void BuildFragments()
        {
            foreach (var point in FragmentPositions)
            {
                var go = new GameObject("MemoryFragment");
                go.transform.SetParent(Actors, false);
                var fragment = go.AddComponent<PalaceObjective>();
                fragment.Kind = "Fragment";
                fragment.SetSpawnPosition(point);
                _fragments.Add(fragment);
            }
        }

        private void UpdateShrines()
        {
            foreach (var shrine in _checkpoints)
            {
                if (shrine.Activated || !CanActivateCheckpoint(shrine)) continue;
                Vector2 offset = _player.GlobalPosition - shrine.Position;
                if (Mathf.Abs(offset.x) > 90f || offset.y > 20f || offset.y < -220f) continue;
                shrine.Activate();
                _checkpoint = shrine.Position + new Vector2(0f, -FeetOffset - 4f);
                ShowDialogue("AXIOM-7: Recovery point synchronized. You will return here if you fall.", 5f);
            }
        }

        public void CollectFragments()
        {
            foreach (var fragment in _fragments)
            {
                if (fragment.Collected || Vector2.Distance(_player.GlobalPosition, fragment.Position + new Vector2(0f, -40f)) > 80f) continue;
                fragment.SetCollected();
                MemoryFragmentsFound++;
                _gameManager.Points += 25;
                PlayStoryCue($"m{MissionNumber:00}.fragment{MemoryFragmentsFound}");
                ShowDialogue(FragmentLog(MemoryFragmentsFound), 8f);
                UpdateFragmentLabel();
            }
        }

        protected virtual string FragmentLog(int found) => found switch
        {
            1 => "ARCHIVE LOG: Every district kept a memory of its own.",
            2 => "ARCHIVE LOG: The resistance began as neighbours sharing stories.",
            _ => "ARCHIVE LOG: Nothing erased is ever truly gone."
        };

        // ─── Defeat and recovery ─────────────────────────────────────────────────

        private void RecoverFromFall()
        {
            if (_recovering) return;
            _recovering = true;
            Speech?.Cancel();
            OnRecoveryStarting();
            _player.ResetAtCheckpoint(_checkpoint);
            _player.TakeDamage(15f);
            ShowDialogue("You fell into the chasm. AXIOM-7 rerouted you to the last recovery point.", 4f);
            _recovering = false;
            OnRecoveryCompleted();
        }

        private void OnPlayerDefeated()
        {
            if (_recovering || MissionComplete) return;
            _recovering = true;
            Speech?.Cancel();
            OnRecoveryStarting();
            StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(0.9f);
            if (this == null || _player == null || MissionComplete) yield break;
            _player.ResetAtCheckpoint(_checkpoint);
            _recovering = false;
            OnRecoveryCompleted();
            ShowDialogue("Systems restored at the last recovery point.", 4f);
        }

        protected void CompleteMission()
        {
            if (_finishing) return;
            _finishing = MissionComplete = true;
            Speech?.Cancel();
            _player.StopMovement();
            CurrentObjective = "Mission complete";
            if (_objectiveLabel != null) Phase11Helper.SetText(_objectiveLabel, CompletionLine);
            if (_dialoguePanel != null) _dialoguePanel.SetActive(true);

            int finalScore = _gameManager.Points;
            int peakCombo = _maxCombo;
            if (IsCityOperation) { OnCityOperationFinished(finalScore); return; }

            string operative = $"{_player.ActiveProfile.CivilianName} // {_player.ActiveProfile.DisplayName}";
            _scorecard?.ConfigureCompletion(MissionNumber, finalScore, Guid.NewGuid().ToString(),
                SessionManager.Instance?.CurrentSessionId ?? -1);

            if (MissionNumber == 4)
                _scorecard?.ShowActScorecard(finalScore, peakCombo, operative);
            else if (MissionNumber == 7)
                _scorecard?.ShowActIIScorecard(finalScore, peakCombo, operative);
            else if (MissionNumber == 12)
                _scorecard?.ShowCampaignCompleteScorecard(finalScore, peakCombo, operative);
            else if (MissionNumber < 12)
                _scorecard?.ShowMissionScorecard(finalScore, peakCombo, operative, MissionNumber + 1);
            else
                _scorecard?.ShowScorecard(finalScore, peakCombo, operative);
        }

        // ─── User interface ──────────────────────────────────────────────────────

        private void BuildUserInterface()
        {
            var hudGo = new GameObject("MissionHUD");
            hudGo.transform.SetParent(transform, false);
            var canvas = hudGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = hudGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var objPanel = CreatePanel(hudGo.transform, "ObjectivePanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-430f, -168f), new Vector2(-20f, -84f));
            _objectiveLabel = CreateText(objPanel.transform, "ObjectiveLabel", 15, new Color(0.467f, 0.937f, 1f));
            _fragmentLabel = CreateText(objPanel.transform, "FragmentLabel", 13, new Color(1f, 0.812f, 0.541f));
            _fragmentLabel.rectTransform.anchoredPosition = new Vector2(0f, -28f);
            UpdateFragmentLabel();

            var ctrlGo = new GameObject("ControlsLabel");
            ctrlGo.transform.SetParent(hudGo.transform, false);
            var ctrlRect = ctrlGo.AddComponent<RectTransform>();
            ctrlRect.anchorMin = new Vector2(0f, 0f);
            ctrlRect.anchorMax = new Vector2(1f, 0f);
            ctrlRect.offsetMin = new Vector2(20f, 128f);
            ctrlRect.offsetMax = new Vector2(-20f, 200f);
            _controlsLabel = ctrlGo.AddComponent<TextMeshProUGUI>();
            _controlsLabel.fontSize = 14f;
            _controlsLabel.color = Color.white;
            _controlsLabel.alignment = TextAlignmentOptions.Center;
            RefreshControlsHint();

            var squadGo = new GameObject("SquadStrip");
            squadGo.transform.SetParent(hudGo.transform, false);
            var squad = squadGo.AddComponent<SquadStrip>();
            squad.Bind(_player);

            if (InputPromptService.Instance != null)
            {
                _touchControls = TouchControls.Create(TouchLayout.Platformer, hudGo.transform);
                _touchControls.SetButtonVisible("squad_next", OperativeRoster.Current.Unlocked.Count > 1);
                _touchControls.ShownChanged += OnTouchControlsShown;
                OnTouchControlsShown(_touchControls.Shown);
            }
            _hintRoster = OperativeRoster.Current;
            _hintRoster.OperativeUnlocked += OnOperativeUnlocked;

            _dialoguePanel = CreatePanel(hudGo.transform, "DialoguePanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-430f, 36f), new Vector2(430f, 116f));
            _dialogueLabel = CreateText(_dialoguePanel.transform, "DialogueLabel", 14, new Color(1f, 0.914f, 0.788f));
            _dialoguePanel.SetActive(false);

            _promptPanel = CreatePanel(hudGo.transform, "PromptPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-300f, -154f), new Vector2(300f, -90f));
            _promptLabel = CreateText(_promptPanel.transform, "PromptLabel", 16, Color.white);
            _promptLabel.alignment = TextAlignmentOptions.Center;
            _promptPanel.SetActive(false);
        }

        private void UpdateFragmentLabel()
        {
            if (_fragmentLabel == null) return;
            _fragmentLabel.text = _fragments.Count == 0
                ? ""
                : WildfireText.Format("HUD_FRAGMENTS", "MEMORY FRAGMENTS {found} / {total}", ("found", MemoryFragmentsFound), ("total", FragmentTotal));
        }

        private void RefreshControlsHint()
        {
            if (_controlsLabel == null) return;
            bool canSwap = OperativeRoster.Current.Unlocked.Count > 1;
            _touchControls?.SetButtonVisible("squad_next", canSwap);
            if (_usingTouch)
            {
                Phase11Helper.SetText(_controlsLabel, WildfireText.Get("WF_TOUCH_CONTROLS", "Use the touch controls to move, jump, attack and use abilities."));
                return;
            }
            var ips = InputPromptService.Instance;
            string Mark(string action, string fallback) => ips != null ? ips.MarkedBinding(action) + " " + fallback : fallback;
            string text = string.Join("  |  ",
                Mark("left", "Left"), Mark("right", "Right"),
                Mark("jump", "Jump"), Mark("attack", "Attack"),
                Mark("karate", "Ability"), Mark("dash", "Dash"),
                Mark("escape", "Pause"));
            if (canSwap) text += "  |  " + Mark("squad_next", "Next operative") +
                "  |  " + Mark("squad_previous", "Previous operative");
            Phase11Helper.SetText(_controlsLabel, text);
        }

        private void BuildAudioAndPause()
        {
            var stream = GodotAudioStream.Load(MusicPath);
            if (stream != null)
            {
                var musicGo = new GameObject("AudioStreamPlayer");
                musicGo.transform.SetParent(transform, false);
                _musicPlayer = musicGo.AddComponent<GodotAudioStreamPlayer>();
                _musicPlayer.Stream = stream;
                _musicPlayer.Bus = MusicGain.Bus;
                _musicPlayer.VolumeDb = MusicGain.GainDb(MusicPath);
                _musicPlayer.Play();
            }
        }

        public void ShowDialogue(string text, float seconds)
        {
            if (Speech?.Busy == true) return;
            ShowSpeechSubtitle(text, seconds);
        }

        public void PlayStoryCue(string id) => Speech?.Enqueue(id);

        public void ShowSpeechSubtitle(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text) || _dialogueLabel == null || _dialoguePanel == null) return;
            _dialogueLabel.text = text;
            _dialogueRemaining = seconds;
            _dialoguePanel.SetActive(true);
        }

        public void ShowPrompt(string text)
        {
            if (_promptLabel == null || _promptPanel == null) return;
            Phase11Helper.SetText(_promptLabel, text);
            _promptPanel.SetActive(true);
        }

        public void HidePrompt()
        {
            if (_promptPanel != null) _promptPanel.SetActive(false);
        }

        public string PromptText => _promptPanel != null && _promptPanel.activeSelf && _promptLabel != null
            ? InputGlyphText.ToPlain(_promptLabel.text)
            : "";

        public string ControlsHintText => _controlsLabel != null ? InputGlyphText.ToPlain(_controlsLabel.text) : "";

        private void OnTouchControlsShown(bool shown)
        {
            if (_controlsLabel == null) return;
            if (shown) _usingTouch = true;
            RefreshControlsHint();
        }

        public TouchControls? TouchControlsNode => _touchControls;

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.015f, 0.025f, 0.06f, 0.88f);
            img.raycastTarget = false;
            return go;
        }

        private static TMP_Text CreateText(Transform parent, string name, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(14f, 10f);
            rect.offsetMax = new Vector2(-14f, -10f);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.fontSize = fontSize;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }
    }
}
