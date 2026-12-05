#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 7: The Foundry Forge - Act II Finale with IGNIS-COLOSSUS.</summary>
    public sealed class FoundryForgeMission : StandardLaterMission<FoundryProgress, IgnisColossusBoss2D>
    {
        protected override int MissionNumber => 7;
        protected override RectInt WorldBounds => new RectInt(0, -1200, 26500, 2200);
        protected override Color PlatformTint => new Color(0.32f, 0.2f, 0.16f);
        public override string MusicPath => "res://assets/cutscenes/foundry_forge_intro/atmosphere.ogg";
        protected override string TitleCardTitle(string narrativeTitle) => WildfireText.Get("CYBER_FORGE_TITLE", "THE FOUNDRY FORGE");
        protected override string TitleCardObjective(string narrativeObjective) => WildfireText.Get("CYBER_FORGE_BRIEFING", "Overload cryo-coolant turbines. Breach induction conduits. Destroy IGNIS-COLOSSUS.");
        protected override string IntroLine() => WildfireText.Get("CYBER_FORGE_INTRO", "AXIOM-7: Volcanic rift zone. Geothermal turbines and IGNIS-COLOSSUS guard the sky-shield core.");
        protected override string CompletionLine => "THE FOUNDRY FORGE OVERLOADED // PLANETARY SKY-SHIELDS SHATTERED";

        protected override string BossName => "IgnisColossus";
        protected override Vector2 BossSpawnPosition => new Vector2(21800f, 510f);
        protected override float ArenaEntryX => 20500f;
        protected override string BossPhasePrefix => "boss_phase";
        protected override string[] BossFormations => new[] { "boss1", "boss2", "boss3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("RiftIngress", new Vector2(500f, 600f)), ("CoolantTurbines", new Vector2(5500f, 600f)),
            ("MagneticGantry", new Vector2(11000f, 600f)), ("CoreVaultOverlook", new Vector2(16500f, 600f)),
            ("IgnisColossusArena", new Vector2(20500f, 600f)), ("EvacuationGantry", new Vector2(24500f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19200f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1200f, 100f, 2200f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 26500f, 900f, PalaceSurface.Concrete, false, "ForgeFoundation");
            AddPlatform(26500f, -1200f, 100f, 2200f, PalaceSurface.Wall);

            AddObjectiveGate("CoolantVentGate", GateKind.FireVent, new Vector2(4500f, 600f), "coolant_douse");
            AddObjectiveGate("PressureValveBulkhead", GateKind.RubbleWall, new Vector2(8500f, 600f), "valve_shatter");
            AddObjectiveGate("SonicLockGate", GateKind.SonicLock, new Vector2(14500f, 600f), "resonance_disable");
            AddObjectiveGate("RadiationVentGate", GateKind.HeatVent, new Vector2(17800f, 600f), "radiation_bulwark");
        }

        protected override void BuildObjectives()
        {
            foreach (float x in new[] { 6400f, 7800f })
            {
                var go = new GameObject("Vent_" + x);
                go.transform.SetParent(Actors, false);
                var v = go.AddComponent<CoolantVent>();
                v.SetSpawnPosition(new Vector2(x, 600f));
            }
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            TrackPhaseBoundary(laser, "arc_phase");

            var termGo = new GameObject("CoreTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(24800f, 600f));

            var exitGo = new GameObject("ExtractionGantry");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(25900f, 600f));
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("ingress1", new Rect(1000f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("ingress2", new Rect(2600f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            AddEncounter("turbine1", new Rect(5800f, 200f, 1200f, 500f), new[] { (new Vector2(6400f, 554f), true), (new Vector2(6700f, 554f), false) });
            AddEncounter("turbine2", new Rect(7400f, 200f, 1200f, 500f), new[] { (new Vector2(8000f, 554f), true), (new Vector2(8300f, 554f), true) });
            AddEncounter("conduit1", new Rect(11200f, 200f, 1200f, 500f), new[] { (new Vector2(11800f, 554f), false), (new Vector2(12100f, 554f), true) });
            AddEncounter("conduit2", new Rect(13600f, 200f, 1200f, 500f), new[] { (new Vector2(14200f, 554f), true), (new Vector2(14500f, 554f), true) });
            AddEncounter("overlook1", new Rect(16800f, 200f, 1200f, 500f), new[] { (new Vector2(17400f, 554f), true), (new Vector2(17700f, 554f), false) });
            AddEncounter("overlook2", new Rect(18600f, 200f, 1200f, 500f), new[] { (new Vector2(19200f, 554f), true), (new Vector2(19500f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "RiftIngress" => true,
            "CoolantTurbines" => Progress.Has("ingress_breach"),
            "MagneticGantry" => Progress.Has("turbines_overloaded"),
            "CoreVaultOverlook" => Progress.Has("conduits_severed"),
            "IgnisColossusArena" => Progress.Has("core_overlook_breach"),
            "EvacuationGantry" => Progress.Has("boss_phase:3"),
            _ => false
        });
    }
}
