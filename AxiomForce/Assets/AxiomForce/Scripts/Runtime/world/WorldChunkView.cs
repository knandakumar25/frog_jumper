#nullable enable
using System;
using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Streamed chunk presentation: local terrain cells, foot-based solid props, and fading roofs.
    /// </summary>
    public sealed class WorldChunkView : MonoBehaviour
    {
        private WorldChunkData? _data;
        private readonly List<SpriteRenderer> _roofs = new();
        private CanvasColor _ground;
        private CanvasColor _route;
        private WorldDefinition _world = WorldCatalog.Definition;
        private GodotCanvasItem? _canvasItem;

        public void Initialize(WorldChunkData data, WorldDefinition world)
        {
            _data = data;
            _world = world;
            var region = world.Region(new WorldPoint(data.Address.X * 128, data.Address.Y * 128));
            _ground = data.Address.Layer > 0
                ? Hex("171d2b")
                : region.Biome switch
                {
                    "desert" => Hex("4f4331"),
                    "forest" => Hex("18392f"),
                    "highland" => Hex("34443b"),
                    "mountain" => Hex("3e4654"),
                    "wetland" => Hex("254c45"),
                    "coast" => Hex("3e585b"),
                    "solar" => Hex("41463d"),
                    "palace" => Hex("273a42"),
                    "foundry" or "rail" => Hex("3c3038"),
                    _ => Hex("202d3c")
                };
            _route = world.Urban(new WorldPoint(data.Address.X * 128, data.Address.Y * 128, data.Address.Layer))
                ? Hex("465867")
                : Hex("657266");

            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.SortingOrder = -10;
            _canvasItem.Draw = DrawChunk;

            var propsGo = new GameObject("Props");
            propsGo.transform.SetParent(transform, false);

            foreach (var prop in data.Props)
            {
                Vector2 at = ExplorationPlayer.Project(prop.X, prop.Y);
                var propGo = new GameObject($"Prop_{prop.Kind}");
                propGo.transform.SetParent(propsGo.transform, false);
                var body = propGo.AddComponent<GodotStaticBody2D>();
                body.Body.CollisionLayer = 1u;
                body.Body.CollisionMask = 2u;
                body.Position = at;
                if (prop.Solid)
                {
                    var col = propGo.AddComponent<GodotCollisionShape2D>();
                    col.Kind = GodotShapeKind.Rectangle;
                    col.Size = ExplorationPlayer.Project(prop.Width, prop.Depth);
                    body.RebuildShapes();
                }

                string path = $"{world.ArtFolder}module_{prop.Kind}.png";
                var tex = OptionalArt.Texture(path);
                if (tex != null)
                {
                    var roofGo = new GameObject("Roof");
                    roofGo.transform.SetParent(propGo.transform, false);
                    var sprite = roofGo.AddComponent<SpriteRenderer>();
                    sprite.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    _roofs.Add(sprite);
                }
            }

            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    if (data.Terrain[y * 16 + x] < 2) continue;
                    var waterGo = new GameObject($"Water_{x}_{y}");
                    waterGo.transform.SetParent(transform, false);
                    var body = waterGo.AddComponent<GodotStaticBody2D>();
                    body.Body.CollisionLayer = 1u;
                    body.Body.CollisionMask = 2u;
                    body.Position = ExplorationPlayer.Project(x * 8 + 4, y * 8 + 4);
                    var col = waterGo.AddComponent<GodotCollisionShape2D>();
                    col.Kind = GodotShapeKind.Rectangle;
                    col.Size = ExplorationPlayer.Project(8, 8);
                    body.RebuildShapes();
                }
            }

            _canvasItem.QueueRedraw();
        }

        private void DrawChunk(GodotCanvas canvas)
        {
            if (_data == null) return;
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    byte cell = _data.Terrain[y * 16 + x];
                    Vector2 pos = ExplorationPlayer.Project(x * 8, y * 8);
                    Vector2 size = ExplorationPlayer.Project(8, 8);
                    CanvasColor col = cell switch
                    {
                        1 => _route,
                        2 => Hex("17384e"),
                        3 => Hex("0b1320"),
                        _ => _ground
                    };
                    canvas.DrawRect(pos.x, pos.y, size.x, size.y, col);
                    if (cell == 1)
                        canvas.DrawLine(pos.x, pos.y, pos.x + size.x, pos.y, CanvasColor.FromFloat(0.4f, 0.7f, 0.75f, 0.2f), 1f);
                    else if (cell == 0 && WorldGeneration.Hash(_data.Address.X * 16 + x, _data.Address.Y * 16 + y, 0) % 3 == 0)
                        canvas.DrawLine(pos.x + 12f, pos.y + 13f, pos.x + 17f, pos.y + 13f, CanvasColor.FromFloat(0.5f, 0.65f, 0.65f, 0.12f), 1f);
                }
            }

            double railY = (_world.RailY ?? double.NegativeInfinity) - _data.Address.Y * 128;
            if (_data.Address.Layer == 0 && railY >= 0 && railY < 128)
            {
                CanvasColor sleeper = Hex("866d52");
                CanvasColor rail = Hex("b0b8bd");
                for (int x = 0; x < 128; x += 4)
                {
                    Vector2 a = ExplorationPlayer.Project(x, railY - 2);
                    Vector2 b = ExplorationPlayer.Project(x, railY + 2);
                    canvas.DrawLine(a.x, a.y, b.x, b.y, sleeper, 3f);
                }
                foreach (double offset in new[] { -1.2, 1.2 })
                {
                    Vector2 a = ExplorationPlayer.Project(0, railY + offset);
                    Vector2 b = ExplorationPlayer.Project(128, railY + offset);
                    canvas.DrawLine(a.x, a.y, b.x, b.y, rail, 2f);
                }
            }
        }

        public void UpdateRoofs(Vector2 playerGodotPos)
        {
            foreach (var roof in _roofs)
            {
                if (roof == null) continue;
                Vector2 roofGodot = new Vector2(roof.transform.position.x * 100f, -roof.transform.position.y * 100f);
                Vector2 rel = playerGodotPos - roofGodot;
                float target = Math.Abs(rel.x) < 130f && rel.y < 40f && rel.y > -170f ? 0.3f : 1f;
                Color c = roof.color;
                c.a = Mathf.Lerp(c.a, target, 0.18f);
                roof.color = c;
            }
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
