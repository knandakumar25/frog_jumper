#nullable enable
using System;
using System.Linq;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Vector map drawn from playable world geography onto a <see cref="GodotCanvasItem"/>.
    /// Supports minimap and full-screen map modes, zoom, layer switching, and waypoints.
    /// </summary>
    public sealed class WorldMap : MonoBehaviour
    {
        public NeoKyotoWorld? World { get; set; }
        public bool Mini { get; set; }
        public int Layer { get; set; }
        public double Zoom { get; private set; } = 1.0;
        public WorldPoint Center { get; private set; } = new(64000, 64000);
        public Vector2 Size { get; set; } = new(240f, 240f);

        private WorldDefinition City => World?.Definition ?? WorldCatalog.Definition;
        private WorldPoint Middle => new(City.Size / 2.0, City.Size / 2.0);
        private double MapScale => Mini ? 0.25 : Math.Min(Size.x, Size.y) / (Layer == 0 ? City.Size : 2400.0) * Zoom;

        private GodotCanvasItem? _canvasItem;

        private void Awake()
        {
            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawMap;
            _canvasItem.QueueRedraw();
        }

        public void FocusPoint(WorldPoint p)
        {
            bool changed = Layer != p.Layer;
            Layer = p.Layer;
            if (changed) Zoom = 1.0;
            Center = Zoom <= 1.0 ? (Layer == 0 ? Middle : City.Elevators[Layer - 1] with { Layer = Layer }) : p;
            QueueRedraw();
        }

        public void ChangeZoom(double factor)
        {
            Zoom = Math.Clamp(Zoom * factor, 0.75, 128.0);
            QueueRedraw();
        }

        public void SelectLayer(int layer)
        {
            Layer = layer;
            Zoom = 1.0;
            Center = layer == 0 ? Middle : City.Elevators[layer - 1] with { Layer = layer };
            QueueRedraw();
        }

        public void ResetView()
        {
            Layer = 0;
            Zoom = 1.0;
            Center = Middle;
            QueueRedraw();
        }

        public void SetCrosshairWaypoint()
        {
            World?.SetWaypoint(Logical(Size * 0.5f));
        }

        public void QueueRedraw() => _canvasItem?.QueueRedraw();

        private Vector2 MapPoint(WorldPoint p) =>
            Size * 0.5f + new Vector2((float)((p.X - Center.X) * MapScale), (float)((p.Y - Center.Y) * MapScale));

        private WorldPoint Logical(Vector2 p) =>
            new(Center.X + (p.x - Size.x * 0.5f) / MapScale, Center.Y + (p.y - Size.y * 0.5f) / MapScale, Layer);

        private void Update()
        {
            if (World == null || !gameObject.activeInHierarchy) return;
            if (Mini)
            {
                Center = World.PositionMetres;
                Layer = Center.Layer;
                QueueRedraw();
            }
        }

        public void DrawToCanvas(GodotCanvas canvas) => DrawMap(canvas);

        private void DrawMap(GodotCanvas canvas)
        {
            if (World == null) return;
            canvas.DrawRect(0f, 0f, Size.x, Size.y, Hex("0b1523"));

            if (Layer == 0)
            {
                foreach (var region in City.Regions)
                {
                    var p = new WorldPoint(region.Id % City.RegionColumns * City.RegionSize, region.Id / City.RegionColumns * City.RegionSize);
                    Vector2 at = MapPoint(p);
                    float side = (float)(City.RegionSize * MapScale);
                    CanvasColor col = region.Biome is "highland" or "forest" or "solar" or "wetland"
                        ? Hex("1c403b")
                        : region.Biome == "mountain" ? Hex("354151") : Hex("213349");
                    canvas.DrawRect(at.x, at.y, side, side, col);
                    canvas.DrawRectOutline(at.x, at.y, side, side, Hex("53717b"), 1f);
                }

                for (int i = 0; i < City.Size / WorldDefinition.ArterialSpacing; i++)
                {
                    double at = WorldDefinition.ArterialOffset + i * WorldDefinition.ArterialSpacing;
                    Vector2 vx0 = MapPoint(new WorldPoint(at, 0));
                    Vector2 vx1 = MapPoint(new WorldPoint(at, City.Size));
                    canvas.DrawLine(vx0.x, vx0.y, vx1.x, vx1.y, Hex("426678"), Mini ? 2f : 1f);
                    Vector2 hy0 = MapPoint(new WorldPoint(0, at));
                    Vector2 hy1 = MapPoint(new WorldPoint(City.Size, at));
                    canvas.DrawLine(hy0.x, hy0.y, hy1.x, hy1.y, Hex("426678"), Mini ? 2f : 1f);
                }

                for (int i = 1; i < City.River.Count; i++)
                {
                    Vector2 a = MapPoint(City.River[i - 1]);
                    Vector2 b = MapPoint(City.River[i]);
                    canvas.DrawLine(a.x, a.y, b.x, b.y, Hex("24657c"), Math.Max(2f, (float)(City.RiverHalfWidth * 2 * MapScale)));
                }

                foreach (var edge in City.SeaEdges)
                {
                    float depth = (float)(edge.Depth * MapScale);
                    float full = (float)(City.Size * MapScale);
                    var start = edge.Side switch
                    {
                        SeaSide.South => new WorldPoint(0, City.Size - edge.Depth),
                        SeaSide.East => new WorldPoint(City.Size - edge.Depth, 0),
                        _ => new WorldPoint(0, 0)
                    };
                    Vector2 pos = MapPoint(start);
                    bool horiz = edge.Side is SeaSide.North or SeaSide.South;
                    canvas.DrawRect(pos.x, pos.y, horiz ? full : depth, horiz ? depth : full, Hex("24657c"));
                }

                if (City.CoastStartX is double coast)
                {
                    Vector2 pos = MapPoint(new WorldPoint(coast, 0));
                    canvas.DrawRect(pos.x, pos.y, (float)((City.Size - coast) * MapScale), (float)(City.Size * MapScale), Hex("24657c"));
                }

                if (City.RailY is double rail)
                {
                    Vector2 a = MapPoint(new WorldPoint(4000, rail));
                    Vector2 b = MapPoint(new WorldPoint(City.Size - 4000, rail));
                    canvas.DrawLine(a.x, a.y, b.x, b.y, Hex("b99060"), 2f);
                }
            }
            else
            {
                var elevator = City.Elevators[Layer - 1];
                Vector2 topLeft = MapPoint(elevator with { X = elevator.X - 1024, Y = elevator.Y - 1024 });
                float box = (float)(2048 * MapScale);
                canvas.DrawRect(topLeft.x, topLeft.y, box, box, Hex("253349"));
                Marker(canvas, elevator, Hex("8edc9b"), 6f);
            }

            Marker(canvas, City.Skyport, Hex("9ad0ff"), 5f);
            foreach (var entrance in City.Entrances.Where(e => e.Position.Layer == Layer))
            {
                CanvasColor col = entrance.Mission <= World.Progress ? Hex("f3b672") : Hex("6b7482");
                Marker(canvas, entrance.Position, col, 6f);
            }

            if (World.State.Waypoint is WorldPoint waypoint && waypoint.Layer == Layer)
            {
                Vector2 wp = MapPoint(waypoint);
                CanvasColor gold = Hex("ffd700");
                canvas.DrawLine(wp.x - 7f, wp.y, wp.x + 7f, wp.y, gold, 2f);
                canvas.DrawLine(wp.x, wp.y - 7f, wp.x, wp.y + 7f, gold, 2f);
            }

            if (World.PositionMetres.Layer == Layer)
                Marker(canvas, World.PositionMetres, new CanvasColor(255, 255, 255), 5f);

            canvas.DrawRectOutline(1f, 1f, Size.x - 2f, Size.y - 2f, Hex("458995"), 2f);
        }

        private void Marker(GodotCanvas canvas, WorldPoint p, CanvasColor color, float radius)
        {
            Vector2 at = MapPoint(p);
            if (at.x >= 0f && at.y >= 0f && at.x <= Size.x && at.y <= Size.y)
                canvas.DrawCircle(at.x, at.y, radius, color);
        }

        private static CanvasColor Hex(string hex)
        {
            byte r = Convert.ToByte(hex.Substring(0, 2), 16);
            byte g = Convert.ToByte(hex.Substring(2, 2), 16);
            byte b = Convert.ToByte(hex.Substring(4, 2), 16);
            return new CanvasColor(r, g, b, 255);
        }
    }
}
