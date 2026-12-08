using System;
using System.Collections.Generic;

namespace AxiomForce.Compat
{
    /// <summary>The original's <c>Math::db_to_linear</c> and <c>linear_to_db</c> in single precision, as the audio code uses them.</summary>
    public static class AxDb
    {
        /// <summary><c>exp(db * 0.1151...)</c> in float.</summary>
        public static float ToLinear(float db) => (float)Math.Exp((float)(db * 0.11512925464970228420089957273422f));

        /// <summary><c>log(linear) * 8.6858...</c> in float.</summary>
        public static float FromLinear(float linear) => (float)(float)Math.Log(linear) * 8.6858896380650365530225783783321f;
    }

    /// <summary>
    /// The game's audio buses (<c>default_bus_layout.frames</c>): name, volume, mute and where each bus sends, plus the
    /// <c>AudioServer</c> calls the game makes on them. Gives the linear gain from a bus down to the output.
    /// </summary>
    /// <remarks>
    /// <para>Layout: Master (0); SFX and Music send to Master; Voice sends to SFX and carries a HardLimiter with a
    /// -1 dB ceiling. All volumes are 0 dB. The game changes only the Master volume (settings slider,
    /// <c>AudioServer.SetBusVolumeDb(0, ...)</c>).</para>
    /// <para>The original sends an unknown bus name, or a send to a bus that is not earlier in the list, to Master
    /// (<c>_mix_step</c> and <c>thread_find_bus_index</c>); <see cref="GetBusIndex"/> returns -1 for an unknown name, as
    /// The original does, while <see cref="ChainGain"/> treats it as Master. This replaces a Unity AudioMixer: Unity has no
    /// public API to build a mixer from code and no limiter effect, and the layout is small (decision recorded in
    /// docs/PHASE5_NOTES.md, 5f).</para>
    /// </remarks>
    public sealed class AxAudioBuses
    {
        /// <summary>One bus.</summary>
        public sealed class Bus
        {
            /// <summary>Bus name (the original's <c>bus/N/name</c>).</summary>
            public string Name = "";
            /// <summary>Bus volume in dB.</summary>
            public float VolumeDb;
            /// <summary>Muted buses output silence.</summary>
            public bool Mute;
            /// <summary>Name of the bus this one sends to (ignored for Master).</summary>
            public string Send = "Master";
            /// <summary>Hard limiter ceiling in dB, or null when the bus has no limiter.</summary>
            public float? LimiterCeilingDb;
        }

        private readonly List<Bus> _buses = new();

        /// <summary>The buses in the original's order (index 0 is Master).</summary>
        public IReadOnlyList<Bus> Buses => _buses;

        /// <summary>The game's layout from <c>default_bus_layout.frames</c>.</summary>
        public static AxAudioBuses CreateDefault()
        {
            var b = new AxAudioBuses();
            b._buses.Add(new Bus { Name = "Master" });
            b._buses.Add(new Bus { Name = "SFX", Send = "Master" });
            b._buses.Add(new Bus { Name = "Music", Send = "Master" });
            b._buses.Add(new Bus { Name = "Voice", Send = "SFX", LimiterCeilingDb = -1f });
            return b;
        }

        /// <summary><c>AudioServer.get_bus_index(name)</c>: the index, or -1 when no bus has that name.</summary>
        public int GetBusIndex(string name)
        {
            for (int i = 0; i < _buses.Count; i++) if (_buses[i].Name == name) return i;
            return -1;
        }

        /// <summary><c>AudioServer.set_bus_volume_db</c>; an index out of range is ignored (the original errors).</summary>
        public void SetBusVolumeDb(int index, float db) { if (index >= 0 && index < _buses.Count) _buses[index].VolumeDb = db; }

        /// <summary><c>AudioServer.get_bus_volume_db</c>; 0 for an index out of range.</summary>
        public float GetBusVolumeDb(int index) => index >= 0 && index < _buses.Count ? _buses[index].VolumeDb : 0f;

        /// <summary><c>AudioServer.set_bus_mute</c>.</summary>
        public void SetBusMute(int index, bool mute) { if (index >= 0 && index < _buses.Count) _buses[index].Mute = mute; }

        /// <summary>
        /// Linear gain from <paramref name="busName"/> to the output: the product of the volumes of the bus and every bus
        /// it sends through, 0 if any of them is muted. An unknown name plays on Master.
        /// </summary>
        public float ChainGain(string busName)
        {
            int i = GetBusIndex(busName);
            if (i < 0) i = 0;
            float gain = 1f;
            for (int guard = 0; guard <= _buses.Count; guard++)
            {
                var bus = _buses[i];
                if (bus.Mute) return 0f;
                gain *= AxDb.ToLinear(bus.VolumeDb);
                if (i == 0) break;
                int next = GetBusIndex(bus.Send);
                i = next < 0 || next >= i ? 0 : next;   // invalid sends go to Master
            }
            return gain;
        }

        /// <summary>The ceiling (dB) of the first hard limiter on the way from <paramref name="busName"/> to the output, or null.</summary>
        public float? LimiterOnChain(string busName)
        {
            int i = GetBusIndex(busName);
            if (i < 0) i = 0;
            for (int guard = 0; guard <= _buses.Count; guard++)
            {
                if (_buses[i].LimiterCeilingDb is float c) return c;
                if (i == 0) break;
                int next = GetBusIndex(_buses[i].Send);
                i = next < 0 || next >= i ? 0 : next;
            }
            return null;
        }
    }

