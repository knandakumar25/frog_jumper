#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class KyotoKamoLocksMission : CityOperationMission
    {
        private PalacePlatform? _sluiceGate;
        private PalaceObjective _beacon = null!, _exit = null!;

        public bool BeaconDestroyed { get; private set; }

        protected override string OperationId => "op_kyoto_kamo_locks";
        protected override RectInt WorldBounds => new(0, -1300, 5900, 2120);
        protected override Vector2 StartPosition => new(220f, 200f);
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE KAMO LOCKS";
        protected override string IntroLine() => "AXIOM-7: The occupation is holding the flood locks shut. Break their control beacon and the river runs free.";

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            AddPlatform(0f, 240f, 5800f, 1160f, PalaceSurface.Stone);
            _sluiceGate = AddPlatform(5200f, WorldBounds.y, 40f, 240f - WorldBounds.y, PalaceSurface.Gate, false, "SluiceGate");
            AddPlatform(5800f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }

        protected override void BuildObjectives()
        {
            var beaconGo = new GameObject("LocksBeacon");
            beaconGo.transform.SetParent(Actors, false);
            _beacon = beaconGo.AddComponent<PalaceObjective>();
            _beacon.Kind = "Beacon";
            _beacon.SetSpawnPosition(new Vector2(4650f, 200f));
            _beacon.Neutralized += () =>
            {
                if (BeaconDestroyed) return;
                BeaconDestroyed = true;
                if (_sluiceGate != null) _sluiceGate.gameObject.SetActive(false);
                CurrentObjective = "Reach the lock exit";
            };

            var exitGo = new GameObject("LocksExit");
            exitGo.transform.SetParent(Actors, false);
            _exit = exitGo.AddComponent<PalaceObjective>();
            _exit.Kind = "Exit";
            _exit.SetSpawnPosition(new Vector2(5520f, 200f));
            CurrentObjective = "Infiltrate the Kamo flood locks";
        }

        protected override void UpdateMission()
        {
            if (BeaconDestroyed && Player != null && Vector2.Distance(Player.GlobalPosition, _exit.Position) <= 64f)
                CompleteMission();
        }
    }
}
