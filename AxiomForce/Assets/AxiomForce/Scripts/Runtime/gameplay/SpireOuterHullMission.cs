#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 9: Spire Outer Hull with SPIRE-SENTINEL.</summary>
    public sealed class SpireOuterHullMission : StandardLaterMission<SpireProgress, SpireSentinelBoss2D>
    {
        protected override int MissionNumber => 9;
        protected override RectInt WorldBounds => new RectInt(0, -1600, 28000, 2400);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.2f, 0.4f, 0.55f);
        public override string MusicPath => "res://assets/cutscenes/spire_outer_hull_intro/atmosphere.ogg";
        protected override string TitleCardTitle(string narrativeTitle) => "SPIRE OUTER HULL";
        protected override string IntroLine() => "SECTOR 09 // SPIRE OUTER HULL // ELEVATION 2,500M";
        protected override string CompletionLine => "SPIRE OUTER HULL BREACHED // CYBER-NEXUS AIRLOCK UNLOCKED";

        protected override string BossName => "SpireSentinel";
        protected override Vector2 BossSpawnPosition => new Vector2(22800f, 450f);
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "spire_sentinel_phase";
        protected override string[] BossFormations => new[] { "summit1", "summit2", "summit3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("GantryIngress", new Vector2(500f, 600f)), ("CoolantShaft", new Vector2(5500f, 600f)),
            ("DroneRelay", new Vector2(11500f, 600f)), ("ThermalExhaust", new Vector2(17000f, 600f)),
            ("SpireSentinelArena", new Vector2(21000f, 600f)), ("NexusAirlock", new Vector2(25800f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19800f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1600f, 100f, 2400f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 28000f, 900f, PalaceSurface.Concrete, false, "HullFoundation");
            AddPlatform(28000f, -1600f, 100f, 2400f, PalaceSurface.Wall);

            AddObjectiveGate("CoolantShaftGate", GateKind.FireVent, new Vector2(4500f, 600f), "coolant_shaft_douse");
            AddObjectiveGate("HullBraceGate", GateKind.RubbleWall, new Vector2(8500f, 600f), "hull_brace_shatter");
            AddObjectiveGate("RelayLockGate", GateKind.SonicLock, new Vector2(14500f, 600f), "relay_resonance_disable");
            AddObjectiveGate("ExhaustHeatGate", GateKind.HeatVent, new Vector2(17800f, 600f), "exhaust_bulwark_breach");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the Godot mission's positions (Godot builds these in BuildObjectives).
            AddCoolantVent("CryoVent1", new Vector2(6500f, 600f), 0.0f);
            AddCoolantVent("CryoVent2", new Vector2(7800f, 600f), 1.6f);
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            TrackPhaseBoundary(laser, "laser_curtain_phase");

            var termGo = new GameObject("AirlockTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(26200f, 600f));

            var exitGo = new GameObject("NexusAirlockExit");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(27300f, 600f));
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("gantry1", new Rect(1000f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("gantry2", new Rect(2600f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            AddEncounter("shaft1", new Rect(5800f, 200f, 1200f, 500f), new[] { (new Vector2(6400f, 554f), true), (new Vector2(6700f, 554f), false) });
            AddEncounter("shaft2", new Rect(7400f, 200f, 1200f, 500f), new[] { (new Vector2(8000f, 554f), true), (new Vector2(8300f, 554f), true) });
            AddEncounter("relay1", new Rect(11200f, 200f, 1200f, 500f), new[] { (new Vector2(11800f, 554f), false), (new Vector2(12100f, 554f), true) });
            AddEncounter("relay2", new Rect(13600f, 200f, 1200f, 500f), new[] { (new Vector2(14200f, 554f), true), (new Vector2(14500f, 554f), true) });
            AddEncounter("exhaust1", new Rect(16800f, 200f, 1200f, 500f), new[] { (new Vector2(17400f, 554f), true), (new Vector2(17700f, 554f), false) });
            AddEncounter("exhaust2", new Rect(18600f, 200f, 1200f, 500f), new[] { (new Vector2(19200f, 554f), true), (new Vector2(19500f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "GantryIngress" => true,
            "CoolantShaft" => Progress.Has("gantry_ingress"),
            "DroneRelay" => Progress.Has("coolant_vault_secured"),
            "ThermalExhaust" => Progress.Has("drone_relay_cleared"),
            "SpireSentinelArena" => Progress.Has("exhaust_overlook_breach"),
            "NexusAirlock" => Progress.Has("spire_sentinel_phase:3"),
            _ => false
        });
    }
}
