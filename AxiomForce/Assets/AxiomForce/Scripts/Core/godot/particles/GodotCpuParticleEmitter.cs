using System;
using AxiomForce.GodotCompat.Physics;

namespace AxiomForce.GodotCompat.Particles
{
    /// <summary>Godot <c>CPUParticles2D.Parameter</c>: the min/max pairs a particle draws between.</summary>
    public enum GodotParticleParam
    {
        /// <summary><c>initial_velocity_min/max</c>.</summary>
        InitialLinearVelocity,
        /// <summary><c>angular_velocity_min/max</c> (degrees per second).</summary>
        AngularVelocity,
        /// <summary><c>orbit_velocity_min/max</c> (turns per second).</summary>
        OrbitVelocity,
        /// <summary><c>linear_accel_min/max</c>.</summary>
        LinearAccel,
        /// <summary><c>radial_accel_min/max</c>.</summary>
        RadialAccel,
        /// <summary><c>tangential_accel_min/max</c>.</summary>
        TangentialAccel,
        /// <summary><c>damping_min/max</c>.</summary>
        Damping,
        /// <summary><c>angle_min/max</c> (degrees).</summary>
        Angle,
        /// <summary><c>scale_amount_min/max</c>.</summary>
        Scale,
        /// <summary><c>hue_variation_min/max</c>.</summary>
        HueVariation,
        /// <summary><c>anim_speed_min/max</c>.</summary>
        AnimSpeed,
        /// <summary><c>anim_offset_min/max</c>.</summary>
        AnimOffset,
    }

    /// <summary>Godot <c>CPUParticles2D.EmissionShape</c>. Point lists are not ported (the game uses none).</summary>
    public enum GodotEmissionShape
    {
        /// <summary>All particles start at the emitter.</summary>
        Point = 0,
        /// <summary>Inside a circle of <c>emission_sphere_radius</c>.</summary>
        Sphere = 1,
        /// <summary>On the circle's edge (Godot's 2D "sphere surface").</summary>
        SphereSurface = 2,
        /// <summary>Inside a rectangle of half size <c>emission_rect_extents</c>.</summary>
        Rectangle = 3,
        /// <summary>Between two circles (uses Godot's global generator, as Godot does).</summary>
        Ring = 6,
    }

    /// <summary>A float RGBA colour, as Godot's <c>Color</c> (no clamping).</summary>
    public struct GodotParticleColor
    {
        /// <summary>Channels, normally 0 to 1.</summary>
        public float R, G, B, A;

        /// <summary>Creates a colour.</summary>
        public GodotParticleColor(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }

        /// <summary>Opaque white, Godot's default particle colour.</summary>
        public static GodotParticleColor White => new GodotParticleColor(1f, 1f, 1f, 1f);
    }

    /// <summary>What an emitter needs from its scene node: Godot's tree state and global transform.</summary>
    public interface IGodotParticleHost
    {
        /// <summary>Godot <c>get_global_transform</c> of the particles node, in Godot pixels.</summary>
        GTransform2D GlobalTransform { get; }

        /// <summary>Godot <c>is_visible_in_tree</c> (false when the node is not in the tree).</summary>
        bool IsVisibleInTree { get; }

        /// <summary>Godot <c>get_process_delta_time</c>: the current idle-frame step in seconds.</summary>
        double ProcessDeltaTime { get; }
    }

    /// <summary>
    /// The simulation of a Godot 4.7.2 <c>CPUParticles2D</c> node (<c>scene/2d/cpu_particles_2d.cpp</c>), ported line
    /// by line: the emission phases and explosiveness, one-shot cycles, pre-processing in 1/30 s steps, per-particle
    /// seeds drawn from <see cref="GodotRandomPcg"/>, the per-step forces, the hue matrix Godot always applies, and the
    /// draw transform of each particle. With the same seed and steps it produces the same particles as Godot.
    /// </summary>
    /// <remarks>
    /// <para>Phase 5d. Numeric types follow Godot: <c>time</c>, <c>lifetime</c> and step lengths are doubles; positions,
    /// velocities, colours and random draws are floats. Mono may keep float expressions in double, so every
    /// multi-operation float expression rounds each step with a <c>(float)</c> cast (the rule from Phase 5c).</para>
    /// <para>Not ported (the game uses none of them): textures and atlas UVs (each particle is Godot's 1 x 1 quad),
    /// colour ramps and initial ramps, emission point lists, split scale curves, align-Y-to-velocity, the lifetime
    /// and reverse-lifetime draw orders, <c>request_particles_process</c> and physics-interpolated follow.</para>
    /// <para>Godot's own call sites map to: <see cref="SetEmitting"/> (<c>set_emitting</c>), <see cref="Restart"/>,
    /// <see cref="UpdateInternal"/> (each <c>NOTIFICATION_INTERNAL_PROCESS</c> while <see cref="ProcessingInternal"/>),
    /// <see cref="BeforeDraw"/> (<c>NOTIFICATION_DRAW</c>) and <see cref="EnterTree"/>.</para>
    /// </remarks>
    public sealed class GodotCpuParticleEmitter
    {
        /// <summary>One particle's state (Godot <c>CPUParticles2D::Particle</c>).</summary>
        public struct Particle
        {
            /// <summary>Draw transform: rotation and size in the basis, position in the origin (global pixels unless local).</summary>
            public GTransform2D Transform;
            /// <summary>Colour after the hue matrix.</summary>
            public GodotParticleColor Color;
            /// <summary>Godot <c>custom[0..3]</c> (phase in [1], lifetime ratio in [3]).</summary>
            public float Custom0, Custom1, Custom2, Custom3;
            /// <summary>Rotation in radians.</summary>
            public float Rotation;
            /// <summary>Velocity in pixels per second.</summary>
            public GVector2 Velocity;
            /// <summary>True while the particle is alive and drawn.</summary>
            public bool Active;
            /// <summary>Random values fixed at birth.</summary>
            public float AngleRand, ScaleRand, HueRotRand, AnimOffsetRand;
            /// <summary>Godot's <c>start_color_rand</c> and <c>base_color</c> (white without ramps or point colours).</summary>
            public GodotParticleColor StartColorRand, BaseColor;
            /// <summary>Age and lifetime in seconds.</summary>
            public double Time, Lifetime;
            /// <summary>The seed the particle's random values came from.</summary>
            public uint Seed;
        }

