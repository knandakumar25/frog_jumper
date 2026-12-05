using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The game's one Godot <c>AudioServer</c> in Unity: the timing model (<see cref="Server"/>), the bus layout
    /// (<see cref="Buses"/>), every live <see cref="GodotAudioStreamPlayerBase"/>, and the steps that drive them.
    /// </summary>
    /// <remarks>
    /// <para>Each frame has three audio steps, in Godot's order:</para>
    /// <list type="number">
    /// <item><see cref="PhysicsStep"/>: <c>AudioStreamPlayer2D</c> internal physics process (deferred starts, end
    /// checks).</item>
    /// <item><see cref="IdleStep"/>: <c>AudioStreamPlayer</c> internal process (end checks, <c>finished</c>).</item>
    /// <item><see cref="MixFrame"/> or <see cref="Mix"/>: the server mixes, then every player's Unity voices are
    /// brought in line (start, pause, stop, pitch, gain).</item>
    /// </list>
    /// <para>With <see cref="DriveFromUpdate"/> on (the game), a hidden <see cref="GodotAudioDriver"/> runs them from
    /// <c>FixedUpdate</c> and <c>LateUpdate</c>, mixing as many frames as real time has passed. Parity scenes turn it
    /// off and call the steps once per tick, mixing 800 frames as Godot's Movie Maker does.</para>
    /// <para>Godot iterates a copy of each processing list, so a player switched on during a step is first processed in
    /// the next one. <see cref="SnapshotPhysics"/> and <see cref="RunPhysics"/> split a step so a caller can run game
    /// code between the copy and the processing, as Godot runs scripts earlier in the tree.</para>
    /// </remarks>
    public static class GodotAudio
    {
        private static readonly List<GodotAudioStreamPlayerBase> Players = new();
        private static GodotAudioDriver? _driver;

        /// <summary>The timing model shared by every player. Never replaced, so players keep their reference.</summary>
        public static readonly GodotAudioServer Server = new();

        /// <summary>The bus layout (<c>default_bus_layout.tres</c>); the settings menu changes Master's volume.</summary>
        public static GodotAudioBuses Buses { get; private set; } = GodotAudioBuses.CreateDefault();

        /// <summary>Run the steps from Unity's update loop (the game). Parity scenes turn this off and step by hand.</summary>
        public static bool DriveFromUpdate = true;

        /// <summary>Whether players drive Unity <see cref="AudioSource"/>s. Off keeps the timing model only (silent tests).</summary>
        public static bool Audible = true;

        /// <summary>The live players in registration order (the order they entered the tree).</summary>
        public static IReadOnlyList<GodotAudioStreamPlayerBase> AllPlayers => Players;

        /// <summary>Clears the playback list and sets the mix carry-over (a new run or test); players are kept.</summary>
        public static void Reset(int toMix = 0) => Server.Reset(toMix);

        /// <summary>Restores the default bus layout (volumes 0 dB, nothing muted).</summary>
        public static void ResetBuses() => Buses = GodotAudioBuses.CreateDefault();

        /// <summary><c>AudioServer.get_bus_index</c>.</summary>
        public static int GetBusIndex(string name) => Buses.GetBusIndex(name);

        /// <summary><c>AudioServer.set_bus_volume_db</c>; takes effect at the next mix.</summary>
        public static void SetBusVolumeDb(int index, float db) => Buses.SetBusVolumeDb(index, db);

        /// <summary><c>AudioServer.get_bus_volume_db</c>.</summary>
        public static float GetBusVolumeDb(int index) => Buses.GetBusVolumeDb(index);

        /// <summary>Master volume as the settings slider's linear gain. Zero is silence, one is 0 dB.</summary>
        public static float MasterVolumeLinear
        {
            get => GodotDb.ToLinear(GetBusVolumeDb(0));
            set => SetBusVolumeDb(0, GodotDb.FromLinear(Mathf.Clamp01(value)));
        }

        /// <summary><c>AudioServer.set_bus_mute</c>.</summary>
        public static void SetBusMute(int index, bool mute) => Buses.SetBusMute(index, mute);

        /// <summary>Adds a player that entered the tree; creates the driver when the game drives audio.</summary>
        internal static void Register(GodotAudioStreamPlayerBase player)
        {
            if (!Players.Contains(player)) Players.Add(player);
            if (DriveFromUpdate && Application.isPlaying && _driver == null)
            {
                var go = new GameObject("GodotAudioDriver") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                _driver = go.AddComponent<GodotAudioDriver>();
            }
        }

        /// <summary>Removes a player that is being destroyed.</summary>
        internal static void Unregister(GodotAudioStreamPlayerBase player) => Players.Remove(player);

        /// <summary>The 2D players whose physics process is on now (Godot's copy of the physics list).</summary>
        public static List<GodotAudioStreamPlayerBase> SnapshotPhysics()
        {
            var list = new List<GodotAudioStreamPlayerBase>();
            foreach (var p in Players) if (p.State.Physical && p.State.ProcessEnabled) list.Add(p);
            return list;
        }

        /// <summary>Runs the physics process of <paramref name="snapshot"/>'s players that still exist.</summary>
        public static void RunPhysics(List<GodotAudioStreamPlayerBase> snapshot)
        {
            foreach (var p in snapshot) if (p != null && Players.Contains(p)) p.PhysicsProcess();
        }

        /// <summary>One physics step for every 2D player (copy, then process).</summary>
        public static void PhysicsStep() => RunPhysics(SnapshotPhysics());

        /// <summary>The plain players whose idle process is on now (Godot's copy of the idle list).</summary>
        public static List<GodotAudioStreamPlayerBase> SnapshotIdle()
        {
            var list = new List<GodotAudioStreamPlayerBase>();
            foreach (var p in Players) if (!p.State.Physical && p.State.ProcessEnabled) list.Add(p);
            return list;
        }

        /// <summary>Runs the idle process of <paramref name="snapshot"/>'s players that still exist.</summary>
        public static void RunIdle(List<GodotAudioStreamPlayerBase> snapshot)
        {
            foreach (var p in snapshot) if (p != null && Players.Contains(p)) p.State.Process();
        }

        /// <summary>One idle step for every plain player (copy, then process).</summary>
        public static void IdleStep() => RunIdle(SnapshotIdle());

        /// <summary>Movie Maker's per-frame mix (<c>MixRate / Fps</c> frames), then the Unity voices.</summary>
        public static void MixFrame()
        {
            Server.MixFrame();
            SyncVoices();
        }

        /// <summary>Mixes <paramref name="frames"/> frames (real time in the game), then the Unity voices.</summary>
        public static void Mix(int frames)
        {
            if (frames > 0) Server.DriverProcess(frames);
            SyncVoices();
        }

        /// <summary>Brings every player's Unity voices in line with the timing model.</summary>
        private static void SyncVoices()
        {
            if (!Audible) return;
            foreach (var p in Players) if (p != null) p.SyncVoices();
        }
    }

    /// <summary>
    /// Runs <see cref="GodotAudio"/>'s steps from Unity's loop while <see cref="GodotAudio.DriveFromUpdate"/> is on:
    /// the 2D physics step in <c>FixedUpdate</c>, then in <c>LateUpdate</c> the idle step and a mix of the frames real
    /// time has added (unscaled, so audio keeps going while the game is paused, as Godot's does).
    /// </summary>
    /// <remarks>
    /// It runs early (execution order -10000), so a player started by game code in a frame is first processed in the
    /// next frame, as in Godot.
    /// </remarks>
    [DefaultExecutionOrder(-10000)]
    [AddComponentMenu("")]
    public sealed class GodotAudioDriver : MonoBehaviour
    {
        private double _carry;

        /// <summary>The 2D players' physics step.</summary>
        private void FixedUpdate()
        {
            if (GodotAudio.DriveFromUpdate) GodotAudio.PhysicsStep();
        }

        /// <summary>The idle step, then the mix for the time that has passed since the last frame.</summary>
        private void LateUpdate()
        {
            if (!GodotAudio.DriveFromUpdate) return;
            GodotAudio.IdleStep();
            _carry += Time.unscaledDeltaTime * GodotAudio.Server.MixRate;
            int frames = (int)_carry;
            _carry -= frames;
            GodotAudio.Mix(frames);
        }
    }

    /// <summary>
    /// Sits next to one Unity <see cref="AudioSource"/> and applies what Godot applies after decoding: the player gain
    /// (volume and, for 2D players, distance and pan), the bus's hard limiter if the bus chain has one, then the bus
    /// chain's gain, and on request Godot's fade-out (a linear ramp to silence over one 512-frame mix step). Runs on
    /// Unity's audio thread.
    /// </summary>
    /// <remarks>
    /// <para>Done here rather than with <see cref="AudioSource.volume"/> because Godot gains can exceed 1 (positive dB)
    /// and Unity has no limiter effect. The source itself plays at volume 1, 2D (spatial blend 0).</para>
    /// <para>Godot mixes in stereo whatever the device. On stereo output the filter works on the buffer directly. On
    /// other layouts it rebuilds the stereo pair in a scratch buffer, so the limiter still runs: surround output takes
    /// the front left and right channels (where Unity puts a 2D stereo source) and scales the rest by the average gain;
    /// mono output (Unity has already folded the clip to one channel, so left and right are the same signal) is limited
    /// as a centred pair and written back as its average, which is how a stereo mix reaches a mono device.</para>
    /// </remarks>
    [AddComponentMenu("")]
    public sealed class GodotAudioVoiceFilter : MonoBehaviour
    {
        /// <summary>Length of the fade-out in output frames: one Godot mix step (<see cref="GodotAudioServer.BufferSize"/>).</summary>
        public const int FadeFrames = GodotAudioServer.BufferSize;

        private volatile float _left = 1f, _right = 1f, _post = 1f;
        private volatile GodotHardLimiter? _limiter;
        private int _fadeState;             // 0 none, 1 fading, 2 silent (faded); read and written with Volatile/Interlocked
        private int _fadePos;               // frames of the ramp done (audio thread; reset before _fadeState is set)
        private float[] _scratch = new float[2048];

        /// <summary>Sets the gains the next audio buffer uses (main thread).</summary>
        public void SetGains(float left, float right, float post)
        {
            _left = left;
            _right = right;
            _post = post;
        }

        /// <summary>Sets or clears the limiter (a new one per playback, so its state starts fresh as Godot's does per bus).</summary>
        public void SetLimiter(GodotHardLimiter? limiter) => _limiter = limiter;

        /// <summary>Starts the fade-out from the next buffer (main thread); output stays silent after it until <see cref="ResetFade"/>.</summary>
        public void FadeOut()
        {
            if (System.Threading.Volatile.Read(ref _fadeState) != 0) return;
            _fadePos = 0;
            System.Threading.Volatile.Write(ref _fadeState, 1);
        }

        /// <summary>Cancels a fade: full volume from the next buffer (main thread).</summary>
        public void ResetFade() => System.Threading.Volatile.Write(ref _fadeState, 0);

        /// <summary>True once the fade-out has reached silence.</summary>
        public bool FadeDone => System.Threading.Volatile.Read(ref _fadeState) == 2;

        /// <summary>Applies player gain, limiter, bus gain and any fade to the source's output.</summary>
        private void OnAudioFilterRead(float[] data, int channels)
        {
            float l = _left, r = _right, post = _post;
            var limiter = _limiter;
            int frames = data.Length / channels;
            if (channels == 2)
            {
                for (int i = 0; i < data.Length; i += 2) { data[i] *= l; data[i + 1] *= r; }
                limiter?.Process(data, frames);
                if (post != 1f) for (int i = 0; i < data.Length; i++) data[i] *= post;
            }
            else
            {
                if (_scratch.Length < frames * 2) _scratch = new float[frames * 2];   // rare: a larger DSP buffer
                var s = _scratch;
                for (int f = 0; f < frames; f++)
                {
                    float sl = data[f * channels], sr = channels > 1 ? data[f * channels + 1] : sl;
                    s[f * 2] = sl * l;
                    s[f * 2 + 1] = sr * r;
                }
                limiter?.Process(s, frames);
                float rest = (l + r) * 0.5f * post;
                for (int f = 0; f < frames; f++)
                {
                    int o = f * channels;
                    if (channels == 1) { data[o] = (s[f * 2] + s[f * 2 + 1]) * 0.5f * post; continue; }
                    data[o] = s[f * 2] * post;
                    data[o + 1] = s[f * 2 + 1] * post;
                    for (int k = 2; k < channels; k++) data[o + k] *= rest;
                }
            }
            Fade(data, channels, frames);
        }

        /// <summary>Godot's fade-out: a linear ramp from full volume to 0 over <see cref="FadeFrames"/> frames, then silence.</summary>
        private void Fade(float[] data, int channels, int frames)
        {
            int state = System.Threading.Volatile.Read(ref _fadeState);
            if (state == 0) return;
            if (state == 2) { System.Array.Clear(data, 0, data.Length); return; }
            int pos = _fadePos;
            for (int f = 0; f < frames; f++, pos++)
            {
                float g = pos >= FadeFrames ? 0f : 1f - pos / (float)FadeFrames;
                for (int k = 0; k < channels; k++) data[f * channels + k] *= g;
            }
            _fadePos = pos;
            // Only a fade still running ends as silent: a ResetFade from the main thread in the meantime wins.
            if (pos >= FadeFrames) System.Threading.Interlocked.CompareExchange(ref _fadeState, 2, 1);
        }
    }
}
