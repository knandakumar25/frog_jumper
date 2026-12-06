#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 8: Stratos Docks - Act III Opener with AERO-CENTURION.</summary>
    public sealed class StratosDocksMission : StandardLaterMission<StratosProgress, AeroCenturionBoss2D>
    {
        protected override int MissionNumber => 8;
        protected override RectInt WorldBounds => new RectInt(0, -1400, 26500, 2200);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Dawn;
        protected override Color PlatformTint => new Color(0.25f, 0.35f, 0.48f);
        public override string MusicPath => "res://assets/cutscenes/stratos_docks_intro/atmosphere.ogg";
        protected override string TitleCardTitle(string narrativeTitle) => WildfireText.Get("STRATOS_DOCKS_TITLE", "STRATOS DOCKS");
        protected override string CompletionLine => "STRATOS DOCKS SECURED // VTOL GUNSHIP COMMANDEERED // ASCENDING TO THE CITADEL SPIRE";

        protected override string BossName => "AeroCenturion";
        protected override Vector2 BossSpawnPosition => new Vector2(21800f, 420f);
        protected override float ArenaEntryX => 20500f;
        protected override string BossPhasePrefix => "aero_guardian_phase";
        protected override string[] BossFormations => new[] { "hangar1", "hangar2", "hangar3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("DockPerimeter", new Vector2(500f, 600f)), ("FuelConduits", new Vector2(5500f, 600f)),
            ("ScannerArray", new Vector2(11000f, 600f)), ("FlakDeck", new Vector2(16500f, 600f)),
            ("AeroCenturionArena", new Vector2(20500f, 600f)), ("VtolLaunchPad", new Vector2(24500f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19200f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1400f, 100f, 2200f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 26500f, 900f, PalaceSurface.Concrete, false, "DockFoundation");
            AddPlatform(26500f, -1400f, 100f, 2200f, PalaceSurface.Wall);

            AddObjectiveGate("CryoFuelGate", GateKind.FireVent, new Vector2(4500f, 600f), "cryo_fuel_douse");
            AddObjectiveGate("TitanClampGate", GateKind.RubbleWall, new Vector2(8500f, 600f), "titan_clamp_shatter");
            AddObjectiveGate("RadarLockGate", GateKind.SonicLock, new Vector2(14500f, 600f), "radar_resonance_disable");
            AddObjectiveGate("FlakHeatGate", GateKind.HeatVent, new Vector2(17800f, 600f), "flak_bulwark_breach");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the Godot mission's positions (Godot builds these in BuildObjectives).
            AddCoolantVent("CryoVent1", new Vector2(6400f, 600f), 0.0f);
            AddCoolantVent("CryoVent2", new Vector2(7800f, 600f), 1.2f);
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            TrackPhaseBoundary(laser, "scanner_grid_phase");

            var termGo = new GameObject("VtolTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(24800f, 600f));

            var exitGo = new GameObject("VtolBoardingRampTrigger");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(25900f, 600f));
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("dock1", new Rect(1000f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("dock2", new Rect(2600f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            AddEncounter("fuel1", new Rect(5800f, 200f, 1200f, 500f), new[] { (new Vector2(6400f, 554f), true), (new Vector2(6700f, 554f), false) });
            AddEncounter("fuel2", new Rect(7400f, 200f, 1200f, 500f), new[] { (new Vector2(8000f, 554f), true), (new Vector2(8300f, 554f), true) });
            AddEncounter("radar1", new Rect(11200f, 200f, 1200f, 500f), new[] { (new Vector2(11800f, 554f), false), (new Vector2(12100f, 554f), true) });
            AddEncounter("radar2", new Rect(13600f, 200f, 1200f, 500f), new[] { (new Vector2(14200f, 554f), true), (new Vector2(14500f, 554f), true) });
            AddEncounter("flak1", new Rect(16800f, 200f, 1200f, 500f), new[] { (new Vector2(17400f, 554f), true), (new Vector2(17700f, 554f), false) });
            AddEncounter("flak2", new Rect(18600f, 200f, 1200f, 500f), new[] { (new Vector2(19200f, 554f), true), (new Vector2(19500f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "DockPerimeter" => true,
            "FuelConduits" => Progress.Has("perimeter_ingress"),
            "ScannerArray" => Progress.Has("fuel_conduits_secured"),
            "FlakDeck" => Progress.Has("scanner_array_cleared"),
            "AeroCenturionArena" => Progress.Has("hangar_overlook_breach"),
            "VtolLaunchPad" => Progress.Has("aero_guardian_phase:3"),
            _ => false
        });
    }
}
