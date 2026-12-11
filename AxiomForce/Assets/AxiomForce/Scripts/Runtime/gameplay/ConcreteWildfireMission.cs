#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Mission 2: six linear sectors of finite combat, local rescues, biometric spires, and a stationary siege battery.
    /// </summary>
    public sealed class ConcreteWildfireMission : CodeLevel, IFiniteCombatHost
    {
        public CyberShogun CombatPlayer => Player;
        public bool HasCombatEvent(string id) => Progress.Has(id);
        public void CompleteCombatEvent(string id) => Progress.Complete(id);
        public bool CanActivateEncounter(int members) => true;
        public float EncounterRetirementDistance => 1500f;
        public WildfireProgress Progress { get; } = new WildfireProgress();
        public int SpiresDisabled => Progress.Spires;
        public int CivilianGroupsEvacuated => Progress.Rescued;
        public bool MembraneOpen => SpiresDisabled == 3;
        public bool GameplaySuspended => ArrivalActive || _recoveringLocal || MissionComplete || Player.CurrentHealth <= 0f;
        public WildfireArtillery Artillery { get; private set; } = null!;
        public WildfireBattery Battery { get; private set; } = null!;
        public bool ExtractionReady => Progress.CanExtract;
        public bool DressingEnabled = true;

        private readonly List<WildfireEncounter> _encounters = new List<WildfireEncounter>();
        private readonly List<(PalaceObjective Spire, string Encounter, TMP_Text Label)> _spireDefenses = new List<(PalaceObjective, string, TMP_Text)>();
        private readonly List<WildfireRescueGroup> _rescues = new List<WildfireRescueGroup>();
        private readonly List<WildfireRound> _rounds = new List<WildfireRound>();
        private PalacePlatform _membrane = null!;
        private PalaceObjective _exit = null!;
        private AbilityGate _finalRubble = null!;
        private bool _recoveringLocal;

        public string AbilityControl => ContextBinding("karate");
        public int RemainingDefenders(string id) => _encounters.FirstOrDefault(e => "encounter:" + e.Id == id)?.RemainingMembers ?? 0;

        protected override int MissionNumber => 2;
        protected override RectInt WorldBounds => new RectInt(0, -700, 35800, 1520);
        protected override Vector2 StartPosition => new Vector2(200f, 600f - FeetOffset);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Wildfire;
        protected override Color PlatformTint => new Color(1f, 0.86f, 0.8f);
        protected override string CompletionLine => WildfireText.Get("WF_COMPLETE", "MISSION COMPLETE / ALL EVACUEES SAFE. BATTERY SILENCED.");
        protected override string IntroLine() => WildfireText.Get("WF_INTRO", "AXIOM-7: Secure three civilian routes, disable the biometric spires, and silence the siege battery.");
        protected override string TitleCardObjective(string narrativeObjective) => WildfireText.Get("WF_BRIEFING", "Secure three civilian shelters. Disable the biometric spires. Destroy the siege battery.");

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("ShrineRoad", new Vector2(5400f, 600f)),
            ("ShrineOverpass", new Vector2(16000f, 600f)),
            ("ShrineMembrane", new Vector2(24800f, 600f)),
            ("ShrineBattery", new Vector2(28300f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(8500f, 390f),
            new Vector2(13350f, 450f),
            new Vector2(21300f, 170f)
        };

        protected override string FragmentLog(int found) => WildfireText.Get($"WF_FRAGMENT_{found}", found switch
        {
            1 => "LOG: They fenced our neighbourhoods one street at a time, calling each fence temporary.",
            2 => "LOG: The scanner spires read faces, not names. We started wearing each other's.",
            _ => "LOG: Zone 4 held four thousand families. The census says forty."
        });

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, -700f, 160f, 2100f, PalaceSurface.Wall);
            AddPlatform(-100f, 600f, 11300f, 700f, PalaceSurface.Concrete);
            foreach (float x in new[] { 900f, 2400f, 3700f, 7000f, 9200f, 10400f })
                AddPlatform(x, 510f, 170f, 90f, PalaceSurface.Concrete);
            AddPlatform(8200f, 500f, 160f, 100f, PalaceSurface.Concrete);
            AddPlatform(8400f, 390f, 230f, 24f, PalaceSurface.Steel, true, "FragmentPerchRoad");
            for (int i = 0; i < 4; i++)
            {
                float x = 11200f + i * 1200f;
                AddMover($"OverpassFerry{i + 1}", new Vector2(x + 150f, 600f), new Vector2(330f, 0f), 4.5f);
                AddPlatform(x + 500f, 600f, 700f, 70f, PalaceSurface.Concrete, false, $"OverpassIsland{i + 1}");
            }
            AddPlatform(13150f, 520f, 150f, 80f, PalaceSurface.Concrete);
            AddPlatform(13270f, 450f, 180f, 24f, PalaceSurface.Steel, true, "FragmentPerchIsland");
            AddPlatform(16000f, 600f, 19800f, 700f, PalaceSurface.Concrete);
            for (int i = 0; i < 3; i++)
            {
                AddPlatform(19500f + i * 220f, 490f - i * 110f, 220f, 110f + i * 110f, PalaceSurface.Concrete);
                AddPlatform(21100f + i * 220f, 270f + i * 110f, 220f, 330f - i * 110f, PalaceSurface.Concrete);
            }
            AddPlatform(20160f, 270f, 940f, 330f, PalaceSurface.Concrete, false, "SpireTower");
            AddPlatform(21180f, 170f, 240f, 24f, PalaceSurface.Steel, true, "FragmentPerchCompound");
            foreach (float x in new[] { 17000f, 18100f, 22600f, 26100f, 28000f, 29000f, 31900f })
                AddPlatform(x, 500f, 170f, 100f, PalaceSurface.Concrete);
            _membrane = AddPlatform(24400f, -700f, 40f, 1300f, PalaceSurface.Gate, false, "Membrane");
            AddPlatform(35800f, -700f, 100f, 2000f, PalaceSurface.Wall, false, "EastWall");
        }

        protected override void BuildObjectives()
        {
            AddGate("OceanusPracticeFire", GateKind.FireVent, new Vector2(6100f, 600f), new Vector2(180f, 100f));
            AddGate("FireCorridor1", GateKind.FireVent, new Vector2(6700f, 600f), new Vector2(320f, 200f));
            var residentialFire = AddGate("ResidentialRouteFire", GateKind.FireVent, new Vector2(9850f, 600f), new Vector2(180f, 170f));
            AddGate("FireCorridor2", GateKind.FireVent, new Vector2(10700f, 600f), new Vector2(300f, 170f));
            var overpassFire = AddGate("OverpassRouteFire", GateKind.FireVent, new Vector2(15600f, 600f), new Vector2(150f, 150f));
            AddGate("SpireFire", GateKind.FireVent, new Vector2(22900f, 600f), new Vector2(280f, 190f));
            TrackBarrier(AddGate("TitanPracticeRubble", GateKind.RubbleWall, new Vector2(25500f, 600f), new Vector2(140f, FullHeightFrom(600f))), "lesson");
            TrackBarrier(AddGate("DefendedRubble", GateKind.RubbleWall, new Vector2(27200f, 600f), new Vector2(140f, FullHeightFrom(600f))), "approach");
            _finalRubble = AddGate("MembraneRubble", GateKind.RubbleWall, new Vector2(33100f, 600f), new Vector2(150f, FullHeightFrom(600f)));
            TrackBarrier(_finalRubble, "final");

            AddSpire("BiometricSpire1", "street", new Vector2(17600f, 600f));
            AddSpire("BiometricSpire2", "tower", new Vector2(20500f, 270f));
            AddSpire("BiometricSpire3", "courtyard", new Vector2(23400f, 600f));

            var exitGo = new GameObject("ExtractionGate");
            exitGo.transform.SetParent(Actors, false);
            _exit = exitGo.AddComponent<PalaceObjective>();
            _exit.Kind = "Exit";
            _exit.SetSpawnPosition(new Vector2(35100f, 600f));

            AddRescue("residential", new Vector2(9650f, 600f), new[] { "encounter:residential-route" }, new[] { residentialFire });
            AddRescue("overpass", new Vector2(15380f, 600f), new[] { "encounter:overpass-exit" }, new[] { overpassFire });
            AddRescue("extraction", new Vector2(33300f, 600f), new[] { "encounter:extraction-guard", "barrier:final", "battery:core" }, Array.Empty<AbilityGate>());
        }

        private void TrackBarrier(AbilityGate gate, string id) => gate.GateCleared += () => Progress.Complete("barrier:" + id);

        private void AddSpire(string name, string id, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var spire = go.AddComponent<PalaceObjective>();
            spire.Kind = "Beacon";
            spire.ShieldCharges = 1;
            spire.SetSpawnPosition(position);
            spire.Neutralized += () =>
            {
                if (!Progress.Complete("spire:" + id)) return;
                if (!MembraneOpen) return;
                _membrane.Open();
                ShowDialogue(WildfireText.Get("WF_MEMBRANE", "OCEANUS: The membrane is falling. Move, all of you, now!"), 7f);
            };
            var lblGo = new GameObject("DefenseStatus");
            lblGo.transform.SetParent(go.transform, false);
            lblGo.transform.localPosition = Phase11Helper.ToUnity(0f, -195f);
            var marker = lblGo.AddComponent<TextMeshPro>();
            SetUpWorldLabel(marker);
            marker.alignment = TextAlignmentOptions.Center;
            marker.color = new Color(1f, 0.812f, 0.541f);
            _spireDefenses.Add((spire, "spire-" + id, marker));
        }

        private void AddRescue(string id, Vector2 position, string[] conditions, AbilityGate[] fires)
        {
            var go = new GameObject("Rescue_" + id);
            go.transform.SetParent(Actors, false);
            var group = go.AddComponent<WildfireRescueGroup>();
            group.Id = id;
            group.Mission = this;
            group.Conditions = conditions;
            group.RouteFires = fires;
            group.ShelterOffset = new Vector2(440f, 0f);
            group.Position = position;
            _rescues.Add(group);
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("road-parry", 1200f, 2);
            AddEncounter("road-dash", 3500f, 3);
            AddEncounter("residential-entry", 7350f, 3);
            AddEncounter("residential-roofs", 8750f, 3);
            AddEncounter("residential-route", 9550f, 3);
            AddEncounter("overpass-west", 12100f, 2);
            AddEncounter("overpass-center", 13300f, 2, 520f);
            AddEncounter("overpass-east", 14500f, 2);
            AddEncounter("overpass-exit", 15500f, 3);
            AddEncounter("compound-barricade", 16800f, 3);
            AddEncounter("spire-street", 17550f, 4);
            AddEncounter("compound-approach", 18800f, 3);
            AddEncounter("spire-tower", 20500f, 4, 270f);
            AddEncounter("compound-descent", 22000f, 3);
            AddEncounter("spire-courtyard", 23400f, 4);
            AddEncounter("breach-approach", 26500f, 3);
            AddEncounter("breach-defense", 27600f, 4);
            AddEncounter("battery-approach", 29500f, 3);
            var reinforcements = AddEncounter("battery-reinforcements", 31000f, 4, 600f, true);
            AddEncounter("extraction-guard", 33800f, 3);

            var batGo = new GameObject("SiegeBattery");
            batGo.transform.SetParent(Actors, false);
            Battery = batGo.AddComponent<WildfireBattery>();
            Battery.Mission = this;
            Battery.Reinforcements = reinforcements;
            Battery.Position = new Vector2(30800f, 600f);
        }

        private WildfireEncounter AddEncounter(string id, float x, int count, float floor = 600f, bool manual = false)
        {
            var members = new (Vector2, bool)[count];
            for (int i = 0; i < count; i++)
                members[i] = (new Vector2(x + (i - (count - 1) * 0.5f) * 120f, i % 2 == 0 ? floor : floor - 140f), i % 2 == 0);
            var go = new GameObject("Encounter_" + id);
            go.transform.SetParent(Actors, false);
            var encounter = go.AddComponent<WildfireEncounter>();
            encounter.Id = id;
            encounter.Mission = this;
            encounter.Members = members;
            encounter.ManualActivation = manual;
            encounter.Activation = new Rect(x - 650f, floor - 650f, 1300f, 750f);
            _encounters.Add(encounter);
            return encounter;
        }

        protected override void BuildHazards()
        {
            var artGo = new GameObject("Artillery");
            artGo.transform.SetParent(Actors, false);
            Artillery = artGo.AddComponent<WildfireArtillery>();
            Artillery.Mission = this;
            Artillery.Lanes = new[]
            {
                new Rect(2600f, 200f, 650f, 400f), new Rect(7450f, 200f, 650f, 400f),
                new Rect(18000f, 200f, 650f, 400f), new Rect(22200f, 200f, 650f, 400f),
                new Rect(26100f, 200f, 650f, 400f), new Rect(28900f, 200f, 2800f, 400f)
            };
        }

        protected override void OnLevelReady()
        {
            // The original: BeginArrivalPresentation() with the Concrete Wildfire intro, after the mission is fully built.
            BeginArrivalPresentation(new GameObject("ConcreteWildfireIntro").AddComponent<ConcreteWildfireIntro>().gameObject);
            var oceanusGo = new GameObject("OceanusJoins");
            oceanusGo.transform.SetParent(Actors, false);
            var oceanus = oceanusGo.AddComponent<RecruitBeat>();
            oceanus.Level = this;
            oceanus.Operative = "Oceanus";
            oceanus.Position = new Vector2(5700f, 600f);
            oceanus.Lines = new[]
            {
                "OCEANUS: As long as I draw breath, they will not relocate us like cargo in our own city. The tide rises HERE.",
                WildfireText.Get("WF_OCEANUS_LESSON", "AXIOM-7: Oceanus has joined. Practice Tidal Torrent on the isolated vent, then secure the residential route.")
            };

            var titanGo = new GameObject("TitanJoins");
            titanGo.transform.SetParent(Actors, false);
            var titan = titanGo.AddComponent<RecruitBeat>();
            titan.Level = this;
            titan.Operative = "Apex Titan";
            titan.Position = new Vector2(25000f, 600f);
            titan.Lines = new[]
            {
                "APEX TITAN: Nobody crosses me today, little ones. When the shells come, stand close. I am the wall they hit.",
                WildfireText.Get("WF_TITAN_LESSON", "AXIOM-7: Apex Titan has joined. Practice Tectonic Slam on the safe rubble before the defended breach.")
            };

            var hud = transform.Find("MissionHUD");
            if (hud != null) Battery.BindHud(hud);
            if (DressingEnabled) DressRoute();
        }

        private void DressRoute()
        {
            foreach (float x in new[] { 600f, 2800f, 4700f, 7200f, 8800f, 10300f, 16600f, 18400f, 22200f, 23800f, 26200f, 27900f, 29200f, 32300f, 34600f })
            {
                var scenery = new GameObject("DamagedFacade");
                scenery.transform.SetParent(World, false);
                scenery.transform.localPosition = Phase11Helper.ToUnity(x, 600f);
                WildfireVisual.AddSprite(scenery.transform, "facade", new Vector2(950f, 600f), new Vector2(0f, -290f));
            }
        }

        protected override void UpdateMission()
        {
            foreach (var (spire, encounter, label) in _spireDefenses)
            {
                if (spire.Shielded && Progress.Has("encounter:" + encounter)) spire.HitShield();
                label.text = spire.Shielded
                    ? WildfireText.Get("WF_SPIRE_DEFENSE", "SPIRE SHIELD / {group}\n{count} LOCAL DEFENDERS REMAIN")
                        .Replace("{group}", encounter).Replace("{count}", RemainingDefenders("encounter:" + encounter).ToString())
                    : WildfireText.Get("WF_SPIRE_EXPOSED", "SPIRE EXPOSED / STRIKE THE SCANNER");
            }
            if (!ExtractionReady || Vector2.Distance(Player.GlobalPosition, _exit.Position + new Vector2(0f, -80f)) >= 130f) return;
            Artillery.StopForever();
            CompleteMission();
        }

        protected override string ComputeObjective()
        {
            string key, text;
            float x = Player.GlobalPosition.x;
            if (x < 5200f) { key = "ROAD"; text = "Follow the evacuation road; parry cyan rounds and dash between cover"; }
            else if (!Progress.Has("rescue:residential")) { key = "RESIDENTIAL"; text = "Residential shelter: defeat guards and douse the route fire"; }
            else if (!Progress.Has("rescue:overpass")) { key = "OVERPASS"; text = "Cross the overpass; clear guards and fire at the east shelter"; }
            else if (!MembraneOpen) { key = "SPIRES"; text = "Defeat each spire's defenders, then destroy its exposed scanner"; }
            else if (x < 25500f && !Progress.Has("barrier:lesson")) { key = "TITAN"; text = "Recruit Apex Titan beyond the membrane; practice Slam on the safe wall"; }
            else if (!Battery.Destroyed) { key = "BATTERY"; text = "Destroy both battery relays, then the exposed core"; }
            else if (!_finalRubble.Cleared) { key = "FINAL_WALL"; text = "Break the final barrier with Titan's Tectonic Slam"; }
            else if (!Progress.Has("rescue:extraction")) { key = "FINAL_RESCUE"; text = "Defeat extraction guards and secure the last civilian group"; }
            else { key = "EXTRACT"; text = "All civilians safe. Reach extraction"; }
            string instruction = WildfireText.Get("WF_OBJECTIVE_" + key, text);
            var rescue = _rescues.FirstOrDefault(r => !r.Evacuated);
            if (rescue != null && (key == "RESIDENTIAL" || key == "OVERPASS" || key == "FINAL_RESCUE"))
                instruction = rescue.Id.ToUpperInvariant() + " / " + rescue.StatusText;
            if (key == "TITAN" || key == "FINAL_WALL") instruction += " / " + ContextGlyph("karate");
            return $"{WildfireText.Get("WF_EVAC", "EVAC")} {CivilianGroupsEvacuated}/3 | {WildfireText.Get("WF_SPIRES", "SPIRES")} {SpiresDisabled}/3\n{instruction}";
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
            Artillery.CancelPending();
            foreach (var r in _rounds)
                if (r != null) Destroy(r.gameObject);
            _rounds.Clear();
            foreach (var encounter in _encounters) encounter.ResetIncomplete();
        }

        protected override void OnRecoveryCompleted() => _recoveringLocal = false;

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) =>
            shrine.name != "ShrineOverpass" || Progress.Has("route:overpass");
    }
}