        private const int ParamCount = 12;

        private readonly IGodotParticleHost _host;
        private readonly GodotRandomPcg _rng = new GodotRandomPcg();
        private Particle[] _particles = Array.Empty<Particle>();
        private bool _emitting;

        /// <summary>Godot <c>active</c>: particles are still alive (stays true after emitting stops until they die).</summary>
        public bool Active { get; private set; }

        /// <summary>Godot <c>set_process_internal</c> state: the node wants <see cref="UpdateInternal"/> every idle frame.</summary>
        public bool ProcessingInternal { get; private set; }

        /// <summary>Godot <c>do_redraw</c>: the particles are drawn (false hides them all).</summary>
        public bool DoRedraw { get; private set; }

        /// <summary>Godot <c>time</c>: seconds into the current emission cycle.</summary>
        public double Time { get; private set; }

        /// <summary>Godot <c>cycle</c>: completed emission cycles.</summary>
        public int Cycle { get; private set; }

        private double _frameRemainder;

        /// <summary>Raised when the last particle of a stopped emitter dies (Godot <c>finished</c>).</summary>
        public event Action? Finished;

        /// <summary>Godot <c>one_shot</c>.</summary>
        public bool OneShot;
        /// <summary>Godot <c>lifetime</c> (seconds, above zero).</summary>
        public double Lifetime = 1.0;
        /// <summary>Godot <c>preprocess</c> (seconds simulated, in 1/30 s steps, when emission starts).</summary>
        public double PreProcessTime;
        /// <summary>Godot <c>explosiveness</c> (0 spreads births over the lifetime, 1 emits all at once).</summary>
        public float ExplosivenessRatio;
        /// <summary>Godot <c>randomness</c> (jitter of birth times).</summary>
        public float RandomnessRatio;
        /// <summary>Godot <c>lifetime_randomness</c>.</summary>
        public double LifetimeRandomness;
        /// <summary>Godot <c>speed_scale</c>.</summary>
        public double SpeedScale = 1.0;
        /// <summary>Godot <c>local_coords</c> (false: particles stay where they were born when the node moves).</summary>
        public bool LocalCoords;
        /// <summary>Godot <c>fixed_fps</c> (0: one step per idle frame).</summary>
        public int FixedFps;
        /// <summary>Godot <c>fract_delta</c>.</summary>
        public bool FractionalDelta = true;
        /// <summary>Godot <c>use_fixed_seed</c>.</summary>
        public bool UseFixedSeed;
        /// <summary>Godot <c>seed</c>.</summary>
        public uint Seed;
        /// <summary>Godot <c>direction</c>.</summary>
        public GVector2 Direction = new GVector2(1f, 0f);
        /// <summary>Godot <c>spread</c> (degrees either side of the direction).</summary>
        public float Spread = 45f;
        /// <summary>Godot <c>gravity</c> (pixels per second squared).</summary>
        public GVector2 Gravity = new GVector2(0f, 980f);
        /// <summary>Godot <c>color</c>.</summary>
        public GodotParticleColor Color = GodotParticleColor.White;
        /// <summary>Godot <c>emission_shape</c>.</summary>
        public GodotEmissionShape EmissionShape = GodotEmissionShape.Point;
        /// <summary>Godot <c>emission_sphere_radius</c>.</summary>
        public float EmissionSphereRadius = 1f;
        /// <summary>Godot <c>emission_rect_extents</c> (half size).</summary>
        public GVector2 EmissionRectExtents = new GVector2(1f, 1f);
        /// <summary>Godot <c>emission_ring_radius</c> and <c>emission_ring_inner_radius</c>.</summary>
        public float EmissionRingRadius = 1f, EmissionRingInnerRadius = 0.8f;

