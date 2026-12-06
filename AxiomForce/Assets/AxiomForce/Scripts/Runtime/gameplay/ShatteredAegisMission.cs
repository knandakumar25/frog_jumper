#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 4: Act I fortress assault with Surya Prime, boss arena, and liberated crossing.</summary>
    public sealed class ShatteredAegisMission : CodeLevel, IFiniteCombatHost
    {
        public AegisProgress Progress { get; } = new AegisProgress();
        public bool BossDefeated => Progress.Has("boss:voss");
        public CyberBossMech2D? Boss { get; private set; }
        public AegisBossController? Fortress { get; private set; }
        public CyberShogun CombatPlayer => Player;
        public bool GameplaySuspended => ArrivalActive || _recoveringLocal || MissionComplete || Time.timeScale == 0f;

        private readonly List<WildfireEncounter> _encounters = new List<WildfireEncounter>();
        private readonly List<(PalacePlatform Barrier, string Event)> _seals = new List<(PalacePlatform, string)>();
        private readonly List<CyberLaserGrid2D> _curtains = new List<CyberLaserGrid2D>();
        private readonly List<AbilityGate> _gunTargets = new List<AbilityGate>();
        private readonly List<WildfireRound> _rounds = new List<WildfireRound>();
        private readonly List<AegisCivilian> _civilians = new List<AegisCivilian>();
        private RecruitBeat _surya = null!;
        private AegisDialogue _dialogue = null!;
        private PalaceObjective _exit = null!;
        private PalacePlatform _arenaDoor = null!;
        private Vector2 _previousPosition;
        private bool _recoveringLocal, _handoff, _practiceArmed, _liveArmed;
        private bool _gunsOffline, _curtainOffline;

        protected override int MissionNumber => 4;
        protected override RectInt WorldBounds => new RectInt(0, -1300, 28000, 2120);
        protected override Vector2 StartPosition => new Vector2(200f, 600f - FeetOffset);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.86f, 0.82f, 1f);
        protected override string CompletionLine => "ACT I COMPLETE / CROSSING OPEN. BRING THEM HOME.";
        protected override string IntroLine() => "AXIOM-7: Reach Surya. Secure the heat works, disable the gun deck, and breach the inner curtain.";
        protected override string TitleCardObjective(string narrativeObjective) => "Secure the fortress systems. Open the crossing before extraction.";

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("ShrineApproach", new Vector2(3950f, 600f)), ("ShrineSurya", new Vector2(7850f, 600f)),
            ("ShrineThermal", new Vector2(11900f, 600f)), ("ShrineGunDeck", new Vector2(16850f, 0f)),
            ("ShrineCurtain", new Vector2(20750f, 600f)), ("ShrineArena", new Vector2(21100f, 600f)),
            ("ShrineCrossing", new Vector2(25100f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(2900f, 400f), new Vector2(14650f, -200f), new Vector2(19600f, 400f)
        };

        protected override string FragmentLog(int found) => found switch
        {
            1 => "ARCHIVE: Every gun watches a road inside the border.",
            2 => "ARCHIVE: The coolant map serves homes as well as weapons. Spare the district.",
            _ => "ARCHIVE: Crossing permits expired before their holders reached the wall."
        };

        public static float RouteFloor(float x) => x < 12000f ? 600f : x < 15000f ? 500f - (int)((x - 12000f) / 500f) * 100f :
            x < 17000f ? 0f : x < 20000f ? 100f + (int)((x - 17000f) / 500f) * 100f : 600f;

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, -1300f, 160f, 2600f, PalaceSurface.Wall, false, "WestWall");
            AddPlatform(0f, 600f, 12000f, 800f, PalaceSurface.Concrete, false, "ServiceRoad");
            for (int i = 0; i < 6; i++) AddPlatform(12000f + i * 500f, 500f - i * 100f, 500f, 1500f, PalaceSurface.Steel, false, $"GunStep{i}");
            AddPlatform(15000f, 0f, 2000f, 1400f, PalaceSurface.Steel, false, "GunDeck");
            for (int i = 0; i < 6; i++) AddPlatform(17000f + i * 500f, 100f + i * 100f, 500f, 1500f, PalaceSurface.Concrete, false, $"CurtainStep{i}");
            AddPlatform(20000f, 600f, 8000f, 800f, PalaceSurface.Concrete, false, "CommandRoad");
            AddPlatform(28000f, -1300f, 100f, 2700f, PalaceSurface.Wall, false, "EastWall");

            foreach (float x in new[] { 1000f, 2200f, 3200f, 4600f, 5600f, 8400f, 9800f, 10600f, 12700f, 13700f, 17800f, 18800f, 20200f })
                AddPlatform(x, RouteFloor(x) - 80f, 120f, 80f, PalaceSurface.Concrete, false, $"Cover{x}");

            foreach (float x in new[] { 2700f, 14450f, 19400f })
            {
                AddPlatform(x, RouteFloor(x) - 100f, 150f, 100f, PalaceSurface.Concrete);
                AddPlatform(x + 100f, RouteFloor(x) - 200f, 330f, 22f, PalaceSurface.Steel, true, $"ArchiveDeck{x}");
            }

            for (int i = 0; i < 3; i++) AddPlatform(15000f + i * 180f, -100f - i * 100f, 180f, 22f, PalaceSurface.Steel, true, $"CoolantStair{i}");
            AddPlatform(15540f, -300f, 750f, 22f, PalaceSurface.Steel, true, "CoolantDeck");
            for (int i = 0; i < 3; i++) AddPlatform(16290f + i * 180f, -200f + i * 100f, 180f, 22f, PalaceSurface.Steel, true, $"CoolantReturn{i}");

            Seal("ApproachInterlock", 3900f, "interlock:approach");
            Seal("SuryaLessonInterlock", 7800f, "crossing:bulwark");
            Seal("ThermalInterlock", 11800f, "coolant:intake");
            Seal("GunInterlock", 16750f, "guns:western");
            Seal("BlinkPracticeInterlock", 17600f, "lesson:blink");
            Seal("CurtainInterlock", 20500f, "curtain:inner");
            _arenaDoor = AddPlatform(21400f, -1300f, 30f, 1900f, PalaceSurface.Gate, false, "ArenaDoor");
            _arenaDoor.Open();
            Seal("BorderWall", 24800f, "crossing:open");
        }

        private void Seal(string name, float x, string id) =>
            _seals.Add((AddPlatform(x, -1300f, 24f, FullHeightFrom(RouteFloor(x)), PalaceSurface.Gate, false, name), id));

        private AegisDevice Device(string name, float x, string id)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var device = go.AddComponent<AegisDevice>();
            device.Acceptance = () => !GameplaySuspended && Progress.CanComplete(id);
            device.Operated = () => Progress.Complete(id);
            device.SetSpawnPosition(new Vector2(x, RouteFloor(x) - 60f));
            return device;
        }

        private AbilityGate Target(string name, GateKind kind, Vector2 position, string id)
        {
            var target = AddGate(name, kind, position, new Vector2(80f, 130f));
            target.Acceptance = () => !GameplaySuspended && Progress.CanComplete(id);
            if (kind == GateKind.SonicLock) AegisVisual.Add(target.transform, "controller", new Vector2(150f, 180f), new Vector2(0f, -85f));
            target.GateCleared += () => { if (Progress.Complete(id) && kind == GateKind.FireVent) target.SecureForEvacuation(); };
            return target;
        }

        protected override void BuildObjectives()
        {
            Device("ApproachControl", 3750f, "interlock:approach");
            Target("CoolantIntake", GateKind.FireVent, new Vector2(11400f, 600f), "coolant:intake");
            _gunTargets.Add(Target("GunCoolant", GateKind.FireVent, new Vector2(15900f, -300f), "guns:western"));
            _gunTargets.Add(Target("MaintenanceBreach", GateKind.RubbleWall, new Vector2(16100f, 0f), "guns:western"));
            Target("InnerController", GateKind.SonicLock, new Vector2(20300f, 600f), "curtain:inner");

            var crossing = Device("CrossingControl", 24550f, "crossing:open");
            crossing.Operated = () =>
            {
                if (!Progress.Complete("crossing:open")) return;
                QueueBeat("crossing");
                MakeCrossingSafe();
            };

            var exitGo = new GameObject("ExtractionGate");
            exitGo.transform.SetParent(Actors, false);
            _exit = exitGo.AddComponent<PalaceObjective>();
            _exit.Kind = "Exit";
            _exit.SetSpawnPosition(new Vector2(27700f, 600f));
        }

        protected override void BuildHazards()
        {
            Vent("BulwarkPractice", 6900f, true, false);
            Vent("BulwarkLive", 7450f, false, false);
            Vent("MaintenanceHeat", 8650f, false, true);
            Vent("ThermalPulseA", 9450f, false, true);
            Vent("ThermalPulseB", 10250f, false, true, 2f);
            Vent("GunCoolantHeat", 15700f, false, true);
            foreach (float x in new[] { 17400f, 18300f, 19300f, 19950f })
            {
                var beam = AddLaserField(new Vector2(x, -1300f), RouteFloor(x) + 1300f, Mathf.Approximately(x, 17400f) ? 0f : 999f);
                beam.gameObject.name = Mathf.Approximately(x, 17400f) ? "BlinkPractice" : "InnerBeam" + x;
                _curtains.Add(beam);
            }
        }

        private void Vent(string name, float x, bool practice, bool thermal, float offset = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var vent = go.AddComponent<AegisVent>();
            vent.Mission = this;
            vent.Practice = practice;
            vent.Thermal = thermal;
            vent.Offset = offset;
            vent.Position = new Vector2(x, RouteFloor(x));
        }

        protected override void SpawnEnemies()
        {
            float[][] positions =
            {
                new[] { 900f, 2100f, 3250f },
                new[] { 4700f, 5800f },
                new[] { 8400f, 9700f, 10850f },
                new[] { 12600f, 14000f, 15200f },
                new[] { 17700f, 18700f, 20100f }
            };
            for (int s = 0; s < positions.Length; s++)
            for (int g = 0; g < positions[s].Length; g++)
            {
                float x = positions[s][g], floor = RouteFloor(x);
                var go = new GameObject($"Encounter_s{s + 1}_{g + 1}");
                go.transform.SetParent(Actors, false);
                var e = go.AddComponent<WildfireEncounter>();
                e.Id = $"s{s + 1}-{g + 1}";
                e.Mission = this;
                e.Activation = new Rect(x - 450f, floor - 700f, 1100f, 1000f);
                e.Members = new[]
                {
                    (new Vector2(x + 160f, RouteFloor(x + 160f)), true),
                    (new Vector2(x + 330f, RouteFloor(x + 330f) - 140f), false),
                    (new Vector2(x - 100f, RouteFloor(x - 100f) - 160f), false)
                };
                _encounters.Add(e);
            }
        }

        protected override void OnLevelReady()
        {
            BeginArrivalPresentation(new GameObject("ShatteredAegisIntro").AddComponent<ShatteredAegisIntro>().gameObject);
            var dlgGo = new GameObject("AegisDialogue");
            dlgGo.transform.SetParent(transform, false);
            _dialogue = dlgGo.AddComponent<AegisDialogue>();
            _dialogue.Mission = this;

            var suryaGo = new GameObject("SuryaJoins");
            suryaGo.transform.SetParent(Actors, false);
            _surya = suryaGo.AddComponent<RecruitBeat>();
            _surya.Level = this;
            _surya.Operative = "Surya Prime";
            _surya.Position = new Vector2(6400f, 600f);
            _surya.RecruitmentCondition = () => !GameplaySuspended && Progress.CanComplete("recruit:surya");
            _surya.LessonCondition = () => Progress.Has("lesson:bulwark");

            Player.AbilityUsed += OnAbilityUsed;
            _previousPosition = Player.GlobalPosition;
        }

        private void OnAbilityUsed(string tag)
        {
            if (GameplaySuspended) return;
            if (tag == LevelCatalog.Phase && Player.ActiveProfile.DisplayName == "Mirage Blade" && Player.IsPhased &&
                _previousPosition.x >= 17220f && _previousPosition.x < 17400f && Player.GlobalPosition.x > 17430f &&
                Player.GlobalPosition.x - _previousPosition.x >= 96f && Mathf.Abs(Player.GlobalPosition.y - (RouteFloor(Player.GlobalPosition.x) - 46f)) < 90f)
            {
                Progress.Complete("lesson:blink");
            }
        }

        private void CheckProtectedCrossing(float x, string id, ref bool armed)
        {
            bool protectedNow = Player.IsBulwarked && Player.ActiveProfile.DisplayName == "Surya Prime" &&
                Mathf.Abs(Player.GlobalPosition.y - (RouteFloor(x) - 46f)) < 55f;
            float previous = _previousPosition.x, current = Player.GlobalPosition.x;
            if (previous < x - 100f && current >= x - 100f) armed = protectedNow;
            if (current >= x - 100f && current <= x + 100f && !protectedNow) armed = false;
            if (previous <= x + 100f && current > x + 100f)
            {
                if (armed && protectedNow) Progress.Complete(id);
                armed = false;
            }
        }

        protected override void UpdateMission()
        {
            if (GameplaySuspended) return;
            if (!_handoff) { _handoff = true; QueueBeat("handoff"); }
            if (_surya.Triggered && Progress.Complete("recruit:surya")) { QueueBeat("surya"); QueueBeat("recruit"); QueueBeat("practice"); }
            CheckProtectedCrossing(6900f, "lesson:bulwark", ref _practiceArmed);
            CheckProtectedCrossing(7450f, "crossing:bulwark", ref _liveArmed);
            if (Progress.Has("lesson:bulwark") && !_surya.Completed) _surya.CheckLessonSuccess();
            foreach (var seal in _seals)
                if (Progress.Has(seal.Event) && !seal.Barrier.IsOpen) seal.Barrier.Open();
            foreach (var encounter in _encounters)
                if (encounter.Active && Mathf.Abs(Player.GlobalPosition.x - encounter.Activation.center.x) > 1500f) encounter.ResetIncomplete();
            if (Player.GlobalPosition.x > 14900f && !Progress.Has("guns:western")) { QueueBeat("ocean_route"); QueueBeat("titan_route"); }
            if (Player.GlobalPosition.x > 19000f && !Progress.Has("curtain:inner")) QueueBeat("aura");
            if (Progress.Has("guns:western") && !_gunsOffline)
            {
                _gunsOffline = true;
                foreach (var target in _gunTargets) if (target != null) Destroy(target.gameObject);
            }
            if (Progress.Has("curtain:inner") && !_curtainOffline)
            {
                _curtainOffline = true;
                foreach (var beam in _curtains) if (beam != null) Destroy(beam.gameObject);
            }
            if (!BossDefeated && Boss == null && Player.GlobalPosition.x > 21500f && Progress.CanComplete("boss:voss")) SpawnBoss();
            if (Progress.CanExtract)
            {
                if (Player.GlobalPosition.x > 26200f) QueueBeat("home");
                if (Vector2.Distance(Player.GlobalPosition, _exit.Position + new Vector2(0f, -80f)) < 130f)
                {
                    _dialogue.Cancel();
                    CompleteMission();
                }
            }
            _previousPosition = Player.GlobalPosition;
        }

        private void SpawnBoss()
        {
            _arenaDoor.Close();
            var prefab = Resources.Load<GameObject>("Phase10/cyber_boss_mech_2d");
            var bossGo = prefab != null ? Instantiate(prefab, Actors, false) : new GameObject("CyberBossMech2D");
            if (prefab == null) bossGo.transform.SetParent(Actors, false);
            bossGo.name = "CyberBossMech2D";
            Boss = bossGo.GetComponent<CyberBossMech2D>() ?? bossGo.AddComponent<CyberBossMech2D>();
            Boss.SetSpawnPosition(new Vector2(23200f, 310f));

            var fortGo = new GameObject("FortressEncounter");
            fortGo.transform.SetParent(Actors, false);
            Fortress = fortGo.AddComponent<AegisBossController>();
            Fortress.Mission = this;
            Fortress.Boss = Boss;
            Boss.FortressController = Fortress;
            Boss.BossDefeated += OnBossDefeated;
            GetComponentInChildren<CyberCombatHud>()?.BindBoss(Boss);
            QueueBeat("arena");
        }

        private void OnBossDefeated()
        {
            if (!Progress.Complete("boss:voss")) return;
            Fortress?.CancelAttempt();
            _arenaDoor.Open();
            if (Progress.Reward("boss:voss")) for (int i = 0; i < 50; i++) Score.AddPoint();
            QueueBeat("defeat");
            QueueBeat("kaito");
            Boss = null;
        }

        private void MakeCrossingSafe()
        {
            foreach (var e in _encounters) e.ResetIncomplete();
            ClearRounds();
            for (int i = 0; i < 8; i++)
            {
                var go = new GameObject($"CrossingCivilian{i}");
                go.transform.SetParent(Actors, false);
                var actor = go.AddComponent<AegisCivilian>();
                actor.Position = new Vector2(25100f + i * 140f, 600f);
                AegisVisual.Add(go.transform, "civilians", new Vector2(100f, 100f), new Vector2(0f, -48f));
                _civilians.Add(actor);
            }
        }

        public void AddBossProjectile(CyberBossMissile2D missile, Vector2 at)
        {
            missile.transform.SetParent(Actors, false);
            missile.SetInitialPosition(at);
        }

        public void AddArenaDevice(AegisDevice device) => device.transform.SetParent(Actors, false);
        public void QueueBeat(string id) => _dialogue.Enqueue(id);

        protected override string ComputeObjective()
        {
            string id = Progress.CurrentObjective;
            string text = id switch
            {
                "interlock:approach" => "Secure approach defenders, then attack the interlock.",
                "recruit:surya" => "Defeat both road formations. Reach Surya at the shelter.",
                "lesson:bulwark" => "SURYA: Bulwark across the practice vent; stay protected until the far platform.",
                "crossing:bulwark" => "SURYA: Recover, then Bulwark across the live vent.",
                "coolant:intake" => "SURYA: Cross maintenance heat. OCEANUS: Clear intake defenders and douse the coolant intake.",
                "guns:western" => "Clear gun defenders. OCEANUS: Upper coolant line; TITAN: Lower maintenance breach.",
                "lesson:blink" => "MIRAGE: Stand beside the blue practice curtain, face right and Blink through.",
                "curtain:inner" => "MIRAGE: Blink each separated curtain. AURA: Clear defenders and pulse the far controller.",
                "boss:voss" => Fortress?.Shielded == true
                    ? "Destroy both power pylons; avoid marked defense lanes."
                    : "Defeat Voss: parry, absorb or dodge missiles; attack the lowered core during cyan recovery.",
                "crossing:open" => "KAITO: Open the crossing first. Attack its amber control.",
                _ => "Crossing secured. Walk with the civilians to extraction."
            };
            return WildfireText.Get("AEGIS_OBJECTIVE_" + id.Replace(':', '_').ToUpperInvariant(), text);
        }

        public bool HasCombatEvent(string id) => Progress.Has(id);
        public void CompleteCombatEvent(string id) => Progress.Complete(id);

        public bool CanActivateEncounter(int members) =>
            !BossDefeated && !Progress.Has("crossing:open") && Boss == null && _encounters.Sum(e => e.LivingMembers) + members <= 4;

        public void RewardMember(string id) { if (Progress.Reward(id)) Score.AddPoint(); }

        public void LaunchRound(Vector2 origin, Vector2 heading, WildfireGunner source)
        {
            if (GameplaySuspended) return;
            var go = new GameObject("WildfireRound");
            go.transform.SetParent(Actors, false);
            var round = go.AddComponent<WildfireRound>();
            round.Heading = heading;
            round.Source = source;
            round.Position = origin;
            _rounds.Add(round);
        }

        private void ClearRounds()
        {
            foreach (var r in _rounds)
                if (r != null) Destroy(r.gameObject);
            _rounds.Clear();
        }

        protected override void OnRecoveryStarting()
        {
            _recoveringLocal = true;
            _dialogue.Cancel();
            ClearRounds();
            _practiceArmed = _liveArmed = false;
            foreach (var e in _encounters) e.ResetIncomplete();
            if (!BossDefeated && Boss != null)
            {
                _dialogue.ResetBossAttempt();
                if (Fortress != null) { Fortress.CancelAttempt(); Destroy(Fortress.gameObject); }
                Destroy(Boss.gameObject);
                Boss = null;
                Fortress = null;
                _arenaDoor.Open();
            }
        }

        protected override void OnRecoveryCompleted()
        {
            _previousPosition = Player.GlobalPosition;
            _recoveringLocal = false;
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "ShrineApproach" => Progress.Has("interlock:approach"),
            "ShrineSurya" => Progress.Has("crossing:bulwark"),
            "ShrineThermal" => Progress.Has("coolant:intake"),
            "ShrineGunDeck" => Progress.Has("guns:western"),
            "ShrineCurtain" or "ShrineArena" => Progress.Has("curtain:inner") && Boss == null,
            "ShrineCrossing" => BossDefeated,
            _ => false
        });
    }
}
