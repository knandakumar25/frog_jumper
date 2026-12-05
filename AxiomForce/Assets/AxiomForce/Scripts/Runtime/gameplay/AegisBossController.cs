#nullable enable
using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Opt-in fortress boss combat sequence for Shattered Aegis.</summary>
    public sealed class AegisBossController : MonoBehaviour, IFortressBossController
    {
        public ShatteredAegisMission Mission = null!;
        public CyberBossMech2D Boss = null!;
        public int Phase { get; private set; } = 1;
        public string Stage { get; private set; } = "aim";
        public bool Exposed => Stage == "recovery" && !Shielded;
        public bool Shielded => Phase >= 2 && _pylons.Exists(p => p != null && !p.IsOffline);
        public bool GameplaySuspended => Mission == null || Mission.GameplaySuspended;
        public CyberShogun? Player => Mission != null ? Mission.Player : null;

        private readonly List<AegisDevice> _pylons = new List<AegisDevice>();
        private readonly List<CyberBossMissile2D> _missiles = new List<CyberBossMissile2D>();
        private float _clock, _markedX, _strikeCooldown, _exposureX;
        private Vector2 _aim;
        private int _lane;
        private GodotCanvasItem? _canvasItem;
        private Vector2 _lastBossPos;

        private void Awake()
        {
            _canvasItem = gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
        }

        public void Tick(double delta)
        {
            if (Mission == null || Mission.GameplaySuspended || Boss == null || Boss.IsDying) return;
            float dt = (float)delta;
            _clock += dt;
            var bossBody = Boss.GetComponent<GodotCharacterBody2D>();
            Vector2 bossPos = new Vector2(
                Exposed ? _exposureX : Mathf.Clamp(Mission.Player.GlobalPosition.x + 150f, 21900f, 24100f),
                Exposed ? 515f : 310f);
            if (bossBody != null) bossBody.Position = bossPos;

            switch (Stage)
            {
                case "aim":
                    _aim = Mission.Player.GlobalPosition - bossPos;
                    if (_clock >= 1.1f) { Volley(bossPos); SetStage("missiles"); }
                    break;
                case "missiles":
                    if (_clock >= 1.7f) { ClearProjectiles(); MarkStrike(); }
                    break;
                case "warning":
                    if (_clock >= 1.05f) { _strikeCooldown = 0f; SetStage("strike"); }
                    break;
                case "strike":
                    _strikeCooldown -= dt;
                    if (_strikeCooldown <= 0f && Mathf.Abs(Mission.Player.GlobalPosition.x - _markedX) < 210f &&
                        Mission.Player.GlobalPosition.y > 390f)
                    {
                        Mission.Player.TakeDamage(28f);
                        _strikeCooldown = 0.4f;
                    }
                    if (_clock >= 0.3f) SetStage(Shielded ? "lockdown" : "recovery");
                    break;
                case "lockdown":
                    if (!Shielded) SetStage("recovery");
                    else if (_clock >= 1.2f) MarkStrike();
                    break;
                case "recovery":
                    if (_clock >= 5f) SetStage("aim");
                    break;
            }
            Redraw(bossPos);
        }

        private void MarkStrike()
        {
            _markedX = Shielded
                ? (++_lane % 2 == 0 ? 22500f : 23700f)
                : Mathf.Clamp(Mission.Player.GlobalPosition.x, 21700f, 24300f);
            SetStage("warning");
        }

        private void Volley(Vector2 bossPos)
        {
            Vector2 heading = _aim.sqrMagnitude > 0f ? _aim.normalized : Vector2.left;
            float[] angles = Phase == 3 ? new[] { -0.25f, 0f, 0.25f } : new[] { 0f };
            var prefab = Resources.Load<GameObject>("Phase10/cyber_boss_missile_2d");
            foreach (float angle in angles)
            {
                var go = prefab != null ? Instantiate(prefab) : new GameObject("CyberBossMissile2D");
                var missile = go.GetComponent<CyberBossMissile2D>() ?? go.AddComponent<CyberBossMissile2D>();
                missile.OwningBoss = Boss;
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                missile.Direction = new Vector2(heading.x * cos - heading.y * sin, heading.x * sin + heading.y * cos);
                Mission.AddBossProjectile(missile, bossPos);
                _missiles.Add(missile);
            }
        }

        public float ResolveDamage(float health, float damage, bool reflected = false)
        {
            if (damage <= 0f || Shielded || !(Exposed || reflected)) return health;
            float boundary = Phase == 1 ? 200f : Phase == 2 ? 100f : 0f;
            float next = Mathf.Max(boundary, health - damage);
            if (Mathf.Approximately(next, boundary) && Phase < 3)
            {
                Phase++;
                ClearProjectiles();
                if (Phase == 2)
                {
                    foreach (float x in new[] { 22300f, 23800f })
                    {
                        var go = new GameObject("ArenaPylon" + _pylons.Count);
                        var pylon = go.AddComponent<AegisDevice>();
                        pylon.Health = 60f;
                        pylon.Acceptance = () => !Mission.GameplaySuspended;
                        pylon.SetSpawnPosition(new Vector2(x, 540f));
                        _pylons.Add(pylon);
                        Mission.AddArenaDevice(pylon);
                    }
                    Mission.QueueBeat("phase2");
                    SetStage("lockdown");
                }
                else
                {
                    Mission.QueueBeat("phase3");
                    SetStage("aim");
                }
            }
            return next;
        }

        private void SetStage(string stage)
        {
            Stage = stage;
            _clock = 0f;
            if (stage == "recovery" && Boss != null)
            {
                ClearProjectiles();
                var body = Boss.GetComponent<GodotCharacterBody2D>();
                _exposureX = body != null ? body.Position.x : 23200f;
                if (body != null) body.Position = new Vector2(_exposureX, 515f);
            }
        }

        public void ClearProjectiles()
        {
            foreach (var missile in _missiles)
                if (missile != null) Destroy(missile.gameObject);
            _missiles.Clear();
        }

        public void CancelAttempt()
        {
            ClearProjectiles();
            foreach (var pylon in _pylons)
                if (pylon != null) Destroy(pylon.gameObject);
            _pylons.Clear();
            Stage = "offline";
            _canvasItem?.QueueRedraw();
        }

        private void Redraw(Vector2 bossPos)
        {
            _lastBossPos = bossPos;
            _canvasItem?.QueueRedraw();
        }

        private void DrawCanvas(GodotCanvas _canvas)
        {
            if (Boss == null || Stage == "offline") return;
            if (Stage == "aim" && Mission?.Player != null)
                _canvas.DrawLine(_lastBossPos.x, _lastBossPos.y, Mission.Player.GlobalPosition.x, Mission.Player.GlobalPosition.y, Phase11Helper.ToCanvasColor(1f, 0.65f, 0.2f, 0.65f), 3f);
            if (Stage == "warning" || Stage == "strike")
                _canvas.DrawRect(_markedX - 210f, 390f, 420f, 210f, Phase11Helper.ToCanvasColor(1f, 0.35f, 0.15f, Stage == "warning" ? 0.22f : 0.7f));
            if (Exposed)
                _canvas.DrawArc(_lastBossPos.x, _lastBossPos.y, 70f, 0f, Mathf.PI * 2f, 40, Phase11Helper.ToCanvasColor(0.467f, 0.937f, 1f, 1f), 4f);
        }

        private void OnDestroy() => CancelAttempt();
    }
}
