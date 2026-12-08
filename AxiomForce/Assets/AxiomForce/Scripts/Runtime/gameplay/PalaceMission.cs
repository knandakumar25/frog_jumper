#nullable enable
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Mission 1, "Ghost in the Gridlock": ~9,500 px side-scrolling infiltration of the Eternal Zen Dojo.
    /// </summary>
    public sealed class PalaceMission : CodeLevel
    {
        public bool BeaconNeutralized { get; private set; }
        public bool DataBladeRecovered { get; private set; }

        private const int BeaconShieldCharges = 2;
        private const float ParryRange = 900f;

        private PalaceObjective _beacon = null!;
        private PalaceObjective _dataBlade = null!;
        private PalaceObjective _extraction = null!;
        private PalacePlatform _dojoGate = null!;
        private bool _bladeHintShown;
        private TMP_Text? _bladeStatus;
        private TMP_Text? _lanternInstruction;
        private TMP_Text? _beaconStatus;
        private float _parrySuccessRemaining;
        private bool _courtDeflected;

        protected override int MissionNumber => 1;
        protected override Vector2 StartPosition => new Vector2(200f, 600f - FeetOffset);
        protected override string? BackdropPath => "app://assets/images/level1/palace_garden_painted.png";
        protected override string CompletionLine => "MISSION COMPLETE  /  THE ETERNAL MEMORY";
        protected override string IntroLine() => "KAITO: They do not just take our land; they delete our soul. We will save the story.";

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("ShrineGorge", new Vector2(3700f, -640f)),
            ("ShrineRooftop", new Vector2(5780f, -640f)),
            ("ShrineCourt", new Vector2(7080f, 0f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(2085f, 350f),
            new Vector2(4450f, -850f),
            new Vector2(7630f, -150f)
        };

        protected override string FragmentLog(int found) => found switch
        {
            1 => "ARCHIVE LOG: The garden once marked the changing of each imperial season.",
            2 => "ARCHIVE LOG: The dojo sheltered historians during the first occupation.",
            _ => "ARCHIVE LOG: The Data-Blade holds the testimony of every erased district."
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, 600f, 1200f, 700f);
            AddPlatform(520f, 540f, 160f, 60f);
            AddPlatform(1230f, 612f, 70f, 60f);
            AddPlatform(1420f, 600f, 520f, 700f);
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);

            AddPlatform(1940f, 500f, 420f, 800f);
            AddPlatform(2360f, 400f, 340f, 900f);
            AddPlatform(2010f, 350f, 150f, 22f, PalaceSurface.Wood, true, "FragmentPerchLantern");
            AddPlatform(2700f, 400f, 440f, 26f, PalaceSurface.Wood, true, "LanternBridge");
            AddPlatform(2896f, 196f, 48f, 28f, PalaceSurface.Stone, false, "LaserBracket");

            AddPlatform(3140f, 400f, 330f, 900f, PalaceSurface.Stone, false, "GorgeFloor");
            AddPlatform(3140f, -820f, 90f, 1070f, PalaceSurface.Wall, false, "GorgeWestWall");
            AddPlatform(3470f, -640f, 90f, 1040f, PalaceSurface.Wall, false, "GorgeEastWall");
            float[] ledgeY = { 250f, 100f, -50f, -200f, -350f, -500f };
            for (int i = 0; i < ledgeY.Length; i++)
                AddPlatform(i % 2 == 0 ? 3340f : 3230f, ledgeY[i], 130f, 22f, PalaceSurface.Wood, true, $"GorgeLedge{i + 1}");

            AddPlatform(3560f, -640f, 560f, 90f, PalaceSurface.Roof);
            AddPlatform(4300f, -700f, 360f, 90f, PalaceSurface.Roof);
            AddPlatform(4380f, -850f, 140f, 22f, PalaceSurface.Wood, true, "FragmentPerchRoof");
            AddPlatform(4860f, -640f, 300f, 90f, PalaceSurface.Roof);
            AddMover("SkyFerry", new Vector2(5200f, -640f), new Vector2(240f, 0f), 5.5f);
            AddPlatform(5640f, -640f, 420f, 90f, PalaceSurface.Roof);

            float[] shelfY = { -520f, -400f, -280f, -160f };
            for (int i = 0; i < shelfY.Length; i++)
                AddPlatform(6120f + i * 220f, shelfY[i], 160f, 22f, PalaceSurface.Wood, true, $"ArchiveShelf{i + 1}");
            AddPlatform(7560f, -150f, 140f, 22f, PalaceSurface.Wood, true, "FragmentPerchArchive");

            AddPlatform(6960f, 0f, 2400f, 900f, PalaceSurface.Stone, false, "ArchiveCourtFloor");
            AddPlatform(8420f, -60f, 160f, 60f, PalaceSurface.Stone, false, "BeaconDais");
            _dojoGate = AddPlatform(8900f, WorldBounds.y, 40f, -WorldBounds.y, PalaceSurface.Gate, false, "DojoGate");
            AddPlatform(9360f, WorldBounds.y, 100f, 1400f, PalaceSurface.Wall, false, "EastWall");
        }

        protected override void BuildObjectives()
        {
            var beaconGo = new GameObject("DemolitionBeacon");
            beaconGo.transform.SetParent(Actors, false);
            _beacon = beaconGo.AddComponent<PalaceObjective>();
            _beacon.Kind = "Beacon";
            _beacon.ShieldCharges = BeaconShieldCharges;
            _beacon.SetSpawnPosition(new Vector2(8500f, -60f));
            _beacon.Neutralized += OnBeaconNeutralized;

            var bladeGo = new GameObject("DataBlade");
            bladeGo.transform.SetParent(Actors, false);
            _dataBlade = bladeGo.AddComponent<PalaceObjective>();
            _dataBlade.Kind = "Blade";
            _dataBlade.Sealed = true;
            _dataBlade.SetSpawnPosition(new Vector2(9080f, 0f));

            var exitGo = new GameObject("ExtractionGate");
            exitGo.transform.SetParent(Actors, false);
            _extraction = exitGo.AddComponent<PalaceObjective>();
            _extraction.Kind = "Exit";
            _extraction.SetSpawnPosition(new Vector2(9250f, 0f));

            Player.ParryDeflected += OnParryDeflected;
        }

        protected override void BuildHazards()
        {
            var laserPrefab = Resources.Load<GameObject>("Phase10/cyber_laser_grid_2d");
            var bridgeGo = laserPrefab != null ? Instantiate(laserPrefab, Actors, false) : new GameObject("BridgeLaser");
            if (laserPrefab == null) bridgeGo.transform.SetParent(Actors, false);
            var bridgeLaser = bridgeGo.GetComponent<CyberLaserGrid2D>() ?? bridgeGo.AddComponent<CyberLaserGrid2D>();
            bridgeLaser.BeamLength = 176f;
            bridgeLaser.ActiveDuration = 2.0f;
            bridgeLaser.InactiveDuration = 2.2f;
            bridgeGo.transform.localPosition = Phase11Helper.ToUnity(2920f, 224f);

            var tripGo = laserPrefab != null ? Instantiate(laserPrefab, Actors, false) : new GameObject("TripwireLaser");
            if (laserPrefab == null) tripGo.transform.SetParent(Actors, false);
            var tripwire = tripGo.GetComponent<CyberLaserGrid2D>() ?? tripGo.AddComponent<CyberLaserGrid2D>();
            tripwire.BeamLength = 88f;
            tripwire.AlwaysActive = true;
            tripwire.Damage = 15f;
            tripGo.transform.localPosition = Phase11Helper.ToUnity(7660f, -88f);

            var surgePrefab = Resources.Load<GameObject>("Phase10/cyber_hazard_floor_2d");
            var surgeGo = surgePrefab != null ? Instantiate(surgePrefab, Actors, false) : new GameObject("SurgePlate");
            if (surgePrefab == null) surgeGo.transform.SetParent(Actors, false);
            var surge = surgeGo.GetComponent<CyberHazardFloor2D>() ?? surgeGo.AddComponent<CyberHazardFloor2D>();
            surge.FloorWidth = 180f;
            surge.ActiveDuration = 2.4f;
            surge.InactiveDuration = 2.0f;
            surgeGo.transform.localPosition = Phase11Helper.ToUnity(7280f, -8f);
        }

        protected override void SpawnEnemies()
        {
            var positions = new[]
            {
                new Vector2(960f, 330f), new Vector2(2140f, 150f), new Vector2(2520f, 40f),
                new Vector2(3850f, -900f), new Vector2(4620f, -920f), new Vector2(5420f, -900f),
                new Vector2(7400f, -330f), new Vector2(7840f, -330f),
                new Vector2(8240f, -320f), new Vector2(8700f, -330f), new Vector2(8500f, -470f)
            };
            for (int i = 0; i < positions.Length; i++)
                AddSentry($"PurgeSentry{i + 1:00}", positions[i], i >= 8 ? 90f : 70f);
        }

        protected override void OnLevelReady()
        {
            _lanternInstruction = CreateWorldText(transform, "LanternInstruction", Vector2.zero, 18f);
            if (_lanternInstruction != null) _lanternInstruction.gameObject.SetActive(false);
            _bladeStatus = CreateWorldText(_dataBlade.transform, "BladeStatus", new Vector2(0f, -210f), 18f);
            _beaconStatus = CreateWorldText(_beacon.transform, "BeaconStatus", new Vector2(0f, -200f), 18f);

            var beatGo = new GameObject("ParryLesson");
            beatGo.transform.SetParent(Actors, false);
            var beat = beatGo.AddComponent<RecruitBeat>();
            beat.Level = this;
            beat.Operative = "Cyber Shogun";
            beat.Position = new Vector2(1700f, 600f);
            beat.Lines = new[]
            {
                "AXIOM-7: Sentry fire ahead. Time your Kinetic Parry on the shot and it becomes theirs.",
                "AXIOM-7: The demolition beacon is shielded. Only parried sentry fire can overload that field."
            };
        }

        private static TMP_Text CreateWorldText(Transform parent, string name, Vector2 pixelOffset, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Phase11Helper.ToUnity(pixelOffset.x, pixelOffset.y);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.467f, 0.937f, 1f);
            return tmp;
        }

        protected override void Update()
        {
            base.Update();
            if (_lanternInstruction == null || MissionComplete || ArrivalActive) return;
            _parrySuccessRemaining = Mathf.Max(0f, _parrySuccessRemaining - Time.deltaTime);
            bool inCourt = Player.GlobalPosition.x >= 1550f && Player.GlobalPosition.x < 3100f;
            _lanternInstruction.gameObject.SetActive(inCourt && (!_courtDeflected || _parrySuccessRemaining > 0f));
            Phase11Helper.SetText(_lanternInstruction, _courtDeflected
                ? WildfireText.Get("PALACE_PARRY_SUCCESS", "DEFLECTION CONFIRMED / KINETIC PARRY")
                : WildfireText.Get("PALACE_PARRY_CONTEXT", "KINETIC PARRY / {ability} as a sentry shot lands. Deflect it back.").Replace("{ability}", ContextGlyph("karate")));
            if (_beaconStatus != null)
                Phase11Helper.SetText(_beaconStatus, BeaconNeutralized ? "" : BeaconGuidance());
            if (_bladeStatus != null)
            {
                _bladeStatus.text = BeaconNeutralized
                    ? WildfireText.Get("PALACE_BLADE_READY", "DATA-BLADE / ACCESSIBLE")
                    : _beacon.Shielded
                        ? WildfireText.Get("PALACE_BLADE_SEALED", "DATA-BLADE / SEALED\nOVERLOAD SHIELD, THEN STRIKE BEACON")
                        : WildfireText.Get("PALACE_BLADE_EXPOSED", "DATA-BLADE / SEALED\nSTRIKE THE EXPOSED BEACON");
                _bladeStatus.color = BeaconNeutralized ? new Color(0.467f, 1f, 0.729f) : new Color(1f, 0.812f, 0.541f);
            }
        }

        private string BeaconGuidance() => _beacon.Shielded
            ? WildfireText.Get("PALACE_BEACON_SHIELD", "BEACON SHIELD / {charges} CHARGES\nKINETIC PARRY: {ability} as nearby sentry fire lands")
                .Replace("{charges}", _beacon.ShieldCharges.ToString()).Replace("{ability}", ContextGlyph("karate"))
            : WildfireText.Get("PALACE_BEACON_EXPOSED", "Shield down—strike the beacon");

        private void OnParryDeflected(Component? source)
        {
            if (Player.GlobalPosition.x >= 1550f && Player.GlobalPosition.x < 3100f)
            {
                _courtDeflected = true;
                _parrySuccessRemaining = 3f;
            }
            if (BeaconNeutralized || !_beacon.Shielded) return;
            if (Vector2.Distance(_beacon.Position, Player.GlobalPosition) > ParryRange) return;
            bool dropped = _beacon.HitShield();
            ShowDialogue(dropped ? "BEACON SHIELD OVERLOADED. Strike it now!" : "Shield charge overloaded. Parry again.", 4f);
        }

        public void CollectNearbyObjectives()
        {
            CollectFragments();
            UpdateMission();
        }

        protected override void UpdateMission()
        {
            float bladeDistance = Vector2.Distance(Player.GlobalPosition, _dataBlade.Position + new Vector2(0f, -60f));
            if (!DataBladeRecovered && bladeDistance < 110f)
            {
                if (!BeaconNeutralized)
                {
                    if (!_bladeHintShown) ShowDialogue("The Data-Blade is sealed. Destroy the demolition beacon first.", 5f);
                    _bladeHintShown = true;
                }
                else
                {
                    DataBladeRecovered = true;
                    _dataBlade.SetCollected();
                    ShowDialogue("DATA-BLADE SECURED. AXIOM-7: Enforcer signatures converging. Reach the extraction gate!", 8f);
                    AddSentry("ReroutedEnforcer1", new Vector2(8980f, -330f), 100f);
                    AddSentry("ReroutedEnforcer2", new Vector2(9170f, -360f), 100f);
                }
            }
            if (DataBladeRecovered && Vector2.Distance(Player.GlobalPosition, _extraction.Position + new Vector2(0f, -80f)) < 120f)
            {
                ShowDialogue("The dojo falls, but the resistance rises. Tokyo remembers.", 6f);
                CompleteMission();
            }
        }

        protected override string ComputeObjective()
        {
            float x = Player.GlobalPosition.x;
            if (DataBladeRecovered) return "Reach the extraction gate";
            if (BeaconNeutralized) return "Take the Data-Blade from the dojo core";
            if (x > 7000f) return BeaconGuidance();
            if (x > 5600f) return "Descend into the archive";
            if (x > 3560f) return "Run the palace rooftops";
            if (x > 3100f) return "Climb the Blossom Gorge";
            if (x > 1500f) return "Cross the Lantern Court";
            return "Infiltrate the Eternal Zen Dojo";
        }

        private void OnBeaconNeutralized()
        {
            BeaconNeutralized = true;
            _dataBlade.Sealed = false;
            _dojoGate.Open();
            ShowDialogue("AXIOM-7: Beacon neutralized. The dojo gate is unsealed. Take the Data-Blade!", 8f);
        }
    }
}