        private readonly float[] _paramMin = new float[ParamCount];
        private readonly float[] _paramMax = new float[ParamCount];
        private readonly GodotCurve?[] _curves = new GodotCurve?[ParamCount];

        /// <summary>
        /// Creates an emitter with Godot's constructor defaults: emitting, 8 particles, a seed from Godot's global
        /// generator, scale 1 and every other parameter 0.
        /// </summary>
        public GodotCpuParticleEmitter(IGodotParticleHost host)
        {
            _host = host;
            SetEmitting(true);   // the node starts emitting; with no particles yet this updates nothing
            Amount = 8;
            Seed = GodotMathRandom.Rand();
            _paramMin[(int)GodotParticleParam.Scale] = 1f;
            _paramMax[(int)GodotParticleParam.Scale] = 1f;
        }

        /// <summary>The particles, in index (draw) order.</summary>
        public ReadOnlySpan<Particle> Particles => _particles;

        /// <summary>Godot <c>amount</c>: resizing keeps existing particles and deactivates them all.</summary>
        public int Amount
        {
            get => _particles.Length;
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException(nameof(value), "Amount of particles must be greater than 0.");
                Array.Resize(ref _particles, value);
                for (int i = 0; i < value; i++) _particles[i].Active = false;
            }
        }

        /// <summary>Godot <c>emitting</c>.</summary>
        public bool Emitting => _emitting;

        /// <summary>Godot <c>param_min</c> for <paramref name="p"/>.</summary>
        public float GetParamMin(GodotParticleParam p) => _paramMin[(int)p];
        /// <summary>Godot <c>param_max</c> for <paramref name="p"/>.</summary>
        public float GetParamMax(GodotParticleParam p) => _paramMax[(int)p];
        /// <summary>Sets Godot <c>param_min</c>.</summary>
        public void SetParamMin(GodotParticleParam p, float v) => _paramMin[(int)p] = v;
        /// <summary>Sets Godot <c>param_max</c>.</summary>
        public void SetParamMax(GodotParticleParam p, float v) => _paramMax[(int)p] = v;
        /// <summary>Godot <c>param_curve</c> (null: the parameter is not scaled over the lifetime).</summary>
        public GodotCurve? GetParamCurve(GodotParticleParam p) => _curves[(int)p];
        /// <summary>Sets Godot <c>param_curve</c> (for example <c>scale_amount_curve</c>).</summary>
        public void SetParamCurve(GodotParticleParam p, GodotCurve? c) => _curves[(int)p] = c;

        /// <summary>
        /// Godot <c>set_emitting</c>. Starting a one-shot emitter without a fixed seed takes a new seed from the global
        /// generator. Starting one whose cycle time is zero steps it at once, so it shows in the same frame.
        /// </summary>
        public void SetEmitting(bool emitting)
        {
            if (_emitting == emitting) return;
            if (emitting && !UseFixedSeed && OneShot) Seed = GodotMathRandom.Rand();
            _emitting = emitting;
            if (_emitting) StartEmitting();
        }

        /// <summary>Godot <c>_set_emitting</c>.</summary>
        private void StartEmitting()
        {
            Active = true;
            ProcessingInternal = true;
            if (Time == 0) UpdateInternal();   // first update before rendering, to avoid a frame of delay
        }

        /// <summary>Godot <c>restart(keep_seed)</c>: every particle dies and emission starts again from time zero.</summary>
        public void Restart(bool keepSeed = false)
        {
            Time = 0;
            _frameRemainder = 0;
            Cycle = 0;
            _emitting = false;
            for (int i = 0; i < _particles.Length; i++) _particles[i].Active = false;
            if (!keepSeed && !UseFixedSeed) Seed = GodotMathRandom.Rand();
            _emitting = true;
            StartEmitting();
        }

        private bool _redrawQueued;

        /// <summary>
        /// Godot <c>NOTIFICATION_ENTER_TREE</c>: processing follows <see cref="Emitting"/>. Entering the tree also queues
        /// a redraw (every CanvasItem does); see <see cref="FlushQueuedRedraw"/>.
        /// </summary>
        public void EnterTree()
        {
            ProcessingInternal = _emitting;
            _redrawQueued = true;
        }

        /// <summary>
        /// Delivers the redraw queued on entering the tree. Godot sends it as a deferred call, which is flushed before
        /// the next idle step, so <see cref="BeforeDraw"/> steps a new emitter once before its first internal process:
        /// a new emitter has two steps in its first frame (measured: a probe particle had moved three steps on the
        /// first recorded frame, one more than internal processing alone gives). Call it before <see cref="UpdateInternal"/>.
        /// </summary>
        public void FlushQueuedRedraw()
        {
            if (!_redrawQueued) return;
            _redrawQueued = false;
            BeforeDraw();
        }

