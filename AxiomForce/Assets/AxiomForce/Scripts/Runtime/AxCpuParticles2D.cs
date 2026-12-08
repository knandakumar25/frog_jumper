using AxiomForce.Compat;
using AxiomForce.Compat.Particles;
using AxiomForce.Compat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a <c>CPUParticles2D</c> node. The simulation is the Core port
    /// (<see cref="AxCpuParticleEmitter"/>); this component supplies the node's the original transform and visibility, runs
    /// the idle-frame step and draws the particles through a <see cref="AxCanvasItem"/>.
    /// </summary>
    /// <remarks>
    /// <para>Phase 5d. Like the physics nodes, the node keeps its exact the original pose (<see cref="Position"/>,
    /// <see cref="Rotation"/>, <see cref="Scale"/> in pixels and radians) and the Unity transform only shows it, because
    /// a round trip through Unity units rounds the position. The emitter reads the global transform from that pose and
    /// the parent's Unity transform.</para>
    /// <para>The original draws global-coordinate particles with an identity item transform, so the quads are drawn by a child
    /// object ("Draw") that is kept at the world origin with unit scale. In local mode the child sits on the node.</para>
    /// <para>Timing: the original steps particles in the idle frame (<c>NOTIFICATION_INTERNAL_PROCESS</c>). With
    /// <see cref="DriveFromUpdate"/> (the default) that is Unity's <c>Update</c> with <c>Time.deltaTime</c>; parity
    /// scenes turn it off and call <see cref="Process"/> once per recorded frame.</para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AxCpuParticles2D : MonoBehaviour, IAxParticleHost
    {
        private AxCpuParticleEmitter? _emitter;
        private AxCanvasItem? _item;
        private Vector2 _position;
        private float _rotation;
        private Vector2 _scale = Vector2.one;
        private bool _poseKnown;
        private Vector3 _writtenLocal;
        private double _processDelta = 1.0 / 60.0;
        private bool _inTree;

        /// <summary>Steps the particles in <c>Update</c> with <c>Time.deltaTime</c>. Parity scenes turn this off.</summary>
        public bool DriveFromUpdate = true;

        /// <summary><c>visible</c> on this node (the Unity active state stands for the parents').</summary>
        public bool Visible = true;

        /// <summary>The Core simulation, with the original's property names (amount, lifetime, one_shot and so on).</summary>
        public AxCpuParticleEmitter Emitter => _emitter ??= new AxCpuParticleEmitter(this);

        /// <summary>The canvas item the particles are drawn by (modulate, sorting order).</summary>
        public AxCanvasItem Item
        {
            get
            {
                if (_item == null)
                {
                    var go = new GameObject("Draw");
                    go.transform.SetParent(transform, false);
                    _item = go.AddComponent<AxCanvasItem>();
                    _item.Draw = c => Emitter.Draw(c, ToCanvasColor);
                }
                return _item;
            }
        }

        /// <summary><c>emitting</c>.</summary>
        public bool Emitting
        {
            get => Emitter.Emitting;
            set => Emitter.SetEmitting(value);
        }

        /// <summary><c>position</c> in pixels, relative to the parent (Y down).</summary>
        public Vector2 Position
        {
            get { SyncFromUnity(); return _position; }
            set { _position = value; _poseKnown = true; WriteUnity(); }
        }

        /// <summary><c>rotation</c> in radians (clockwise on screen).</summary>
        public float Rotation
        {
            get { SyncFromUnity(); return _rotation; }
            set { _rotation = value; _poseKnown = true; WriteUnity(); }
        }

        /// <summary>
        /// <c>scale</c>. With global coordinates it widens the spawn area and speeds up the initial velocity but
        /// does not change the particle size, because the original rewrites each particle's basis on every step.
        /// </summary>
        public Vector2 Scale
        {
            get { SyncFromUnity(); return _scale; }
            set { _scale = value; _poseKnown = true; WriteUnity(); }
        }

        /// <inheritdoc />
        public GTransform2D GlobalTransform
        {
            get
            {
                SyncFromUnity();
                float c = (float)System.Math.Cos(_rotation), s = (float)System.Math.Sin(_rotation);
                var local = new GTransform2D(new GVector2(c * _scale.x, s * _scale.x), new GVector2(-s * _scale.y, c * _scale.y),
                    new GVector2(_position.x, _position.y));
                return ParentTransform() * local;
            }
        }

        /// <inheritdoc />
        public bool IsVisibleInTree => _inTree && Visible && gameObject.activeInHierarchy;

        /// <inheritdoc />
        public double ProcessDeltaTime => _processDelta;

        private void OnEnable()
        {
            if (!_poseKnown) SyncFromUnity();
            _inTree = true;
            Emitter.EnterTree();
            Item.QueueRedraw();
        }

        private void OnDisable()
        {
            _inTree = false;
            Emitter.ExitTree();
            if (_item != null) _item.QueueRedraw();
        }

        private void Update()
        {
            if (!DriveFromUpdate) return;
            Process(Time.deltaTime);
            PrepareDraw();
        }

        /// <summary>
        /// One the original idle frame of <paramref name="delta"/> seconds: the internal-process step when the emitter wants it.
        /// Call <see cref="PrepareDraw"/> after the frame's game logic, before rendering.
        /// </summary>
        public void Process(double delta)
        {
            _processDelta = delta;
            Emitter.FlushQueuedRedraw();   // the enter-tree redraw, flushed before the idle step as in the original
            if (Emitter.ProcessingInternal) Emitter.UpdateInternal();
        }

        /// <summary>
        /// <c>NOTIFICATION_DRAW</c>: steps an emitter still at time zero, places the draw object and queues the
        /// redraw so the particles show this frame.
        /// </summary>
        public void PrepareDraw()
        {
            Emitter.BeforeDraw();
            Transform d = Item.transform;
            if (Emitter.LocalCoords)
            {
                d.localPosition = Vector3.zero;
                d.localRotation = Quaternion.identity;
                d.localScale = Vector3.one;
            }
            else
            {
                // Global coordinates: the quads are world pixels, so the draw object sits at the world origin, unscaled.
                d.SetPositionAndRotation(new Vector3(0f, 0f, transform.position.z), Quaternion.identity);
                Vector3 ls = transform.lossyScale;
                d.localScale = new Vector3(ls.x != 0 ? 1f / ls.x : 1f, ls.y != 0 ? 1f / ls.y : 1f, 1f);
            }
            Item.QueueRedraw();
        }

        /// <summary><c>restart</c>.</summary>
        public void Restart(bool keepSeed = false) => Emitter.Restart(keepSeed);

        /// <summary>
        /// Particle colour to the canvas vertex colour: rounded to half precision, as the original's renderer passes particle
        /// colours, and kept as a float (no 8-bit rounding before blending).
        /// </summary>
        private static CanvasColor ToCanvasColor(AxParticleColor c) =>
            CanvasColor.FromFloat(AxCpuParticleEmitter.HalfPrecision(c.R), AxCpuParticleEmitter.HalfPrecision(c.G),
                AxCpuParticleEmitter.HalfPrecision(c.B), AxCpuParticleEmitter.HalfPrecision(c.A));

        /// <summary>Reads the pose from the Unity transform when it was changed there (or never set here).</summary>
        private void SyncFromUnity()
        {
            if (_poseKnown && transform.localPosition == _writtenLocal) return;
            Vector3 lp = transform.localPosition;
            var g = PixelSpace.PointToPixels(lp.x, lp.y);
            _position = new Vector2(g.X, g.Y);
            _rotation = -transform.localEulerAngles.z * Mathf.Deg2Rad;
            Vector3 s = transform.localScale;
            _scale = new Vector2(s.x, s.y);
            _poseKnown = true;
            _writtenLocal = lp;
        }

        private void WriteUnity()
        {
            Vector3 u = PixelSpace.ToUnity(_position);
            transform.localPosition = new Vector3(u.x, u.y, transform.localPosition.z);
            transform.localRotation = Quaternion.Euler(0f, 0f, -_rotation * Mathf.Rad2Deg);
            transform.localScale = new Vector3(_scale.x, _scale.y, 1f);
            _writtenLocal = transform.localPosition;
        }

        /// <summary>The parent's global transform in game pixels (exactly the identity for a parent at the origin).</summary>
        private GTransform2D ParentTransform()
        {
            Transform? p = transform.parent;
            if (p == null || (p.position == Vector3.zero && p.rotation == Quaternion.identity && p.lossyScale == Vector3.one))
                return GTransform2D.Identity;
            Matrix4x4 m = p.localToWorldMatrix;
            // Unity units (Y up) to game pixels (Y down): flip Y on both sides of the basis, scale the origin.
            var x = new GVector2(m.m00, -m.m10);
            var y = new GVector2(-m.m01, m.m11);
            var o = PixelSpace.PointToPixels(m.m03, m.m13);
            return new GTransform2D(x, y, new GVector2(o.X, o.Y));
        }
    }
}
