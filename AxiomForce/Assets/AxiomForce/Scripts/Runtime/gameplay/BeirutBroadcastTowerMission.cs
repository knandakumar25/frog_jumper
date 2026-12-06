#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class BeirutBroadcastTowerMission : BeaconOperationMission
    {
        protected override string OperationId => "op_beirut";
        protected override RectInt WorldBounds => new(0, -1300, 5400, 2120);
        protected override Vector2 StartPosition => new(220f, 320f);
        protected override Vector2 BeaconPosition => new(4300f, -360f);
        protected override Vector2 ExitPosition => new(5050f, -360f);
        protected override string ApproachObjective => "Climb the broadcast tower";
        protected override string BeaconObjective => "Destroy the jamming beacon";
        protected override float BeaconZoneX => 3100f;
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE BROADCAST TOWER";
        protected override string IntroLine() => "AXIOM-7: This tower is jamming every free station in the city. Take out its beacon and we get the airwaves back.";

        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 360f, 1600f);
            AddPlatform(1520f, 220f, 700f, 40f);
            AddPlatform(2140f, 80f, 700f, 40f);
            AddPlatform(2760f, -120f, 800f, 40f);
            AddPlatform(3480f, -320f, 1840f, 40f);
            AddOperationGate(4680f, -320f);
            AddPlatform(5320f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