        /// <summary>
        /// A colour channel as Godot's 2D renderer passes particle colours: rounded to half precision (11 significant
        /// bits, round to nearest even). Measured: colour 0.1 draws as 25, not 26, and alpha 0.9 as 229, not 230.
        /// </summary>
        public static float HalfPrecision(float f)
        {
            if (f == 0f || float.IsNaN(f) || float.IsInfinity(f)) return f;
            int bits = BitConverter.ToInt32(BitConverter.GetBytes(f), 0);
            int exp = ((bits >> 23) & 0xFF) - 127;
            if (exp < -14) exp = -14;   // half subnormals share the smallest normal step
            double step = Math.Pow(2.0, exp - 10);
            return (float)(Math.Round(f / step, MidpointRounding.ToEven) * step);
        }

        /// <summary>Godot <c>NOTIFICATION_EXIT_TREE</c>: stops drawing.</summary>
        public void ExitTree() => DoRedraw = false;

        /// <summary>Godot <c>NOTIFICATION_DRAW</c>: an emitter still at time zero is stepped before it is drawn.</summary>
        public void BeforeDraw()
        {
            if (_emitting && Time == 0) UpdateInternal();
        }

        /// <summary>
        /// Godot <c>_update_internal</c>, run on every idle frame while <see cref="ProcessingInternal"/>: pre-processing
        /// on the first step, then one step of <see cref="IGodotParticleHost.ProcessDeltaTime"/> (or fixed-fps steps).
        /// </summary>
        public void UpdateInternal()
        {
            if (_particles.Length == 0 || !_host.IsVisibleInTree)
            {
                DoRedraw = false;
                return;
            }

            double delta = _host.ProcessDeltaTime;
            if (!Active && !_emitting)
            {
                ProcessingInternal = false;
                DoRedraw = false;
                Time = 0;
                _frameRemainder = 0;
                Cycle = 0;
                return;
            }

            DoRedraw = true;
            {
                float todo = Time == 0 ? (float)PreProcessTime : 0f;
                if (todo > 0.0)
                {
                    float frameTime = FixedFps > 0 ? (float)(1.0 / FixedFps) : (float)(1.0 / 30.0);
                    double savedScale = SpeedScale;
                    SpeedScale = 1.0;   // the speed scale must not change how much is pre-processed
                    if (Time == 0)
                    {
                        todo = (float)PreProcessTime;
                        while (todo > 0.0)
                        {
                            ParticlesProcess(frameTime > todo ? todo : frameTime);
                            todo = (float)(todo - frameTime);   // float, as Godot: the step count and last step depend on it
                        }
                    }
                    SpeedScale = savedScale;
                }
            }

            double fixedFrame = FixedFps > 0 ? 1.0 / FixedFps : 1.0 / 30.0;
            if (FixedFps > 0)
            {
                double ldelta = delta;
                if (ldelta > 0.1) ldelta = 0.1;   // avoid stalls below 10 fps
                else if (ldelta < 0.0) ldelta = 0.0;
                double todo = _frameRemainder + ldelta;
                while (todo >= fixedFrame)
                {
                    ParticlesProcess(fixedFrame);
                    todo -= fixedFrame;
                }
                _frameRemainder = todo;
            }
            else
            {
                ParticlesProcess(delta);
            }
        }

        /// <summary>Godot's <c>idhash</c>, used for birth-time randomness.</summary>
        private static uint IdHash(uint x)
        {
            unchecked
            {
                x = ((x >> 16) ^ x) * 0x45d9f3bu;
                x = ((x >> 16) ^ x) * 0x45d9f3bu;
                x = (x >> 16) ^ x;
                return x;
            }
        }

        /// <summary>Godot's <c>rand_from_seed</c> (a Park-Miller step), used for per-step parameter draws.</summary>
        private static float RandFromSeed(ref uint seed)
        {
            int s = unchecked((int)seed);
            if (s == 0) s = 305420679;
            int k = s / 127773;
            s = 16807 * (s - k * 127773) - 2836 * k;
            if (s < 0) s += 2147483647;
            seed = unchecked((uint)s);
            return (float)((seed % 65536u) / 65535.0);
        }

        /// <summary>Godot's float <c>Math::lerp</c>, rounded at each step.</summary>
        private static float Lerp(float from, float to, float weight) => (float)(from + (float)((float)(to - from) * weight));

        /// <summary>Godot <c>Math::cos</c> / <c>Math::sin</c> on a float, computed in double and rounded once.</summary>
        private static float Cos(float x) => (float)Math.Cos(x);
        private static float Sin(float x) => (float)Math.Sin(x);

