#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class LuandaPowerStationMission : BeaconOperationMission
    {
        protected override string OperationId => "op_luanda";
        protected override RectInt WorldBounds => new(0, -1300, 6100, 2120);
        protected override Vector2 StartPosition => new(220f, 320f);
        protected override Vector2 BeaconPosition => new(5050f, 480f);
        protected override Vector2 ExitPosition => new(5800f, 480f);
        protected override string ApproachObjective => "Cross the container stacks";
        protected override string BeaconObjective => "Destroy the station's control beacon";
        protected override float BeaconZoneX => 4100f;
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE POWER STATION";
        protected override string IntroLine() => "AXIOM-7: Luanda's lights are going to the occupation's port. Shut down the station's control beacon.";

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 360f, 2200f);
            Ground(2340f, 520f, 3680f);
            AddOperationGate(5420f, 520f);
            AddPlatform(6020f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
