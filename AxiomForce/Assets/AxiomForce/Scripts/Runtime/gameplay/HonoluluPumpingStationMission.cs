#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class HonoluluPumpingStationMission : BeaconOperationMission
    {
        protected override string OperationId => "op_honolulu";
        protected override RectInt WorldBounds => new(0, -1300, 5900, 2120);
        protected override Vector2 StartPosition => new(220f, 200f);
        protected override Vector2 BeaconPosition => new(4700f, 600f);
        protected override Vector2 ExitPosition => new(5500f, 600f);
        protected override string ApproachObjective => "Descend through the pump tiers";
        protected override string BeaconObjective => "Destroy the pump control beacon";
        protected override float BeaconZoneX => 3600f;
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE PUMPING STATION";
        protected override string IntroLine() => "AXIOM-7: They've locked the pumps, and the rains are coming. Get down to the control floor.";

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 240f, 1600f);
            Ground(1720f, 420f, 1400f);
            Ground(3240f, 640f, 2540f);
            AddOperationGate(5120f, 640f);
            AddPlatform(5780f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
