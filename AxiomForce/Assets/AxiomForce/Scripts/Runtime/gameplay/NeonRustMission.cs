#nullable enable
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 3: eight-sector freight sabotage mission with Aura Phoenicia and Mirage Blade.</summary>
    public sealed class NeonRustMission : CodeLevel, IFiniteCombatHost
    {
        public NeonRustProgress Progress { get; } = new NeonRustProgress();
        public bool CommsBlackedOut => Progress.CommsBlackedOut;
        public bool ExtractionReady => Progress.CanExtract;
        public CyberShogun CombatPlayer => Player;
        public bool GameplaySuspended => ArrivalActive || _recoveringLocal || MissionComplete || Player.CurrentHealth <= 0f;
        public float EncounterRetirementDistance => 1500f;

        private readonly List<WildfireEncounter> _encounters = new List<WildfireEncounter>();
        private readonly List<(PalacePlatform Barrier, string Event)> _seals = new List<(PalacePlatform, string)>();
        private readonly List<(AbilityGate Gate, string Event, TMP_Text Marker)> _targets = new List<(AbilityGate, string, TMP_Text)>();
        private readonly List<WildfireRound> _rounds = new List<WildfireRound>();
        private PalaceObjective _exit = null!;
        private RecruitBeat _aura = null!, _mirage = null!;
        private bool _recoveringLocal;
        private Vector2 _previousPosition;

        protected override int MissionNumber => 3;
        protected override RectInt WorldBounds => new RectInt(0, -1300, 48000, 2120);
        protected override Vector2 StartPosition => new Vector2(200f, 600f - FeetOffset);
        protected override SkylinePalette SkylinePalette => SkylinePalette.NeonRust;
        protected override Color PlatformTint => new Color(0.8f, 0.98f, 1f);
        protected override string CompletionLine => WildfireText.Get("NR_COMPLETE", "MISSION COMPLETE / SHIPMENTS HIJACKED. COMM GRID BLACKED OUT.");
        protected override string IntroLine() => "AXIOM-7: Comm towers are broadcasting denial of service. Reach the relay and black out their patrol network.";
        protected override string TitleCardObjective(string narrativeObjective) => WildfireText.Get("NR_BRIEFING", "Hijack three shipments. Disable both uplinks. Black out the relay and escape with Mirage.");

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("ShrineFreight", new Vector2(5850f, 600f)), ("ShrineRunoff", new Vector2(11850f, 600f)),
            ("ShrineHarmonic", new Vector2(17850f, 600f)), ("ShrineWest", new Vector2(21900f, 600f)),
            ("ShrineTower", new Vector2(27900f, 600f)), ("ShrineSummit", new Vector2(34900f, -500f)),
            ("ShrineEscape", new Vector2(40900f, -500f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(8350f, 400f), new Vector2(25050f, 400f), new Vector2(45350f, 400f)
        };

        protected override string FragmentLog(int found) => WildfireText.Get($"NR_FRAGMENT_{found}", found switch
        {
            1 => "ARCHIVE: Every crate carries a stolen name. The manifests remember.",
            2 => "ARCHIVE: West uplink sold the city's voices as patrol coordinates.",
            _ => "ARCHIVE: In the blackout, the first unscheduled train went home."
        });

        public static float RouteFloor(float x) => x < 29000f ? 600f : x < 34500f ? 600f - (1 + (int)((x - 29000f) / 500f)) * 100f :
            x < 41100f ? -500f : x < 43100f ? -500f + (1 + (int)((x - 41100f) / 200f)) * 110f : 600f;

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, -1300f, 160f, 2600f, PalaceSurface.Wall, false, "WestWall");
            AddPlatform(0f, 600f, 29000f, 700f, PalaceSurface.Concrete, false, "DepotFoundation");
            for (int i = 0; i < 11; i++)
                AddPlatform(29000f + i * 500f, 500f - i * 100f, 500f, 800f + i * 100f, PalaceSurface.Concrete, false, $"TowerStep{i + 1}");
            AddPlatform(34500f, -500f, 6600f, 1800f, PalaceSurface.Steel, false, "RelayDeck");
            for (int i = 0; i < 10; i++)
                AddPlatform(41100f + i * 200f, -390f + i * 110f, 200f, 1800f - i * 110f, PalaceSurface.Steel, false, $"EscapeStep{i + 1}");
            AddPlatform(43100f, 600f, 4900f, 700f, PalaceSurface.Concrete, false, "ExtractionRoad");
            AddPlatform(48000f, -1300f, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");

            foreach (float x in new[] { 1800f, 3100f, 4700f, 7300f, 8700f, 10100f, 12900f, 14700f, 16200f,
                20100f, 21100f, 23100f, 24400f, 26100f, 28600f, 30200f, 31700f, 33200f, 35700f, 36700f,
                37700f, 38500f, 39300f, 43500f, 44700f, 46100f })
                AddPlatform(x, RouteFloor(x) - 90f, 150f, 90f, PalaceSurface.Concrete, false, $"DepotCover{x}");

            foreach (float x in new[] { 6800f, 9400f, 12500f, 15300f, 22600f, 25400f })
            {
                AddPlatform(x, 500f, 180f, 100f, PalaceSurface.Concrete);
                AddPlatform(x + 150f, 400f, 600f, 24f, PalaceSurface.Steel, true, $"ServiceDeck{x}");
                AddPlatform(x + 720f, 500f, 180f, 100f, PalaceSurface.Concrete);
            }
            foreach (float x in new[] { 8100f, 24800f, 45100f })
            {
                AddPlatform(x, 500f, 180f, 100f, PalaceSurface.Concrete);
                AddPlatform(x + 150f, 400f, 240f, 24f, PalaceSurface.Steel, true, $"ArchivePerch{x}");
            }
        }

        private AbilityGate Target(string name, GateKind kind, float x, string id, bool fullHeight = true)
        {
            float floor = RouteFloor(x);
            var gate = AddGate(name, kind, new Vector2(x, floor), new Vector2(90f, fullHeight ? FullHeightFrom(floor) : 140f));
            gate.Acceptance = () => !GameplaySuspended && Progress.CanComplete(id);

            var lblGo = new GameObject("ObjectiveStatus");
            lblGo.transform.SetParent(gate.transform, false);
            lblGo.transform.localPosition = Phase11Helper.ToUnity(0f, -220f);
            var marker = lblGo.AddComponent<TextMeshPro>();
            marker.fontSize = 18f;
            marker.alignment = TextAlignmentOptions.Center;
            marker.color = new Color(0.467f, 0.937f, 1f);
            _targets.Add((gate, id, marker));

            NeonRustVisual.AddSprite(gate.transform, id.StartsWith("coupler:") ? "coupler" : kind == GateKind.SonicLock ? "sonic" : "machinery",
                new Vector2(150f, 180f), new Vector2(0f, -90f));
            gate.GateCleared += () =>
            {
                if (!Progress.Complete(id)) return;
                if (kind == GateKind.FireVent) gate.SecureForEvacuation();
                ShowDialogue(WildfireText.Get("NR_DONE_" + id.Replace(':', '_').ToUpperInvariant(), "AXIOM-7: Target secured. Proceed to the next objective."), 5f);
            };
            return gate;
        }

        protected override void BuildObjectives()
        {
            Target("CollapsedWall", GateKind.RubbleWall, 1500f, "barrier:insertion");
            Target("FreightShipment", GateKind.RubbleWall, 11400f, "shipment:freight");
            Target("RunoffShipment", GateKind.FireVent, 17300f, "shipment:runoff", false);
            AddSeal("RunoffInterlock", 17600f, "shipment:runoff");
            Target("AuraPracticeLock", GateKind.SonicLock, 19500f, "lesson:aura");
            Target("HarmonicShipment", GateKind.SonicLock, 27200f, "shipment:harmonic");
            Target("WestUplink", GateKind.SonicLock, 27600f, "uplink:west");
            Target("EastUplink", GateKind.SonicLock, 34550f, "uplink:east");
            Target("WestCoupler", GateKind.SonicLock, 36900f, "coupler:west");
            Target("EastCoupler", GateKind.SonicLock, 37900f, "coupler:east");
            var relay = Target("CommRelay", GateKind.SonicLock, 39700f, "relay:central");
            relay.GateCleared += () => ShowDialogue("AURA PHOENICIA: Listen. That is what a free city sounds like. Comm grid down.", 8f);
            AddSeal("PracticeInterlock", 40800f, "lesson:mirage");

            var exitGo = new GameObject("ExtractionGate");
            exitGo.transform.SetParent(Actors, false);
            _exit = exitGo.AddComponent<PalaceObjective>();
            _exit.Kind = "Exit";
            _exit.SetSpawnPosition(new Vector2(47700f, 600f));
        }

        protected override void BuildHazards()
        {
            foreach (float x in new[] { 13700f, 15900f })
            {
                var fire = AddGate($"CoolingFire{x}", GateKind.FireVent, new Vector2(x, 600f), new Vector2(160f, 130f));
                fire.Acceptance = () => !GameplaySuspended;
            }
            foreach (float x in new[] { 29900f, 31400f, 32900f })
            {
                var beam = AddLaserField(new Vector2(x, RouteFloor(x) - 240f), 240f, 25f);
                beam.AlwaysActive = false;
                beam.ActiveDuration = 2f;
                beam.InactiveDuration = 2.2f;
            }
            var practice = AddLaserField(new Vector2(40500f, -1300f), 800f, 0f);
            practice.gameObject.name = "MiragePracticeBeam";
            foreach (float x in new[] { 43800f, 45000f, 46600f })
                AddLaserField(new Vector2(x, -1300f), 1900f);
        }

        private void AddSeal(string name, float x, string id)
        {
            var barrier = AddPlatform(x, -1300f, 24f, FullHeightFrom(RouteFloor(x)), PalaceSurface.Gate, false, name);
            _seals.Add((barrier, id));
        }

        private (Vector2 Position, bool Gunner) Member(float x, bool gunner)
        {
            float floor = RouteFloor(x);
            if (gunner)
            {
                foreach (var platform in World.GetComponentsInChildren<PalacePlatform>())
                {
                    if (platform.Surface == PalaceSurface.Gate || platform.Surface == PalaceSurface.Wall) continue;
                    var body = platform.GetComponent<GodotStaticBody2D>();
                    float px = body != null ? body.Position.x : 0f;
                    float py = body != null ? body.Position.y : 0f;
                    if (x >= px && x <= px + platform.Size.x) floor = Mathf.Min(floor, py);
                }
            }
            return (new Vector2(x, floor - (gunner ? 0f : 145f)), gunner);
        }

        protected override void SpawnEnemies()
        {
            float[][] centers =
            {
                new[] { 800f, 2800f, 4400f },
                new[] { 6600f, 8000f, 9400f, 10600f },
                new[] { 12400f, 14300f, 16200f },
                new[] { 20100f, 20900f },
                new[] { 22500f, 23900f, 25300f, 26500f },
                new[] { 28400f, 29800f, 31300f, 32800f, 33800f },
                new[] { 35400f, 36400f, 37400f, 38200f, 39000f },
                new[] { 43200f, 44400f, 45800f, 47200f }
            };
            for (int sector = 0; sector < centers.Length; sector++)
            for (int group = 0; group < centers[sector].Length; group++)
            {
                int s = sector + 1, g = group + 1;
                string id = $"s{s}-{g}";
                float x = centers[sector][group], floor = RouteFloor(x);
                var go = new GameObject("Encounter_" + id);
                go.transform.SetParent(Actors, false);
                var encounter = go.AddComponent<WildfireEncounter>();
                encounter.Id = id;
                encounter.Mission = this;
                encounter.Activation = new Rect(x - 430f, floor - 650f, 900f, 850f);
                encounter.ManualActivation = s == 7 && g >= 4;
                encounter.Members = g % 2 == 0
                    ? new[] { Member(x + 120f, true), Member(x + 300f, false), Member(x - 80f, false), Member(x + 390f, true) }
                    : new[] { Member(x + 100f, true), Member(x + 270f, false), Member(x - 70f, false) };
                if (s == 7 && g == 4) encounter.Acceptance = () => Progress.Has("coupler:east");
                if (s == 7 && g == 5) encounter.Acceptance = () => Progress.Has("encounter:s7-4");
                _encounters.Add(encounter);
                if (NeonRustProgress.RequiredEncounters.Contains("encounter:" + id))
                    AddSeal("CombatSeal_" + id, x + 470f, "encounter:" + id);
            }
        }

        protected override void OnLevelReady()
        {
            BeginArrivalPresentation(new GameObject("NeonRustIntro").AddComponent<NeonRustIntro>().gameObject);
            var auraGo = new GameObject("PhoeniciaJoins");
            auraGo.transform.SetParent(Actors, false);
            _aura = auraGo.AddComponent<RecruitBeat>();
            _aura.Level = this;
            _aura.Operative = "Aura Phoenicia";
            _aura.Position = new Vector2(18700f, 600f);
            _aura.RecruitmentCondition = () => !GameplaySuspended && Progress.Has("shipment:runoff");
            _aura.LessonCondition = () => Progress.Has("lesson:aura");
            _aura.Lines = new[]
            {
                "AURA PHOENICIA: Their denial-of-service hums in C-flat. Offended, honestly. Let me answer it.",
                "AXIOM-7: Aura Phoenicia has joined. Her Harmonic Pulse can open sonic locks, like the door at the tower."
            };

            var mirageGo = new GameObject("MirageJoins");
            mirageGo.transform.SetParent(Actors, false);
            _mirage = mirageGo.AddComponent<RecruitBeat>();
            _mirage.Level = this;
            _mirage.Operative = "Mirage Blade";
            _mirage.Position = new Vector2(40150f, -500f);
            _mirage.RecruitmentCondition = () => !GameplaySuspended && CommsBlackedOut;
            _mirage.LessonCondition = () => Progress.Has("lesson:mirage");
            _mirage.Lines = new[]
            {
                "MIRAGE BLADE: Patrols are blind. The route to the Border Fortress is open. Moving before you finish applauding.",
                "AXIOM-7: Mirage Blade has joined. His Phase Blink slips through laser fields that would kill anyone else."
            };

            Player.AbilityUsed += OnAbilityUsed;
            _previousPosition = Player.GlobalPosition;
        }

        private void OnAbilityUsed(string tag)
        {
            if (GameplaySuspended || tag != LevelCatalog.Phase || !_mirage.Triggered || Player.ActiveProfile.DisplayName != "Mirage Blade") return;
            if (_previousPosition.x < 40500f && _previousPosition.x >= 40320f && Player.GlobalPosition.x > 40528f &&
                Player.GlobalPosition.x - _previousPosition.x >= 96f && Player.IsPhased && Mathf.Abs(Player.GlobalPosition.y + 546f) < 90f)
            {
                Progress.Complete("lesson:mirage");
            }
        }

        protected override void UpdateMission()
        {
            if (GameplaySuspended) return;
            foreach (var target in _targets)
            {
                target.Marker.text = InputGlyphText.ToPlain(TargetGuidance(target.Event));
                target.Marker.gameObject.SetActive(!Progress.Has(target.Event));
            }
            if (_aura.Triggered) Progress.Complete("recruit:aura");
            if (_mirage.Triggered) Progress.Complete("recruit:mirage");
            if (Progress.Has("lesson:mirage") && !_mirage.Completed) _mirage.CheckLessonSuccess();
            foreach (var seal in _seals)
                if (Progress.Has(seal.Event) && !seal.Barrier.IsOpen) seal.Barrier.Open();
            if (Progress.Has("coupler:east"))
            {
                foreach (var encounter in _encounters.Where(e => e.ManualActivation &&
                    Mathf.Abs(Player.GlobalPosition.x - e.Activation.center.x) <= EncounterRetirementDistance))
                {
                    encounter.Activate();
                }
            }
            _previousPosition = Player.GlobalPosition;
            if (ExtractionReady && Vector2.Distance(Player.GlobalPosition, _exit.Position + new Vector2(0f, -80f)) < 130f)
                CompleteMission();
        }

        protected override string ComputeObjective()
        {
            var objective = Progress.Objective;
            string target = objective.Key switch
            {
                "BREACH" => "barrier:insertion", "FREIGHT" => "shipment:freight", "RUNOFF" => "shipment:runoff",
                "PRACTICE" => "lesson:aura", "CARGO" => "shipment:harmonic", "WEST" => "uplink:west",
                "EAST" => "uplink:east", "COUPLER_W" => "coupler:west", "COUPLER_E" => "coupler:east",
                "REINFORCE" or "RELAY" => "relay:central", _ => ""
            };
            string instruction = target.Length > 0 ? TargetGuidance(target) : WildfireText.Get("NR_" + objective.Key + "_LOCAL", objective.Text);
            if (objective.Key == "PHASE" || objective.Key == "ESCAPE") instruction += " / " + ContextGlyph("karate");
            return $"{Progress.Shipments}/3 CARGO  {Progress.Uplinks}/2 UPLINKS\n{instruction}";
        }

        private string TargetGuidance(string id)
        {
            string operative = id == "barrier:insertion" || id == "shipment:freight" ? "Apex Titan / Slam"
                : id == "shipment:runoff" ? "Oceanus / Tidal Torrent" : "Aura Phoenicia / Harmonic Pulse";
            string blockers = string.Join(", ", NeonRustProgress.Defenders(id).Where(d => !Progress.Has(d))
                .Select(d => d.Substring(10) + ": " + (_encounters.FirstOrDefault(e => "encounter:" + e.Id == d)?.RemainingMembers ?? 0)));
            return WildfireText.Get("NR_TARGET_" + id.Replace(':', '_').ToUpperInvariant(), id.Replace(':', ' ').ToUpperInvariant()) + "\n" +
                (blockers.Length > 0 ? WildfireText.Get("NR_LOCAL_DEFENDERS", "LOCAL DEFENDERS / {groups}").Replace("{groups}", blockers) + "\n" : "") +
                WildfireText.Get("NR_USE_" + (id == "shipment:runoff" ? "DOUSE" : id == "barrier:insertion" || id == "shipment:freight" ? "SLAM" : "RESONATE"), operative) +
                " / " + ContextGlyph("karate");
        }

        public bool HasCombatEvent(string id) => Progress.Has(id);
        public void CompleteCombatEvent(string id) => Progress.Complete(id);

        public bool CanActivateEncounter(int members)
        {
            foreach (var encounter in _encounters) encounter.RetireIfRemote();
            return _encounters.Sum(e => e.LivingMembers) + members <= 6;
        }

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

        protected override void OnRecoveryStarting()
        {
            _recoveringLocal = true;
            foreach (var r in _rounds)
                if (r != null) Destroy(r.gameObject);
            _rounds.Clear();
            foreach (var encounter in _encounters) encounter.ResetIncomplete();
        }

        protected override void OnRecoveryCompleted()
        {
            _previousPosition = Player.GlobalPosition;
            _recoveringLocal = false;
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended &&
            Progress.Has(shrine.name switch
            {
                "ShrineFreight" => "barrier:insertion",
                "ShrineRunoff" => "shipment:freight",
                "ShrineHarmonic" => "shipment:runoff",
                "ShrineWest" => "lesson:aura",
                "ShrineTower" => "uplink:west",
                "ShrineSummit" => "uplink:east",
                "ShrineEscape" => "lesson:mirage",
                _ => ""
            });
    }
}