    /// <summary>
    /// The original engine's <c>AudioEffectHardLimiterInstance::process</c> (servers/audio/effects/audio_effect_hard_limiter.cpp),
    /// statement by statement: 2 ms look-ahead delay, attack and release ramps, and a sliding minimum over 2 ms gain
    /// buckets. Processes interleaved stereo in place.
    /// </summary>
    /// <remarks>
    /// Defaults are the original's: pre-gain 0 dB, release 0.1 s, sustain 0.02 s, attack 0.002 s; the game's Voice limiter sets
    /// the ceiling to -1 dB. In the original the limiter runs on the Voice bus (the sum of all voice lines); in Unity each
    /// Voice-routed source runs its own copy, which is the same while one line plays at a time.
    /// </remarks>
    public sealed class AxHardLimiter
    {
        private const float Attack = 0.002f;
        private readonly float _sampleRate, _ceilingDb, _preGainDb, _release;
        private readonly float[] _left, _right, _buckets;
        private readonly int _gainSamplesToStore, _gainBucketSize;
        private int _sampleCursor, _gainBucketCursor;
        private float _releaseFactor, _attackFactor, _gain = 1f, _gainTarget = 1f;

        /// <summary>The original's <c>instantiate()</c> at <paramref name="sampleRate"/> (the output mix rate).</summary>
        public AxHardLimiter(float sampleRate, float ceilingDb, float preGainDb = 0f, float release = 0.1f, float sustain = 0.02f)
        {
            _sampleRate = sampleRate; _ceilingDb = ceilingDb; _preGainDb = preGainDb; _release = release;
            int delay = (int)Math.Ceiling(sampleRate * Attack) + 1;
            _left = new float[delay]; _right = new float[delay];
            _gainSamplesToStore = (int)Math.Ceiling(sampleRate * (Attack + sustain) + 1);
            _gainBucketSize = (int)(sampleRate * Attack);
            int buckets = 0;
            for (int i = 0; i < _gainSamplesToStore; i += _gainBucketSize) buckets++;
            _buckets = new float[buckets];
            for (int i = 0; i < buckets; i++) _buckets[i] = 1f;
        }

        /// <summary>Limits <paramref name="frames"/> stereo frames of <paramref name="data"/> (interleaved L, R) in place.</summary>
        public void Process(float[] data, int frames)
        {
            float ceiling = AxDb.ToLinear(_ceilingDb);
            float preGain = AxDb.ToLinear(_preGainDb);
            for (int i = 0; i < frames; i++)
            {
                float sl = data[2 * i] * preGain, sr = data[2 * i + 1] * preGain;
                float largest = Math.Max(Math.Abs(sl), Math.Abs(sr));
                _releaseFactor = (float)Math.Max(0.0, _releaseFactor - 1.0 / _sampleRate);
                _releaseFactor = Math.Min(_releaseFactor, _release);
                if (_releaseFactor > 0.0) _gain = Lerp(_gainTarget, 1f, 1f - _releaseFactor / _release);
                if (largest * _gain > ceiling)
                {
                    _gainTarget = ceiling / largest;
                    _releaseFactor = _release;
                    _attackFactor = Attack;
                }
                _attackFactor = Math.Max(0f, _attackFactor - 1f / _sampleRate);
                if (_attackFactor > 0.0) _gain = Lerp(_gainTarget, _gain, 1f - _attackFactor / Attack);
                int bucket = _gainBucketCursor / _gainBucketSize;
                if (_gainBucketCursor % _gainBucketSize == 0) _buckets[bucket] = 1f;
                _buckets[bucket] = Math.Min(_buckets[bucket], _gain);
                _gainBucketCursor = (_gainBucketCursor + 1) % _gainSamplesToStore;
                for (int j = 0; j < _buckets.Length; j++) _gain = Math.Min(_gain, _buckets[j]);
                // The output is the sample stored attack-time ago (look-ahead), times the current gain.
                float dl = _left[_sampleCursor], dr = _right[_sampleCursor];
                _left[_sampleCursor] = sl; _right[_sampleCursor] = sr;
                _sampleCursor = (_sampleCursor + 1) % _left.Length;
                data[2 * i] = dl * _gain;
                data[2 * i + 1] = dr * _gain;
            }
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }

    /// <summary>
    /// <c>AudioStreamPlayer2D::_update_panning</c> without an <c>AudioListener2D</c> (the game has none): the listener
    /// is the centre of the screen, loudness falls with distance and pan follows the screen x offset.
    /// </summary>
    public static class AxAudioPanning2D
    {
        /// <summary>The original's default <c>audio/general/2d_panning_strength</c>.</summary>
        public const float GlobalPanningStrength = 0.5f;

        /// <summary>
        /// Left and right gains for a 2D player, or (0, 0) when it is farther than <paramref name="maxDistance"/>.
        /// <paramref name="screenCenterGlobal"/> is the canvas point at the screen centre, <paramref name="screenX"/>
        /// the player's x on screen in pixels minus half the screen width, <paramref name="screenWidth"/> the visible
        /// width in pixels.
        /// </summary>
        public static (float left, float right) Gains(float globalX, float globalY, float screenCenterGlobalX, float screenCenterGlobalY,
            float screenX, float screenWidth, float maxDistance, float attenuation, float volumeDb, float panningStrength = 1f)
        {
            float dx = globalX - screenCenterGlobalX, dy = globalY - screenCenterGlobalY;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist > maxDistance) return (0f, 0f);
            float multiplier = (float)Math.Pow(1.0f - dist / maxDistance, attenuation);
            multiplier *= AxDb.ToLinear(volumeDb);
            float pan = screenX / screenWidth;
            pan = Math.Clamp(pan, -1f, 1f);
            pan *= panningStrength * GlobalPanningStrength * 0.5f;
            pan = (float)Math.Clamp(pan + 0.5, 0.0, 1.0);
            return ((1f - pan) * multiplier, pan * multiplier);
        }
    }
}
