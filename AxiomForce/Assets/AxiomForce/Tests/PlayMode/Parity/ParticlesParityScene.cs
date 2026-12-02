using System.Collections.Generic;
using AxiomForce.GodotCompat.Particles;
using AxiomForce.GodotCompat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_particles.tscn</c> (Phase 5d): <see cref="GodotCpuParticles2D"/> emitters
    /// with the game's settings and the same fixed seeds, created in the same order and on the same ticks as
    /// <c>p5_particles.gd</c>. Each emitter is seeded as the Godot recorder seeds it (1157 + order of appearance, logged as a
    /// <c>particle_seed</c> event). Compared by screenshot (particles are not traced) and by those events.
    /// </summary>
    public sealed class ParticlesParityScene : IParityScene
    {
        private const double Delta = 1.0 / 60.0;
        private int _order;
        private int _tick = -1;            // the recorder's frame: -1 while the scene is being built
        private uint _particleCount;      // emitters seeded so far, as the recorder counts them
        private readonly List<ParityEvent> _events = new List<ParityEvent>();
        private readonly List<GodotCpuParticles2D> _emitters = new List<GodotCpuParticles2D>();
        private readonly GameObject _rig;
        private readonly GodotCpuParticles2D _thruster, _trail, _sparks;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static GVector2 G(float x, float y) => new GVector2(x, y);
        private static GodotParticleColor C(float r, float g, float b, float a = 1f) => new GodotParticleColor(r, g, b, a);

        /// <summary>Builds the camera, the backdrop and the emitters that exist from the start, in the Godot tree order.</summary>
        public ParticlesParityScene()
        {
            Root = new GameObject("P5Particles");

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

            var bgGo = new GameObject("Polygon2D");
            bgGo.transform.SetParent(Root.transform, false);
            var bg = bgGo.AddComponent<GodotPolygon2D>();
            bg.Polygon = new[] { V(-960, -540), V(960, -540), V(960, 540), V(-960, 540) };
            bg.Color = new Color32(20, 24, 40, 255);
            bg.SortingOrder = _order++;

            _rig = Node("Rig", V(0, -300), Root.transform);
            var petals = Emitter("Petals", V(0, -150), _rig.transform).Emitter;
            petals.Amount = 70;
            petals.Lifetime = 9.0;
            petals.PreProcessTime = 9.0;
            petals.EmissionShape = GodotEmissionShape.Rectangle;
            petals.EmissionRectExtents = G(900, 10);
            petals.Gravity = G(-45, 70);
            petals.SetParamMin(GodotParticleParam.InitialLinearVelocity, 10f);
            petals.SetParamMax(GodotParticleParam.InitialLinearVelocity, 40f);
            petals.Direction = G(-1, 1);
            petals.Spread = 30f;
            petals.Color = C(0.95f, 0.6f, 0.78f, 0.8f);
            petals.SetParamMin(GodotParticleParam.Scale, 1.8f);
            petals.SetParamMax(GodotParticleParam.Scale, 3.5f);

            _thruster = Emitter("Thruster", V(-500, 100), Root.transform);
            var th = _thruster.Emitter;
            th.Amount = 18;
            th.Lifetime = 0.35;
            th.Direction = G(0, 1);
            th.Spread = 35f;
            th.Gravity = G(0, 200);
            th.SetParamMin(GodotParticleParam.InitialLinearVelocity, 50f);
            th.SetParamMax(GodotParticleParam.InitialLinearVelocity, 120f);
            th.SetParamMin(GodotParticleParam.Scale, 2.5f);
            th.SetParamMax(GodotParticleParam.Scale, 4f);
            th.Color = C(0f, 0.94f, 1f, 0.9f);

            _trail = Emitter("Trail", V(-700, 300), Root.transform);
            var tr = _trail.Emitter;
            tr.Amount = 12;
            tr.Lifetime = 0.2;
            tr.EmissionShape = GodotEmissionShape.Sphere;
            tr.EmissionSphereRadius = 3f;
            tr.Direction = G(-1, 0);
            tr.Spread = 20f;
            tr.Gravity = G(0, 0);
            tr.SetParamMin(GodotParticleParam.InitialLinearVelocity, 40f);
            tr.SetParamMax(GodotParticleParam.InitialLinearVelocity, 80f);
            tr.SetParamMin(GodotParticleParam.Scale, 2f);
            tr.SetParamMax(GodotParticleParam.Scale, 3.5f);
            tr.Color = C(1f, 0.55f, 0.1f, 0.8f);

            var floor = Node("HazardFloor", V(300, 400), Root.transform);
            _sparks = Emitter("Sparks", V(100, 0), floor.transform);
            var sp = _sparks.Emitter;
            sp.Amount = 20;
            sp.Lifetime = 0.35;
            sp.EmissionShape = GodotEmissionShape.Rectangle;
            sp.EmissionRectExtents = G(100, 2);
            sp.Direction = G(0, -1);
            sp.Spread = 45f;
            sp.Gravity = G(0, 300);
            sp.SetParamMin(GodotParticleParam.InitialLinearVelocity, 60f);
            sp.SetParamMax(GodotParticleParam.InitialLinearVelocity, 140f);
            sp.SetParamMin(GodotParticleParam.Scale, 2f);
            sp.SetParamMax(GodotParticleParam.Scale, 3.5f);
            sp.SetParamCurve(GodotParticleParam.Scale, new GodotCurve().Add(0f, 1f).Add(1f, 0f));
            sp.Color = C(0f, 0.94f, 1f, 1f);

            DroneSparks(V(-200, -100), "DroneSparksA");

            // Godot has already run one idle step on these emitters when the recorder first looks (the frame of _ready).
            Idle();
        }

        /// <summary>A plain Node2D stand-in: a GameObject at a Godot position.</summary>
        private static GameObject Node(string name, Vector2 godotPos, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector2 u = GodotSpace.ToUnity(godotPos);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            return go;
        }

        /// <summary>
        /// The GDScript <c>_emitter</c>: a new emitter entered into the tree, then seeded as the recorder's
        /// <c>node_added</c> hook does (fixed seed 1157 + order, and a <c>particle_seed</c> event).
        /// </summary>
        private GodotCpuParticles2D Emitter(string name, Vector2 pos, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.SetActive(false);
            var p = go.AddComponent<GodotCpuParticles2D>();
            p.DriveFromUpdate = false;
            p.Position = pos;
            uint seed = 1157u + _particleCount++;
            p.Emitter.UseFixedSeed = true;
            p.Emitter.Seed = seed;
            var ev = new ParityEvent { Type = "particle_seed", Frame = _tick };
            ev.Fields["path"] = name;
            ev.Fields["seed"] = (int)seed;
            _events.Add(ev);
            p.Item.SortingOrder = _order++;
            go.SetActive(true);   // add_child: enters the tree
            _emitters.Add(p);
            return p;
        }

        /// <summary>CyberDrone2D hit sparks (node scale 1.8).</summary>
        private void DroneSparks(Vector2 pos, string name)
        {
            var node = Emitter(name, pos, Root.transform);
            var p = node.Emitter;
            p.Amount = 16;
            p.Lifetime = 0.3;
            p.OneShot = true;
            p.ExplosivenessRatio = 0.95f;
            p.Spread = 180f;
            p.SetParamMin(GodotParticleParam.InitialLinearVelocity, 80f);
            p.SetParamMax(GodotParticleParam.InitialLinearVelocity, 180f);
            p.Color = C(0f, 0.94f, 1f, 1f);
            p.Gravity = G(0, 120);
            node.Scale = V(1.8f, 1.8f);
        }

        /// <summary>One idle frame for every emitter, in tree order, then their draw preparation.</summary>
        private void Idle()
        {
            foreach (var e in _emitters) e.Process(Delta);
            foreach (var e in _emitters) e.PrepareDraw();
        }

        /// <summary>The GDScript <c>_physics_process</c> for tick <paramref name="t"/>, then the frame's idle step.</summary>
        public void Tick(int t)
        {
            _tick = t;
            Vector2 ru = GodotSpace.ToUnity(V(-2f * t, -300));
            _rig.transform.localPosition = new Vector3(ru.x, ru.y, 0f);
            _thruster.Position = V(-500 + 3 * t, (float)(100 + 40 * System.Math.Sin(t * 0.05)));
            _trail.Position = V(-700 + 6 * t, 300);
            if (t == 120) _sparks.Emitting = false;
            else if (t == 160) _sparks.Emitting = true;
            if (t == 40)
            {
                var node = Emitter("DroneExplosion", V(200, -150), Root.transform);
                var e = node.Emitter;
                e.Amount = 32;
                e.Lifetime = 0.5;
                e.OneShot = true;
                e.ExplosivenessRatio = 0.98f;
                e.Spread = 180f;
                e.SetParamMin(GodotParticleParam.InitialLinearVelocity, 120f);
                e.SetParamMax(GodotParticleParam.InitialLinearVelocity, 260f);
                e.Color = C(1f, 0.3f, 0.1f, 1f);
                e.Gravity = G(0, 150);
                node.Scale = V(2.5f, 2.5f);
            }
            else if (t == 90)
            {
                var node = Emitter("Slash", V(-300, 150), Root.transform);
                var s = node.Emitter;
                s.Amount = 14;
                s.Lifetime = 0.25;
                s.OneShot = true;
                s.ExplosivenessRatio = 0.92f;
                s.Spread = 45f;
                s.SetParamMin(GodotParticleParam.InitialLinearVelocity, 140f);
                s.SetParamMax(GodotParticleParam.InitialLinearVelocity, 280f);
                s.Color = C(0.9f, 0.2f, 1f, 1f);
                s.Gravity = G(0, 50);
                node.Scale = V(1.5f, 1.5f);
                s.Direction = G(1f, -0.15f);
            }
            else if (t == 150)
            {
                var node = Emitter("BossExplosion", V(600, 0), Root.transform);
                var b = node.Emitter;
                b.Amount = 28;
                b.Lifetime = 0.45;
                b.OneShot = true;
                b.ExplosivenessRatio = 0.95f;
                b.Spread = 180f;
                b.SetParamMin(GodotParticleParam.InitialLinearVelocity, 100f);
                b.SetParamMax(GodotParticleParam.InitialLinearVelocity, 220f);
                b.Color = C(1f, 0.3f, 0.1f, 1f);
                node.Scale = V(2.5f, 2.5f);
            }
            else if (t == 200)
            {
                DroneSparks(V(-200, 50), "DroneSparksB");
            }
            Idle();
        }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var r = _events.ToArray();
            _events.Clear();
            return r;
        }
    }
}
