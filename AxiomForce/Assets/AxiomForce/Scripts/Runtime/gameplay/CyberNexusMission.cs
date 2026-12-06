#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 10: The Cyber-Nexus with NEXUS-OVERSEER.</summary>
    public sealed class CyberNexusMission : StandardLaterMission<NexusProgress, NexusOverseerBoss2D>
    {
        protected override int MissionNumber => 10;
        protected override RectInt WorldBounds => new RectInt(0, -1600, 28000, 2400);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.12f, 0.28f, 0.45f);
        public override string MusicPath => "res://assets/cutscenes/cyber_nexus_intro/atmosphere.ogg";
        protected override string TitleCardTitle(string narrativeTitle) => "THE CYBER-NEXUS";
        protected override string IntroLine() => "SECTOR 10 // THE CYBER-NEXUS // CITADEL SPIRE CORE";
        protected override string CompletionLine => "CYBER-NEXUS MAIN CORE NEUTRALIZED // APEX BASTION ASCENT UNLOCKED";

        protected override string BossName => "NexusOverseer";
        protected override Vector2 BossSpawnPosition => new Vector2(22800f, 450f);
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "nexus_overseer_phase";
        protected override string[] BossFormations => new[] { "core1", "core2", "core3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("NexusAirlock", new Vector2(500f, 600f)), ("CoolingVaults", new Vector2(5500f, 600f)),
            ("OpticalConduits", new Vector2(11500f, 600f)), ("CipherSubstation", new Vector2(17000f, 600f)),
            ("NexusOverseerArena", new Vector2(21000f, 600f)), ("BastionLift", new Vector2(25800f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19800f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1600f, 100f, 2400f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 28000f, 900f, PalaceSurface.Concrete, false, "NexusFoundation");
            AddPlatform(28000f, -1600f, 100f, 2400f, PalaceSurface.Wall);

            AddObjectiveGate("CoolingVaultGate", GateKind.FireVent, new Vector2(4500f, 600f), "cryo_coolant_doused");
            AddObjectiveGate("ServerBracketGate", GateKind.RubbleWall, new Vector2(8500f, 600f), "server_bracket_shattered");
            AddObjectiveGate("BiometricVentGate", GateKind.HeatVent, new Vector2(14500f, 600f), "biometric_firewall_absorbed");
            AddObjectiveGate("CipherLockGate", GateKind.SonicLock, new Vector2(17800f, 600f), "cipher_resonance_bypassed");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the Godot mission's positions (Godot builds these in BuildObjectives).
            AddCoolantVent("CryoVent1", new Vector2(6500f, 600f), 0.0f);
            AddCoolantVent("CryoVent2", new Vector2(7800f, 600f), 1.6f);
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            TrackPhaseBoundary(laser, "laser_firewall_phased");

            var termGo = new GameObject("NexusCoreTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(26200f, 600f));

            var exitGo = new GameObject("BastionLiftExit");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(27300f, 600f));
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("airlock1", new Rect(1000f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("airlock2", new Rect(2600f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            AddEncounter("vault1", new Rect(5800f, 200f, 1200f, 500f), new[] { (new Vector2(6400f, 554f), true), (new Vector2(6700f, 554f), false) });
            AddEncounter("vault2", new Rect(7400f, 200f, 1200f, 500f), new[] { (new Vector2(8000f, 554f), true), (new Vector2(8300f, 554f), true) });
            AddEncounter("optical1", new Rect(11200f, 200f, 1200f, 500f), new[] { (new Vector2(11800f, 554f), false), (new Vector2(12100f, 554f), true) });
            AddEncounter("optical2", new Rect(13600f, 200f, 1200f, 500f), new[] { (new Vector2(14200f, 554f), true), (new Vector2(14500f, 554f), true) });
            AddEncounter("cipher1", new Rect(16800f, 200f, 1200f, 500f), new[] { (new Vector2(17400f, 554f), true), (new Vector2(17700f, 554f), false) });
            AddEncounter("cipher2", new Rect(18600f, 200f, 1200f, 500f), new[] { (new Vector2(19200f, 554f), true), (new Vector2(19500f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "NexusAirlock" => true,
            "CoolingVaults" => Progress.Has("airlock_breached"),
            "OpticalConduits" => Progress.Has("cooling_vaults_secured"),
            "CipherSubstation" => Progress.Has("optical_conduits_secured"),
            "NexusOverseerArena" => Progress.Has("neural_substation_breached"),
            "BastionLift" => Progress.Has("nexus_overseer_phase:3"),
            _ => false
        });
    }
}
