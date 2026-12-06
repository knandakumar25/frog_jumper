#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class MumbaiViaductGridMission : BeaconOperationMission
    {
        protected override string OperationId => "op_mumbai";
        protected override RectInt WorldBounds => new(0, -1300, 6100, 2120);
        protected override Vector2 StartPosition => new(220f, 200f);
        protected override Vector2 BeaconPosition => new(5000f, 240f);
        protected override Vector2 ExitPosition => new(5750f, 240f);
        protected override string ApproachObjective => "Cross the broken viaducts";
        protected override string BeaconObjective => "Destroy the grid beacon";
        protected override float BeaconZoneX => 3900f;
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE VIADUCT GRID";
        protected override string IntroLine() => "AXIOM-7: The occupation is draining Mumbai's solar grid through the viaducts. Break the beacon.";

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 240f, 2000f);
            Ground(2160f, 280f, 3820f);
            AddOperationGate(5380f, 280f);
            AddPlatform(5980f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