        /// <summary>A curve parameter's value at <paramref name="t"/>, or 1 when the parameter has no curve.</summary>
        private float Tex(GodotParticleParam p, float t, float fallback = 1f)
        {
            GodotCurve? c = _curves[(int)p];
            return c != null ? c.Sample(t) : fallback;
        }

        /// <summary>Godot <c>Vector2 * real_t</c> where the scalar is a double: converted to float first.</summary>
        private static GVector2 Mul(GVector2 v, double s) => v * (float)s;

        /// <summary>Godot <c>_particles_process</c>: advances the cycle by <paramref name="delta"/> and every particle with it.</summary>
        private void ParticlesProcess(double delta)
        {
            delta *= SpeedScale;
            int pcount = _particles.Length;

            double prevTime = Time;
            Time += delta;
            if (Time > Lifetime)
            {
                Time = FMod(Time, Lifetime);
                Cycle++;
                if (OneShot && Cycle > 0) SetEmitting(false);
            }

            GTransform2D emissionXform = GTransform2D.Identity, velocityXform = GTransform2D.Identity;
            if (!LocalCoords)
            {
                emissionXform = _host.GlobalTransform;
                velocityXform = emissionXform.WithOrigin(GVector2.Zero);
            }

            double systemPhase = Time / Lifetime;
            bool shouldBeActive = false;
            for (int i = 0; i < pcount; i++)
            {
                ref Particle p = ref _particles[i];
                if (!_emitting && !p.Active) continue;

                double localDelta = delta;

                // The phase is 0 at birth and 1 at the end of life; randomness uses it as Godot's shader code did.
                double restartPhase = (double)i / pcount;
                if (RandomnessRatio > 0.0)
                {
                    uint seed = unchecked((uint)Cycle);
                    if (restartPhase >= systemPhase) seed = unchecked(seed - 1u);
                    seed = unchecked(seed * (uint)pcount);
                    seed = unchecked(seed + (uint)i);
                    double random = (double)(IdHash(seed) % 65536u) / 65536.0;
                    restartPhase += RandomnessRatio * random * 1.0 / pcount;
                }

                restartPhase *= 1.0 - ExplosivenessRatio;
                double restartTime = restartPhase * Lifetime;
                bool restart = false;

                if (Time > prevTime)
                {
                    // restart_time >= prev_time so particles emit in the first frame they are processed
                    if (restartTime >= prevTime && restartTime < Time)
                    {
                        restart = true;
                        if (FractionalDelta) localDelta = Time - restartTime;
                    }
                }
                else if (localDelta > 0.0)
                {
                    if (restartTime >= prevTime)
                    {
                        restart = true;
                        if (FractionalDelta) localDelta = Lifetime - restartTime + Time;
                    }
                    else if (restartTime < Time)
                    {
                        restart = true;
                        if (FractionalDelta) localDelta = Time - restartTime;
                    }
                }

                if (p.Time * (1.0 - ExplosivenessRatio) > p.Lifetime) restart = true;

                float tv = 0f;

                if (restart)
                {
                    if (!_emitting)
                    {
                        p.Active = false;
                        continue;
                    }
                    p.Active = true;
                    Birth(ref p, i, tv, emissionXform, velocityXform);
                }
                else if (!p.Active)
                {
                    continue;
                }
                else if (p.Time >= p.Lifetime)
                {
                    p.Active = false;
                    tv = 1f;
                }
                else
                {
                    tv = Step(ref p, localDelta, emissionXform);
                }

                ApplyColorAndShape(ref p, tv);
                p.Transform = p.Transform.WithOrigin(p.Transform.Origin + Mul(p.Velocity, localDelta));
                shouldBeActive = true;
            }

            if (!IsEqualApprox(Time, 0.0) && Active && !shouldBeActive)
            {
                Active = false;
                Finished?.Invoke();
            }
        }

        /// <summary>C <c>fmod</c> for positive operands (Godot <c>Math::fmod</c>).</summary>
        private static double FMod(double x, double y) => x % y;

        /// <summary>Godot's double <c>Math::is_equal_approx</c>.</summary>
        private static bool IsEqualApprox(double a, double b)
        {
            if (a == b) return true;
            double tolerance = 0.00001 * Math.Abs(a);
            if (tolerance < 0.00001) tolerance = 0.00001;
            return Math.Abs(a - b) < tolerance;
        }

