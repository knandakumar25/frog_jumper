#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 12: Judgment Day - Campaign Finale with VOID-COMMANDER.</summary>
    public sealed class JudgmentDayMission : StandardLaterMission<JudgmentDayProgress, VoidCommanderBoss2D>
    {
        protected override int MissionNumber => 12;
        protected override RectInt WorldBounds => new RectInt(0, -1800, 28500, 2600);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.14f, 0.08f, 0.24f);
        public override string MusicPath => "res://assets/cutscenes/judgment_day_intro/atmosphere.ogg";
        protected override string TitleCardTitle(string narrativeTitle) => "JUDGMENT DAY";
        protected override string IntroLine() => "SECTOR 12 // JUDGMENT DAY // CITADEL THRONE ROOM";
        protected override string CompletionLine => "VOID-COMMANDER SHATTERED // AXIOM FORCE LIBERATION COMPLETE";

        protected override string BossName => "VoidCommander";
        protected override Vector2 BossSpawnPosition => new Vector2(23000f, 450f);
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "void_commander_phase";
        protected override string[] BossFormations => new[] { "boss1", "boss2", "boss3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("ThroneIngress", new Vector2(500f, 600f)), ("SiphonGrid", new Vector2(5500f, 600f)),
            ("BarrierCorridor", new Vector2(11500f, 600f)), ("CathedralVault", new Vector2(17000f, 600f)),
            ("VoidCommanderArena", new Vector2(21000f, 600f)), ("LiberationBeacon", new Vector2(26200f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19800f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1800f, 100f, 2600f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 28500f, 900f, PalaceSurface.Concrete, false, "ThroneFoundation");
            AddPlatform(28500f, -1800f, 100f, 2600f, PalaceSurface.Wall);

            AddObjectiveGate("SiphonCoolantGate", GateKind.FireVent, new Vector2(4500f, 600f), "siphon_coolant_doused");
            AddObjectiveGate("SiphonClampGate", GateKind.RubbleWall, new Vector2(8500f, 600f), "siphon_clamp_shattered");
            AddObjectiveGate("CosmicVentGate", GateKind.HeatVent, new Vector2(14500f, 600f), "cosmic_vent_absorbed");
            AddObjectiveGate("HarmonicLockGate", GateKind.SonicLock, new Vector2(17800f, 600f), "harmonic_lock_resonated");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the Godot mission's positions (Godot builds these in BuildObjectives).
            AddCoolantVent("SiphonCoolantVent1", new Vector2(6600f, 600f), 0.0f);
            AddCoolantVent("SiphonCoolantVent2", new Vector2(7900f, 600f), 1.5f);
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            TrackPhaseBoundary(laser, "laser_curtain_phased");

            var termGo = new GameObject("LiberationTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(26500f, 600f));

            var exitGo = new GameObject("CampaignCompleteExit");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(27800f, 600f));
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("ingress1", new Rect(1000f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("ingress2", new Rect(2600f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            AddEncounter("siphon1", new Rect(5800f, 200f, 1200f, 500f), new[] { (new Vector2(6400f, 554f), true), (new Vector2(6700f, 554f), false) });
            AddEncounter("siphon2", new Rect(7400f, 200f, 1200f, 500f), new[] { (new Vector2(8000f, 554f), true), (new Vector2(8300f, 554f), true) });
            AddEncounter("barrier1", new Rect(11200f, 200f, 1200f, 500f), new[] { (new Vector2(11800f, 554f), false), (new Vector2(12100f, 554f), true) });
            AddEncounter("barrier2", new Rect(13600f, 200f, 1200f, 500f), new[] { (new Vector2(14200f, 554f), true), (new Vector2(14500f, 554f), true) });
            AddEncounter("vault1", new Rect(16800f, 200f, 1200f, 500f), new[] { (new Vector2(17400f, 554f), true), (new Vector2(17700f, 554f), false) });
            AddEncounter("vault2", new Rect(18600f, 200f, 1200f, 500f), new[] { (new Vector2(19200f, 554f), true), (new Vector2(19500f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "ThroneIngress" => true,
            "SiphonGrid" => Progress.Has("ingress_secured"),
            "BarrierCorridor" => Progress.Has("siphon_grid_neutralized"),
            "CathedralVault" => Progress.Has("barrier_corridor_cleared"),
            "VoidCommanderArena" => Progress.Has("cathedral_vault_scaled"),
            "LiberationBeacon" => Progress.Has("void_commander_phase:3"),
            _ => false
        });
    }
}
