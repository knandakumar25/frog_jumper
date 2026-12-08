using System;
using System.Collections.Generic;

namespace AxiomForce.Compat
{
    /// <summary>
    /// The engine-free logic of the original's <c>AudioStreamPlayer</c> and <c>AudioStreamPlayer2D</c>
    /// (<c>AudioStreamPlayerInternal</c> plus the two node classes): playbacks, <c>playing</c>, the playback position,
    /// <c>stream_paused</c>, polyphony and when <c>finished</c> fires. The Unity components wrap one of these.
    /// </summary>
    /// <remarks>
    /// <para>Ported from the original engine <c>scene/audio/audio_stream_player_internal.cpp</c>,
    /// <c>scene/audio/audio_stream_player.cpp</c> and <c>scene/2d/audio_stream_player_2d.cpp</c>.</para>
    /// <para>Two timing rules matter for parity (measured in the p5_audio recording):</para>
    /// <list type="bullet">
    /// <item><c>AudioStreamPlayer</c> starts its playback inside <see cref="Play"/> and checks for the end (emitting
    /// <c>finished</c>) in its internal <i>idle</i> process (<see cref="Process"/>).</item>
    /// <item><c>AudioStreamPlayer2D</c> only records the request in <see cref="Play"/>; the playback starts in the
    /// player's next internal <i>physics</i> process (<see cref="InternalPhysicsProcess2D"/>), where the end check also
    /// runs. Until then <see cref="IsPlaying"/> is true and the position is the requested start.</item>
    /// </list>
    /// <para>The original iterates a copy of each processing list, so a player whose processing is switched on during a step
    /// is first processed in the next step. <see cref="ProcessEnabled"/> tells the driver which players to include
    /// when it takes its copy. 2D panning (volume by distance) is computed by the Unity layer, not here.</para>
    /// </remarks>
    public sealed class AxAudioPlayerState
    {
        private readonly AxAudioServer _server;
        private readonly List<AxAudioPlayback> _playbacks = new();
        private bool _active;
        private float _pitchScale = 1f;
        private int _maxPolyphony = 1;

        // AudioStreamPlayer2D's deferred start: the playback made by play() and its start time (-1 = none).
        private AxAudioPlayback? _setPlayback;
        private float _setPlay = -1f;

        /// <summary>Creates the logic for a plain player (<paramref name="physical"/> false) or a 2D player (true).</summary>
        public AxAudioPlayerState(AxAudioServer server, bool physical)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            Physical = physical;
        }

        /// <summary>True for <c>AudioStreamPlayer2D</c> (processes in the physics step, starts playback deferred).</summary>
        public readonly bool Physical;

        /// <summary>Raised when a playback ended by itself (the original's <c>finished</c> signal); not raised by <see cref="Stop"/>.</summary>
        public event Action? Finished;

        /// <summary>The stream to play. Setting it stops the player, as in the original.</summary>
        public AxAudioStreamInfo? Stream
        {
            get => _stream;
            set { Stop(); _stream = value; }
        }
        private AxAudioStreamInfo? _stream;

        /// <summary><c>volume_db</c>. Used by the Unity layer for loudness only; it never affects timing.</summary>
        public float VolumeDb;

        /// <summary><c>bus</c> name.</summary>
        public string Bus = "Master";

        /// <summary><c>autoplay</c>: <see cref="EnterTree"/> calls <see cref="Play"/>.</summary>
        public bool Autoplay;

        /// <summary><c>pitch_scale</c>; changing it updates running playbacks. Values of 0 or below are ignored (the original errors).</summary>
        public float PitchScale
        {
            get => _pitchScale;
            set
            {
                if (value <= 0f) return;
                _pitchScale = value;
                foreach (var pb in _playbacks) _server.SetPlaybackPitchScale(pb, value);
            }
        }

        /// <summary><c>max_polyphony</c> (default 1); values below 1 are ignored.</summary>
        public int MaxPolyphony
        {
            get => _maxPolyphony;
            set { if (value > 0) _maxPolyphony = value; }
        }

        /// <summary>Whether the player's internal process (idle step, or physics step for 2D) is switched on.</summary>
        public bool ProcessEnabled { get; private set; }

        /// <summary>The player's playbacks, oldest first.</summary>
        public IReadOnlyList<AxAudioPlayback> Playbacks => _playbacks;