        /// <summary>The restart branch of <c>_particles_process</c>: a particle is born with its seeded random values.</summary>
        private void Birth(ref Particle p, int i, float tv, GTransform2D emissionXform, GTransform2D velocityXform)
        {
            float texAngle = Tex(GodotParticleParam.Angle, tv);
            // Godot reads the angle curve here for the animation offset too (its code says PARAM_ANGLE twice).
            float texAnimOffset = Tex(GodotParticleParam.Angle, tv);

            p.Seed = unchecked(Seed + (uint)i + (uint)i + (uint)Cycle);
            _rng.Seed(p.Seed);

            p.AngleRand = _rng.Randf();
            p.ScaleRand = _rng.Randf();
            p.HueRotRand = _rng.Randf();
            p.AnimOffsetRand = _rng.Randf();
            p.StartColorRand = GodotParticleColor.White;   // no colour_initial_ramp: no draw is taken

            // direction.angle() is a float; the spread term is computed in double (randf() * 2.0 is a double).
            float dirAngle = (float)Math.Atan2(Direction.Y, Direction.X);
            double spreadTerm = ((double)_rng.Randf() * 2.0 - 1.0) * Spread;
            float angle1Rad = (float)(dirAngle + spreadTerm * (Math.PI / 180.0));
            var rot = new GVector2(Cos(angle1Rad), Sin(angle1Rad));
            p.Velocity = rot * Lerp(_paramMin[0], _paramMax[0], _rng.Randf());

            float baseAngle = (float)(texAngle * Lerp(_paramMin[(int)GodotParticleParam.Angle], _paramMax[(int)GodotParticleParam.Angle], p.AngleRand));
            p.Rotation = DegToRad(baseAngle);

            p.Custom0 = 0f;
            p.Custom1 = 0f;
            p.Custom2 = (float)(texAnimOffset * Lerp(_paramMin[(int)GodotParticleParam.AnimOffset], _paramMax[(int)GodotParticleParam.AnimOffset], p.AnimOffsetRand));
            p.Custom3 = (float)(1.0 - (double)_rng.Randf() * LifetimeRandomness);
            p.Transform = GTransform2D.Identity;
            p.Time = 0;
            p.Lifetime = Lifetime * p.Custom3;
            p.BaseColor = GodotParticleColor.White;

            GVector2 origin = GVector2.Zero;
            switch (EmissionShape)
            {
                case GodotEmissionShape.Point:
                    break;
                case GodotEmissionShape.Sphere:
                {
                    float t = (float)(Math.PI * 2.0 * _rng.Randf());
                    float radius = (float)(EmissionSphereRadius * _rng.Randf());
                    origin = new GVector2(Cos(t), Sin(t)) * radius;
                    break;
                }
                case GodotEmissionShape.SphereSurface:
                {
                    float s = _rng.Randf();
                    float t = (float)(Math.PI * 2.0 * _rng.Randf());
                    float radius = (float)(EmissionSphereRadius * Math.Sqrt(1.0 - (double)s * s));
                    origin = new GVector2(Cos(t), Sin(t)) * radius;
                    break;
                }
                case GodotEmissionShape.Rectangle:
                {
                    // Godot writes both draws as arguments of one Vector2 constructor; RectangleXFirst records which the
                    // compiled Godot evaluates first (measured against the golden).
                    float rx, ry;
                    if (RectangleXFirst) { rx = _rng.Randf(); ry = _rng.Randf(); }
                    else { ry = _rng.Randf(); rx = _rng.Randf(); }
                    var unit = new GVector2((float)(rx * 2.0 - 1.0), (float)(ry * 2.0 - 1.0));
                    origin = new GVector2(unit.X * EmissionRectExtents.X, unit.Y * EmissionRectExtents.Y);
                    break;
                }
                case GodotEmissionShape.Ring:
                {
                    float t = (float)(Math.PI * 2.0 * GodotMathRandom.Randf());
                    float outerSq = EmissionRingRadius * EmissionRingRadius;
                    float innerSq = EmissionRingInnerRadius * EmissionRingInnerRadius;
                    float radius = (float)Math.Sqrt((float)((float)(GodotMathRandom.Randf() * (float)(outerSq - innerSq)) + innerSq));
                    origin = new GVector2(Cos(t), Sin(t)) * radius;
                    break;
                }
            }
            p.Transform = p.Transform.WithOrigin(origin);

            if (!LocalCoords)
            {
                p.Velocity = velocityXform.Xform(p.Velocity);
                p.Transform = emissionXform * p.Transform;
            }
        }

        /// <summary>
        /// Which draw of a rectangle emission point is taken first. C++ leaves the order of constructor arguments open;
        /// the Godot 4.7.2 Windows build evaluates the second (y) first: a probe particle with seed 1158 landed at
        /// (-268.9, 41.6) in 400 x 200 extents, which only the y-first order gives.
        /// </summary>
        public static bool RectangleXFirst = false;

