using System;
using System.Collections.Generic;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_audio.tscn</c> (Phase 5f): every audio feature the game uses, played on a
    /// fixed schedule, with <c>playing</c> and the playback position logged each tick. The runner adds the recorder's
    /// audio_start and audio_stop events.
    /// </summary>
    /// <remarks>
    /// <para>The players, their order and the schedule are those of <c>p5_audio.gd</c>. Audio is stepped by hand:
    /// <see cref="Tick"/> takes the copy of the 2D physics list, runs the schedule and the logging (the scene script,
    /// first in the tree), then runs the 2D players' physics process; <see cref="AfterTrace"/> runs the idle step and
    /// mixes one Movie Maker frame (800 frames at 48 kHz).</para>
    /// <para>The mix carry-over at the start is <see cref="StartToMix"/>: in the Godot run between 224 and 255 frames
    /// of the current 512-frame mix step were still unused when the scene began (every value in that range gives exactly
    /// the recorded events; 240 is the middle). It comes from how many frames Godot had drawn before, not from the scene. The scene's build
    /// frame is mixed once before tick 0, which is why the autoplaying player already shows 1024 frames at tick 0.</para>
    /// <para>The run is silent (<see cref="GodotAudio.Audible"/> off) and the previous audio settings come back when
    /// the root is destroyed.</para>
    /// </remarks>
    public sealed class AudioParityScene : IParityScene, IParityPostTrace
    {
        /// <summary>Frames of the current mix step left over when the Godot scene started (see the remarks).</summary>
        public const int StartToMix = 240;

        private const string A = "res://assets/";
        private readonly List<ParityEvent> _events = new();
        private readonly List<string> _order = new();
        private readonly Dictionary<string, GodotAudioStreamPlayerBase> _players = new();
        private readonly Dictionary<string, bool> _wasPlaying = new();
        private int _againLeft = 3;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the players in <c>p5_audio.gd</c>'s order, enters them into the tree, and mixes the build frame.</summary>
        public AudioParityScene()
        {
            Root = new GameObject("P5Audio");
            Root.SetActive(false);
            var restore = Root.AddComponent<AudioSettingsRestore>();
            restore.DriveFromUpdate = GodotAudio.DriveFromUpdate;
            restore.Audible = GodotAudio.Audible;
            GodotAudio.DriveFromUpdate = false;
            GodotAudio.Audible = false;
            GodotAudio.Reset(StartToMix);
            GodotAudio.ResetBuses();
            GodotAudioStream.ClearCache();

            var cam = new GameObject("Camera");
            cam.transform.SetParent(Root.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = cam.AddComponent<Camera>();

            Add<GodotAudioStreamPlayer>("Coin", A + "music/retro-coin-1-236677.mp3", "SFX", -6f);
            Add<GodotAudioStreamPlayer>("Tagged", A + "audio/english/m02.event.a0cc5d89538f.mp3", "Voice", 0f);
            Add<GodotAudioStreamPlayer>("Thai", A + "speech/AXIOM-7/thai/AXIOM-7-8.mp3", "Voice", -3f);
            Add<GodotAudioStreamPlayer>("Ogg", A + "audio/names/scanner_live.ogg", "SFX", 0f);
            Add<GodotAudioStreamPlayer>("Wav", A + "audio/sfx/katana_slash.wav", "SFX", -2f);
            Add<GodotAudioStreamPlayer>("Pitch", A + "music/retro-coin-1-236677.mp3", "SFX", 0f).PitchScale = 1.5f;
            Add<GodotAudioStreamPlayer>("From", A + "music/retro-coin-1-236677.mp3", "SFX", 0f);
            Add<GodotAudioStreamPlayer>("Paused", A + "audio/sfx/blade_clash.wav", "SFX", 0f);
            var loop = Load(A + "audio/names/scanner_warning.ogg").Duplicate();
            loop.Loop = true;
            Add<GodotAudioStreamPlayer>("Loop", "", "Music", -8f, loop);
            Add<GodotAudioStreamPlayer>("Again", A + "audio/sfx/shield_hit.wav", "SFX", 0f).Finished += OnAgainFinished;
            Add<GodotAudioStreamPlayer>("Tone", "", "SFX", -4f, MakeTone(600.0, 900.0, 0.08, 0.3));
            var spatial = Add<GodotAudioStreamPlayer2D>("Spatial", A + "music/retro-coin-1-236677.mp3", "SFX", -16f);
            spatial.transform.localPosition = GodotSpace.ToUnity(new Vector2(500f, 300f));
            spatial.MaxDistance = 1200f;
            Add<GodotAudioStreamPlayer>("Arcade", A + "music/arcade-game-jump-epic-stock-media-1-00-00.mp3", "Music", 0f);
            Add<GodotAudioStreamPlayer>("Autoplay", A + "audio/sfx/blade_dash.wav", "Music", -10f).Autoplay = true;

            Root.SetActive(true);   // enter tree: Autoplay starts
            GodotAudio.MixFrame();  // the frame that built the scene is mixed before tick 0
        }

        /// <summary>The schedule and the per-tick log (the scene script), then the 2D players' physics process.</summary>
        public void Tick(int t)
        {
            var physics = GodotAudio.SnapshotPhysics();
            switch (t)
            {
                case 2: _players["Coin"].Play(); break;
                case 4: _players["Ogg"].Play(); break;
                case 6: _players["Wav"].Play(); break;
                case 9: _players["Wav"].Play(); break;   // restart while playing
                case 10: _players["Tagged"].Play(); break;
                case 20: _players["Thai"].Play(); break;
                case 30: _players["Pitch"].Play(); break;
                case 40: _players["From"].Play(0.1f); break;
                case 50: _players["Paused"].Play(); break;
                case 55: _players["Paused"].StreamPaused = true; break;
                case 70: _players["Paused"].StreamPaused = false; break;
                case 80: _players["Loop"].Play(); break;
                case 90: _players["Again"].Play(); break;
                case 100: _players["Tone"].Play(); break;
                case 103: _players["Tone"].Play(); break;
                case 110: _players["Spatial"].Play(); break;
                case 120: _players["Thai"].Stop(); break;
                case 130: _players["Arcade"].Play(); break;
                case 200: _players["Loop"].Stop(); break;
            }
            foreach (var n in _order)
            {
                var p = _players[n];
                bool playing = p.Playing;
                if (playing || _wasPlaying[n])
                {
                    double pos = p.GetPlaybackPosition();
                    var e = new ParityEvent { Type = "audio_tick" };
                    e.Fields["node"] = n;
                    e.Fields["playing"] = playing;
                    e.Fields["us"] = (int)Math.Round(pos * 1000000.0, MidpointRounding.AwayFromZero);
                    _events.Add(e);
                }
                _wasPlaying[n] = playing;
            }
            GodotAudio.RunPhysics(physics);
        }

        /// <summary>Godot's idle step (plain players' end checks), then the frame's mix.</summary>
        public void AfterTrace(int tick)
        {
            GodotAudio.IdleStep();
            GodotAudio.MixFrame();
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

        /// <summary>Adds one player under the root with its stream, bus and volume, and logs its finished signal.</summary>
        private T Add<T>(string name, string path, string bus, float db, GodotAudioStream? stream = null) where T : GodotAudioStreamPlayerBase
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            var p = go.AddComponent<T>();
            p.Stream = stream ?? Load(path);
            p.Bus = bus;
            p.VolumeDb = db;
            p.Finished += () =>
            {
                var e = new ParityEvent { Type = "audio_finished" };
                e.Fields["node"] = name;
                _events.Add(e);
            };
            _players[name] = p;
            _order.Add(name);
            _wasPlaying[name] = false;
            return p;
        }

        /// <summary>"Again" plays itself again from its finished signal, as the game loops a track.</summary>
        private void OnAgainFinished()
        {
            if (_againLeft <= 0) return;
            _againLeft--;
            _players["Again"].Play();
        }

        private static GodotAudioStream Load(string path) =>
            GodotAudioStream.Load(path) ?? throw new InvalidOperationException("missing audio " + path);

        /// <summary><c>p5_audio.gd</c>'s <c>_make_tone</c> (UISoundManager.GenerateSynthTone): 44.1 kHz 16-bit mono sweep with a sine envelope.</summary>
        private static GodotAudioStream MakeTone(double startFreq, double endFreq, double seconds, double volume)
        {
            const int rate = 44100;
            int total = (int)(rate * seconds);
            var data = new byte[total * 2];
            double phase = 0.0;
            for (int i = 0; i < total; i++)
            {
                double k = (double)i / total;
                double freq = startFreq + (endFreq - startFreq) * k;
                double env = Math.Sin(k * Math.PI);
                phase += 2.0 * Math.PI * freq / rate;
                int v = (int)Math.Clamp(Math.Sin(phase) * env * volume * 32767.0, -32768.0, 32767.0);
                data[i * 2] = (byte)(v & 0xFF);
                data[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
            }
            return GodotAudioStream.FromPcm16(data, rate, false, "P5AudioTone");
        }

        /// <summary>Puts <see cref="GodotAudio"/>'s drive and sound switches back when the scene root is destroyed.</summary>
        private sealed class AudioSettingsRestore : MonoBehaviour
        {
            public bool DriveFromUpdate = true;
            public bool Audible = true;

            private void OnDestroy()
            {
                GodotAudio.DriveFromUpdate = DriveFromUpdate;
                GodotAudio.Audible = Audible;
                GodotAudio.Reset();
            }
        }
    }
}
