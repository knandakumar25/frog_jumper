#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class DubaiSaltPlantMission : BeaconOperationMission
    {
        protected override string OperationId => "op_dubai";
        protected override RectInt WorldBounds => new(0, -1300, 6000, 2120);
        protected override Vector2 StartPosition => new(220f, 320f);
        protected override Vector2 BeaconPosition => new(4900f, -240f);
        protected override Vector2 ExitPosition => new(5650f, -240f);
        protected override string ApproachObjective => "Climb the desalination plant";
        protected override string BeaconObjective => "Destroy the plant's control beacon";
        protected override float BeaconZoneX => 3800f;
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE SALT PLANT";
        protected override string IntroLine() => "AXIOM-7: This plant is rationing the city's water. Get onto the roof and cut the control beacon.";

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 360f, 1800f);
            AddPlatform(1720f, 180f, 840f, 40f);
            AddPlatform(2480f, 20f, 900f, 40f);
            AddPlatform(3300f, -200f, 2640f, 40f);
            AddOperationGate(5280f, -200f);
            AddPlatform(5940f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