        /// <summary>The ageing branch of <c>_particles_process</c>: forces, damping and rotation. Returns the life ratio.</summary>
        private float Step(ref Particle p, double localDelta, GTransform2D emissionXform)
        {
            uint seed = p.Seed;
            p.Time += localDelta;
            p.Custom1 = (float)(p.Time / Lifetime);
            float tv = (float)(p.Time / p.Lifetime);

            float texLinearVelocity = Tex(GodotParticleParam.InitialLinearVelocity, tv);
            float texOrbitVelocity = Tex(GodotParticleParam.OrbitVelocity, tv);
            float texAngularVelocity = Tex(GodotParticleParam.AngularVelocity, tv);
            float texLinearAccel = Tex(GodotParticleParam.LinearAccel, tv);
            float texTangentialAccel = Tex(GodotParticleParam.TangentialAccel, tv);
            float texRadialAccel = Tex(GodotParticleParam.RadialAccel, tv);
            float texDamping = Tex(GodotParticleParam.Damping, tv);
            float texAngle = Tex(GodotParticleParam.Angle, tv);
            float texAnimSpeed = Tex(GodotParticleParam.AnimSpeed, tv);
            float texAnimOffset = Tex(GodotParticleParam.AnimOffset, tv);

            GVector2 force = Gravity;
            GVector2 pos = p.Transform.Origin;

            // linear acceleration
            // Each of these three draws happens only when its vector is non-zero (the draw is inside the ?: branch).
            if (p.Velocity.Length() > 0.0)
                force += p.Velocity.Normalized() * texLinearAccel * Lerp(_paramMin[(int)GodotParticleParam.LinearAccel], _paramMax[(int)GodotParticleParam.LinearAccel], RandFromSeed(ref seed));
            // radial acceleration
            GVector2 org = emissionXform.Origin;
            GVector2 diff = pos - org;
            if (diff.Length() > 0.0)
                force += diff.Normalized() * texRadialAccel * Lerp(_paramMin[(int)GodotParticleParam.RadialAccel], _paramMax[(int)GodotParticleParam.RadialAccel], RandFromSeed(ref seed));
            // tangential acceleration
            var yx = new GVector2(diff.Y, diff.X);
            if (yx.Length() > 0.0)
                force += new GVector2(-yx.X, yx.Y).Normalized() * (float)(texTangentialAccel * Lerp(_paramMin[(int)GodotParticleParam.TangentialAccel], _paramMax[(int)GodotParticleParam.TangentialAccel], RandFromSeed(ref seed)));

            p.Velocity += Mul(force, localDelta);

            // orbit velocity
            float orbitAmount = (float)(texOrbitVelocity * Lerp(_paramMin[(int)GodotParticleParam.OrbitVelocity], _paramMax[(int)GodotParticleParam.OrbitVelocity], RandFromSeed(ref seed)));
            if (orbitAmount != 0.0)
            {
                float ang = (float)(orbitAmount * localDelta * (Math.PI * 2.0));
                // Godot uses a clockwise matrix here (Transform2D(-ang)), copying ParticleProcessMaterial.
                var orbit = new GTransform2D(new GVector2(Cos(-ang), Sin(-ang)), new GVector2(-Sin(-ang), Cos(-ang)), GVector2.Zero);
                GVector2 o = p.Transform.Origin - diff;
                o += orbit.BasisXform(diff);
                p.Transform = p.Transform.WithOrigin(o);
            }
            if (_curves[(int)GodotParticleParam.InitialLinearVelocity] != null)
                p.Velocity = p.Velocity.Normalized() * texLinearVelocity;

            // damping: with no damping curve tex_damping is 1, so this always runs and renormalises the velocity
            if ((float)(_paramMax[(int)GodotParticleParam.Damping] + texDamping) > 0.0)
            {
                float v = p.Velocity.Length();
                float damp = (float)(texDamping * Lerp(_paramMin[(int)GodotParticleParam.Damping], _paramMax[(int)GodotParticleParam.Damping], RandFromSeed(ref seed)));
                v = (float)(v - damp * localDelta);
                p.Velocity = v < 0.0 ? GVector2.Zero : p.Velocity.Normalized() * v;
            }

            float baseAngle = (float)(texAngle * Lerp(_paramMin[(int)GodotParticleParam.Angle], _paramMax[(int)GodotParticleParam.Angle], p.AngleRand));
            float angular = Lerp(_paramMin[(int)GodotParticleParam.AngularVelocity], _paramMax[(int)GodotParticleParam.AngularVelocity], RandFromSeed(ref seed));
            baseAngle = (float)(baseAngle + (double)p.Custom1 * Lifetime * texAngularVelocity * angular);
            p.Rotation = DegToRad(baseAngle);
            float animSpeed = Lerp(_paramMin[(int)GodotParticleParam.AnimSpeed], _paramMax[(int)GodotParticleParam.AnimSpeed], RandFromSeed(ref seed));
            float animOffset = Lerp(_paramMin[(int)GodotParticleParam.AnimOffset], _paramMax[(int)GodotParticleParam.AnimOffset], p.AnimOffsetRand);
            p.Custom2 = (float)((float)(texAnimOffset * animOffset) + (float)((float)(tv * texAnimSpeed) * animSpeed));
            return tv;
        }

        /// <summary>Godot's float <c>deg_to_rad</c>.</summary>
        private static float DegToRad(float deg) => (float)(deg * (float)(Math.PI / 180.0));

