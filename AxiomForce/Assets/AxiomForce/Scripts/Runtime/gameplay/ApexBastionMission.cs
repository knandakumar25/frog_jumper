#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 11: The Apex Bastion with BASTION-PRAETOR.</summary>
    public sealed class ApexBastionMission : StandardLaterMission<ApexBastionProgress, BastionPraetorBoss2D>
    {
        protected override int MissionNumber => 11;
        protected override RectInt WorldBounds => new RectInt(0, -1600, 28500, 2400);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.18f, 0.22f, 0.32f);
        public override string MusicPath => "res://assets/cutscenes/apex_bastion_intro/atmosphere.ogg";
        protected override string TitleCardTitle(string narrativeTitle) => "THE APEX BASTION";
        protected override string IntroLine() => "SECTOR 11 // THE APEX BASTION // STRATOSPHERIC SUMMIT 4,000M";
        protected override string CompletionLine => "APEX BASTION DEFENSES SHATTERED // CITADEL THRONE ROOM BREACHED";

        protected override string BossName => "BastionPraetor";
        protected override Vector2 BossSpawnPosition => new Vector2(23000f, 450f);
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "bastion_praetor_phase";
        protected override string[] BossFormations => new[] { "arena1", "arena2", "arena3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("BastionStaging", new Vector2(500f, 600f)), ("FlakBattery", new Vector2(5500f, 600f)),
            ("LowerRedoubt", new Vector2(11500f, 600f)), ("ElevatorShaft", new Vector2(17000f, 600f)),
            ("BastionPraetorArena", new Vector2(21000f, 600f)), ("ThroneThreshold", new Vector2(26200f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19800f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1600f, 100f, 2400f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 28500f, 900f, PalaceSurface.Concrete, false, "BastionFoundation");
            AddPlatform(28500f, -1600f, 100f, 2400f, PalaceSurface.Wall);

            AddObjectiveGate("FlakCoolantGate", GateKind.FireVent, new Vector2(4500f, 600f), "flak_coolant_doused");
            AddObjectiveGate("TitanClampGate", GateKind.RubbleWall, new Vector2(8500f, 600f), "titan_clamp_shattered");
            AddObjectiveGate("ThermalVentGate", GateKind.HeatVent, new Vector2(14500f, 600f), "thermal_vent_absorbed");
            AddObjectiveGate("AcousticLockGate", GateKind.SonicLock, new Vector2(17800f, 600f), "acoustic_lock_resonated");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the Godot mission's positions (Godot builds these in BuildObjectives).
            AddCoolantVent("FlakCoolantVent1", new Vector2(6600f, 600f), 0.0f);
            AddCoolantVent("FlakCoolantVent2", new Vector2(7900f, 600f), 1.5f);
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            TrackPhaseBoundary(laser, "laser_curtain_phased");

            var termGo = new GameObject("BastionGateTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(26500f, 600f));

            var exitGo = new GameObject("ThroneRoomAscentTrigger");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(27800f, 600f));
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("staging1", new Rect(1000f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("staging2", new Rect(2600f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            AddEncounter("flak1", new Rect(5800f, 200f, 1200f, 500f), new[] { (new Vector2(6400f, 554f), true), (new Vector2(6700f, 554f), false) });
            AddEncounter("flak2", new Rect(7400f, 200f, 1200f, 500f), new[] { (new Vector2(8000f, 554f), true), (new Vector2(8300f, 554f), true) });
            AddEncounter("redoubt1", new Rect(11200f, 200f, 1200f, 500f), new[] { (new Vector2(11800f, 554f), false), (new Vector2(12100f, 554f), true) });
            AddEncounter("redoubt2", new Rect(13600f, 200f, 1200f, 500f), new[] { (new Vector2(14200f, 554f), true), (new Vector2(14500f, 554f), true) });
            AddEncounter("shaft1", new Rect(16800f, 200f, 1200f, 500f), new[] { (new Vector2(17400f, 554f), true), (new Vector2(17700f, 554f), false) });
            AddEncounter("shaft2", new Rect(18600f, 200f, 1200f, 500f), new[] { (new Vector2(19200f, 554f), true), (new Vector2(19500f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "BastionStaging" => true,
            "FlakBattery" => Progress.Has("staging_secured"),
            "LowerRedoubt" => Progress.Has("flak_battery_neutralized"),
            "ElevatorShaft" => Progress.Has("lower_redoubt_cleared"),
            "BastionPraetorArena" => Progress.Has("elevator_shaft_scaled"),
            "ThroneThreshold" => Progress.Has("bastion_praetor_phase:3"),
            _ => false
        });
    }
}