        /// <summary>The original's <c>is_playing()</c> (the <c>playing</c> property).</summary>
        public bool IsPlaying
        {
            get
            {
                if (Physical && _setPlay >= 0f) return true;   // play() was called, no playback exists yet
                foreach (var pb in _playbacks) if (_server.IsPlaybackActive(pb)) return true;
                return false;
            }
        }

        /// <summary>The original's <c>get_playback_position()</c> (float seconds): the newest playback's position.</summary>
        public float GetPlaybackPosition()
        {
            if (Physical && _setPlay >= 0f) return _setPlay;
            return _playbacks.Count > 0 ? _server.GetPlaybackPosition(_playbacks[_playbacks.Count - 1]) : 0f;
        }

        /// <summary><c>stream_paused</c>: pauses or resumes every playback (a paused player reports <see cref="IsPlaying"/> false).</summary>
        public bool StreamPaused
        {
            get => _playbacks.Count > 0 && _server.IsPlaybackPaused(_playbacks[0]);
            set { foreach (var pb in _playbacks) _server.SetPlaybackPaused(pb, value); }
        }

        /// <summary>
        /// The original's <c>play(from_position)</c>. A plain player starts the playback now; a 2D player starts it in its
        /// next <see cref="InternalPhysicsProcess2D"/>. Returns the new playback, or null when there is no stream.
        /// </summary>
        public AxAudioPlayback? Play(float fromPosition = 0f)
        {
            if (_stream == null) return null;
            // None of the game's streams is monophonic, so a playing player is not stopped first.
            var playback = new AxAudioPlayback(_stream);
            _playbacks.Add(playback);
            _active = true;
            ProcessEnabled = true;
            if (Physical)
            {
                _setPlayback = playback;
                _setPlay = fromPosition;
            }
            else
            {
                _server.StartPlayback(playback, fromPosition, _pitchScale);
                EnsurePlaybackLimit();
            }
            return playback;
        }

        /// <summary>The original's <c>stop()</c>: every playback fades out to deletion; no <see cref="Finished"/>.</summary>
        public void Stop()
        {
            if (Physical) _setPlay = -1f;
            foreach (var pb in _playbacks) _server.StopPlayback(pb);
            _playbacks.Clear();
            _active = false;
            ProcessEnabled = false;
        }

        /// <summary>The original's <c>seek(seconds)</c>: restarts a playing player at <paramref name="seconds"/>.</summary>
        public void Seek(float seconds)
        {
            if (!IsPlaying) return;
            Stop();
            Play(seconds);
        }

        /// <summary>NOTIFICATION_ENTER_TREE: autoplay (the player can process, so it is not paused).</summary>
        public void EnterTree()
        {
            if (Autoplay) Play(0f);
            StreamPaused = false;
        }

        /// <summary>NOTIFICATION_EXIT_TREE: pauses the playbacks.</summary>
        public void ExitTree() => StreamPaused = true;

        /// <summary>
        /// The internal process: drops playbacks that are neither active nor paused and, if any were dropped, raises
        /// <see cref="Finished"/>. A plain player runs this every idle step while <see cref="ProcessEnabled"/>.
        /// </summary>
        public void Process()
        {
            List<AxAudioPlayback>? remove = null;
            foreach (var pb in _playbacks)
                if (!_server.IsPlaybackActive(pb) && !_server.IsPlaybackPaused(pb)) (remove ??= new()).Add(pb);
            if (remove == null) return;
            foreach (var pb in remove) _playbacks.Remove(pb);
            if (_playbacks.Count == 0)
            {
                _active = false;
                ProcessEnabled = false;
            }
            Finished?.Invoke();
        }

        /// <summary>
        /// <c>AudioStreamPlayer2D</c>'s NOTIFICATION_INTERNAL_PHYSICS_PROCESS: starts a pending playback, runs the end
        /// check, and enforces the polyphony limit. The Unity layer updates panning just before calling this.
        /// </summary>
        public void InternalPhysicsProcess2D()
        {
            if (_setPlayback != null && _setPlay >= 0f)
            {
                _active = true;
                _server.StartPlayback(_setPlayback, _setPlay, _pitchScale);
                _setPlayback = null;
                _setPlay = -1f;
            }
            if (_playbacks.Count > 0 && _active) Process();
            EnsurePlaybackLimit();
        }

        /// <summary>Stops the oldest playbacks beyond <see cref="MaxPolyphony"/>.</summary>
        private void EnsurePlaybackLimit()
        {
            while (_playbacks.Count > _maxPolyphony)
            {
                _server.StopPlayback(_playbacks[0]);
                _playbacks.RemoveAt(0);
            }
        }
    }
}