        // Godot's hue matrices: Basis(0.299, 0.587, ...) rows, stored as real_t.
        private static readonly float[,] Mat1 = { { 0.299f, 0.587f, 0.114f }, { 0.299f, 0.587f, 0.114f }, { 0.299f, 0.587f, 0.114f } };
        private static readonly float[,] Mat2 = { { 0.701f, -0.587f, -0.114f }, { -0.299f, 0.413f, -0.114f }, { -0.300f, -0.588f, 0.886f } };
        private static readonly float[,] Mat3 = { { 0.168f, 0.330f, -0.497f }, { -0.328f, 0.035f, 0.292f }, { 1.250f, -1.050f, -0.203f } };

        /// <summary>
        /// The end of <c>_particles_process</c> for every live particle: colour through the hue matrix (applied even at
        /// zero hue, where it is not quite the identity: red and green lose 0.001 of blue), then rotation and size.
        /// </summary>
        private void ApplyColorAndShape(ref Particle p, float tv)
        {
            float texScale = Tex(GodotParticleParam.Scale, tv);
            float texHueVariation = Tex(GodotParticleParam.HueVariation, tv, 0f);

            float hueRotAngle = (float)((double)texHueVariation * (Math.PI * 2.0) *
                Lerp(_paramMin[(int)GodotParticleParam.HueVariation], _paramMax[(int)GodotParticleParam.HueVariation], p.HueRotRand));
            float c = Cos(hueRotAngle), s = Sin(hueRotAngle);
            var m = new float[3, 3];
            for (int j = 0; j < 3; j++)
                for (int k = 0; k < 3; k++)
                    m[j, k] = (float)((float)(Mat1[j, k] + (float)(Mat2[j, k] * c)) + (float)(Mat3[j, k] * s));

            GodotParticleColor col = Color;   // no colour ramp
            float r = (float)((float)((float)(m[0, 0] * col.R) + (float)(m[1, 0] * col.G)) + (float)(m[2, 0] * col.B));
            float g = (float)((float)((float)(m[0, 1] * col.R) + (float)(m[1, 1] * col.G)) + (float)(m[2, 1] * col.B));
            float b = (float)((float)((float)(m[0, 2] * col.R) + (float)(m[1, 2] * col.G)) + (float)(m[2, 2] * col.B));
            col.R = r; col.G = g; col.B = b;
            // p.color *= base_color * start_color_rand (both white without ramps or point colours)
            col.R *= (float)(p.BaseColor.R * p.StartColorRand.R);
            col.G *= (float)(p.BaseColor.G * p.StartColorRand.G);
            col.B *= (float)(p.BaseColor.B * p.StartColorRand.B);
            col.A *= (float)(p.BaseColor.A * p.StartColorRand.A);
            p.Color = col;

            var c0 = new GVector2(Cos(p.Rotation), -Sin(p.Rotation));
            var c1 = new GVector2(Sin(p.Rotation), Cos(p.Rotation));
            float scale = Lerp(_paramMin[(int)GodotParticleParam.Scale], _paramMax[(int)GodotParticleParam.Scale], p.ScaleRand);
            float sx = (float)(texScale * scale), sy = sx;
            if (sx < 0.00001f) sx = 0.00001f;
            if (sy < 0.00001f) sy = 0.00001f;
            p.Transform = new GTransform2D(c0 * sx, c1 * sy, p.Transform.Origin);
        }

        /// <summary>
        /// Draws the live particles into <paramref name="canvas"/> as Godot's multimesh does: each particle is the 1 x 1
        /// quad centred on its origin, transformed by its draw transform, in index order. In global mode the positions
        /// are global pixels, so the canvas must sit at the world origin.
        /// </summary>
        public void Draw(GodotCanvas canvas, Func<GodotParticleColor, CanvasColor> toColor)
        {
            if (!DoRedraw) return;
            for (int i = 0; i < _particles.Length; i++)
            {
                ref Particle p = ref _particles[i];
                if (!p.Active) continue;
                GTransform2D t = p.Transform;
                var xy = new float[8];
                Corner(t, -0.5f, -0.5f, xy, 0);
                Corner(t, 0.5f, -0.5f, xy, 2);
                Corner(t, 0.5f, 0.5f, xy, 4);
                Corner(t, -0.5f, 0.5f, xy, 6);
                canvas.DrawQuad(xy, toColor(p.Color));
            }
        }

        /// <summary>One quad corner, as the 2D multimesh vertex shader computes it: <c>c0 * x + c1 * y + origin</c>.</summary>
        private static void Corner(GTransform2D t, float x, float y, float[] xy, int at)
        {
            xy[at] = (float)((float)((float)(t.Col0.X * x) + (float)(t.Col1.X * y)) + t.Origin.X);
            xy[at + 1] = (float)((float)((float)(t.Col0.Y * x) + (float)(t.Col1.Y * y)) + t.Origin.Y);
        }
    }
}
