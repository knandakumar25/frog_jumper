using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_campaign_art.tscn</c> (Phase 5): the ported <see cref="CampaignArtwork"/>
    /// draws the judgment_day stage, the squad with the judgment_day_intro cues at 15 s (SURYA speaking), three
    /// civilians, the drone, a tinted boss plate and the commander, and attaches the boss armour to a "Boss" node.
    /// <see cref="CampaignArtwork.Focus"/> is logged on tick 0 as "query" events, rounded to 0.001 as the Godot side
    /// does.
    /// </summary>
    public sealed class CampaignArtParityScene : IParityScene
    {
        private const string Family = "judgment_day";
        private const string Art = "res://assets/cutscenes/judgment_day_intro/";
        private static readonly float[] FocusTimes = { 0.5f, 5.0f, 10.35f, 10.6f, 11.0f, 25.0f, 60.4f, 61.5f, 85.0f, 95.0f };
        private readonly List<ParityEvent> _events = new();

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the drawing root, the camera at the origin and the boss node with its armour.</summary>
        public CampaignArtParityScene()
        {
            CampaignArtwork.ClearCache();
            Root = new GameObject("P5CampaignArt");
            var item = Root.AddComponent<GodotCanvasItem>();
            item.Draw = DrawAll;
            item.SortingOrder = 0;

            var cam = new GameObject("Camera");
            cam.transform.SetParent(Root.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = cam.AddComponent<Camera>();
            var camNode = cam.AddComponent<ParityNode2D>();
            camNode.TypeName = "Camera2D";
            camNode.ParityPath = "Camera";
            camNode.Extra = n =>
            {
                n.Extra["cam"] = true;
                n.Extra["zoom"] = Vector2.one;
                n.Extra["center"] = n.Pos;
            };

            var boss = new GameObject("Boss");
            boss.transform.SetParent(Root.transform, false);
            boss.transform.localPosition = GodotSpace.ToUnity(new Vector2(240, -240));
            CampaignArtwork.AttachBoss(boss.transform, Family);
        }

        /// <summary>Logs the focus queries once, on tick 0.</summary>
        public void Tick(int tick)
        {
            if (tick != 0) return;
            foreach (float t in FocusTimes)
            {
                Vector2 p = CampaignArtwork.Focus(Art, t, new Vector2(900, 500));
                var e = new ParityEvent { Type = "query" };
                // Godot names them with str(float): a whole number keeps ".0".
                e.Fields["name"] = "focus_" + (t == Mathf.Floor(t) ? t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : t.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                e.Fields["x"] = (float)(System.Math.Floor(p.x / 0.001 + 0.5) * 0.001);
                e.Fields["y"] = (float)(System.Math.Floor(p.y / 0.001 + 0.5) * 0.001);
                _events.Add(e);
            }
        }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var list = _events.ToArray();
            _events.Clear();
            return list;
        }

        /// <summary>The same calls, in the same order, as <c>_draw</c> in <c>p5_campaign_art.gd</c>.</summary>
        private static void DrawAll(GodotCanvas c)
        {
            c.SetTransform(-960, -540, 0, 1, 1);
            CampaignArtwork.DrawEnvironment(c, Family, 1.0f);
            CampaignArtwork.DrawSquad(c, Art, 15.0f);
            CampaignArtwork.DrawCivilian(c, new Vector2(200, 1000), 150, 0);
            CampaignArtwork.DrawCivilian(c, new Vector2(300, 1000), 150, 1);
            CampaignArtwork.DrawCivilian(c, new Vector2(400, 1000), 150, 2);
            CampaignArtwork.DrawDrone(c, new Vector2(1600, 200), 240);
            CampaignArtwork.DrawBoss(c, Family, new Rect(1500, 700, 300, 300),
                CanvasColor.FromFloat(0.55f, 0.55f, 0.6f));   // the aftermath stages' tint
            CampaignArtwork.DrawCommander(c, new Vector2(150, 400));
        }
    }
}
