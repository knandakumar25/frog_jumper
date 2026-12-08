using System;
using System.Collections.Generic;

namespace AxiomForce.Compat
{
    /// <summary>Which the original playback class a stream uses; each counts frames and ends or loops slightly differently.</summary>
    public enum AxAudioStreamKind
    {
        /// <summary><c>AudioStreamMP3</c> (dr_mp3): ends or loops when a read finds no frame left.</summary>
        Mp3,
        /// <summary><c>AudioStreamWAV</c>, loop disabled (the only mode the game uses).</summary>
        Wav,
        /// <summary><c>AudioStreamOggVorbis</c>: ends or loops as soon as the last decoded frame is consumed.</summary>
        Ogg,
    }

    /// <summary>
    /// What the timing model needs to know about an audio stream: its kind, sample rate, length in frames as the original
    /// plays it, and whether it loops. No sample data: the model only counts frames.
    /// </summary>
    /// <remarks>
    /// For MP3 files with a gapless tag the length is the trimmed length (<c>AxAudioTrim</c>), which is what the original
    /// decodes; for every other file it is the clip's sample count. Loop and loop offset are properties of the stream
    /// resource in the original (shared by every player of the same resource), so a caller that sets <see cref="Loop"/>
    /// changes it for all players using this object, as in the original.
    /// </remarks>
    public sealed class AxAudioStreamInfo
    {
        /// <summary>Playback class.</summary>
        public AxAudioStreamKind Kind;
        /// <summary>Frames per second of the file (its own rate, not the mix rate).</summary>
        public int SampleRate;
        /// <summary>Frames the original plays from start to end.</summary>
        public long LengthFrames;
        /// <summary>The stream's <c>loop</c> property (MP3 and OGG; WAV loop modes are not ported).</summary>
        public bool Loop;
        /// <summary>The stream's <c>loop_offset</c> in seconds (MP3 and OGG).</summary>
        public double LoopOffset;

        /// <summary>The original's <c>get_length()</c>: length in seconds.</summary>
        public double LengthSeconds => SampleRate > 0 ? LengthFrames / (double)SampleRate : 0.0;
    }

    /// <summary>
    /// One playing instance of a stream (the original's <c>AudioStreamPlayback</c> subclasses with
    /// <c>AudioStreamPlaybackResampled</c>), reduced to the counts that decide timing: how many source frames have been
    /// read, where the 16.16 fixed-point resampler is, and whether the stream is still active.
    /// </summary>
    /// <remarks>
    /// <para>Ported from the original engine: <c>servers/audio/audio_stream.cpp</c> (<c>begin_resample</c>, <c>mix</c>),
    /// <c>modules/mp3/audio_stream_mp3.cpp</c>, <c>scene/resources/audio_stream_wav.cpp</c> and
    /// <c>modules/vorbis/audio_stream_ogg_vorbis.cpp</c> (<c>start</c>, <c>seek</c>, <c>_mix_internal</c>,
    /// <c>get_playback_position</c>). Decoding is replaced by counting: a read of N frames returns
    /// <c>min(N, frames left)</c>, which is what the decoders return. Beat-based looping (bpm) is not used by the game
    /// and not ported; neither are WAV loop modes or IMA-ADPCM/QOA seeking.</para>
    /// <para>The position the original reports is frames read so far (in 128-frame chunks) over the file rate, so it runs
    /// up to 128 frames ahead of what has been heard. That is the original's behaviour and is kept.</para>
    /// </remarks>
    public sealed class AxAudioPlayback
    {
        private const int FpBits = 16;
        private const long FpLen = 1L << FpBits;
        /// <summary>Frames per resampler read (the original's <c>INTERNAL_BUFFER_LEN</c>).</summary>
        public const int InternalBufferLen = 128;
        private const int CubicInterpHistory = 4;

        /// <summary>The stream this playback reads.</summary>
        public readonly AxAudioStreamInfo Stream;

        private ulong _mixOffset;
        private uint _internalBufferEnd = uint.MaxValue;   // The original's `unsigned int internal_buffer_end = -1`
        private long _framesMixed;                        // MP3/OGG frames_mixed, WAV offset
        private bool _active;

        /// <summary>Times the stream looped (the original's <c>get_loop_count</c>).</summary>
        public int Loops { get; private set; }

        /// <summary>Creates a stopped playback of <paramref name="stream"/>.</summary>
        public AxAudioPlayback(AxAudioStreamInfo stream) { Stream = stream ?? throw new ArgumentNullException(nameof(stream)); }

        /// <summary>The original's <c>is_playing()</c> on the playback: false once the stream has run out or was stopped.</summary>
        public bool IsPlaying => _active;

        /// <summary>The source frame <see cref="Start"/> sought to, before the first chunk was read (where the sound begins).</summary>
        public long StartFrame { get; private set; }

        /// <summary>Source frames read so far (the numerator of <see cref="PlaybackPosition"/>).</summary>
        public long FramesMixed => _framesMixed;

        /// <summary>The original's <c>get_playback_position()</c>: frames read over the file rate, in seconds (double).</summary>
        public double PlaybackPosition => _framesMixed / (double)Stream.SampleRate;

        /// <summary>The original's <c>start(from)</c>: seeks, resets the loop count and pre-reads the first 128 frames.</summary>
        public void Start(double fromSeconds)
        {
            switch (Stream.Kind)
            {
                case AxAudioStreamKind.Wav:
                    Seek(fromSeconds);
                    _active = true;
                    break;
                default:
                    // MP3 and OGG set active first: their seek does nothing on an inactive playback.
                    _active = true;
                    Seek(fromSeconds);
                    Loops = 0;
                    break;
            }
            StartFrame = _framesMixed;
            BeginResample();
        }

        /// <summary>The original's <c>stop()</c> on the playback.</summary>
        public void Stop() => _active = false;

        /// <summary>The original's <c>seek(time)</c> for the stream's kind.</summary>
        public void Seek(double seconds)
        {
            if (Stream.Kind == AxAudioStreamKind.Wav)
            {
                double max = Stream.LengthSeconds;
                if (seconds < 0) seconds = 0;
                else if (seconds >= max) seconds = max - 0.001;
                _framesMixed = (long)(seconds * Stream.SampleRate);
                return;
            }
            if (!_active) return;
            if (seconds >= Stream.LengthSeconds) seconds = 0;
            // MP3: uint32_t(sample_rate * p_time); OGG: uint32_t(get_sampling_rate() * p_time). Same value.
            _framesMixed = (uint)(Stream.SampleRate * seconds);
        }

        /// <summary>The original's <c>begin_resample()</c>: clears history and reads the first chunk; the read count is ignored.</summary>
        private void BeginResample()
        {
            MixInternal(InternalBufferLen);
            _mixOffset = 0;
        }

        /// <summary>
        /// The original's <c>AudioStreamPlaybackResampled::mix</c> for <paramref name="frames"/> output frames at
        /// <paramref name="targetRate"/>: steps the fixed-point offset, reads a new 128-frame chunk whenever it passes
        /// the end of the internal buffer, and returns how many output frames had source data (fewer than
        /// <paramref name="frames"/> means the stream ended inside this call).
        /// </summary>
        public int Mix(int frames, float rateScale, float targetRate, float speedScale = 1f)
        {
            // uint64_t(((rate * rate_scale * speed) / double(target_rate)) * double(FP_LEN)); the product is float.
            float product = (float)((float)((float)Stream.SampleRate * rateScale) * speedScale);
            ulong increment = (ulong)(product / (double)targetRate * (double)FpLen);
            int total = -1;
            int i;
            for (i = 0; i < frames; i++)
            {
                uint idx = (uint)(CubicInterpHistory + (uint)(_mixOffset >> FpBits));
                if (idx >= _internalBufferEnd && total == -1) total = i;
                _mixOffset += increment;
                while ((_mixOffset >> FpBits) >= InternalBufferLen)
                {
                    int got = MixInternal(InternalBufferLen);
                    _internalBufferEnd = got != InternalBufferLen ? (uint)got : uint.MaxValue;
                    _mixOffset -= (ulong)InternalBufferLen << FpBits;
                }
            }
            if (total == -1 && i == frames) total = frames;
            return total;
        }

        /// <summary>Reads up to <paramref name="frames"/> source frames with the stream kind's end and loop rules; returns the count read.</summary>
        private int MixInternal(int frames)
        {
            if (!_active) return 0;
            long length = Stream.LengthFrames;
            int todo = frames;
            switch (Stream.Kind)
            {
                case AxAudioStreamKind.Mp3:
                {
                    // dr_mp3 is read one frame at a time; reaching the end is noticed only by a read that gets nothing.
                    int mixedThisStep = frames;
                    while (todo > 0 && _active)
                    {
                        long left = length - _framesMixed;
                        if (left > 0)
                        {
                            int take = (int)Math.Min(left, todo);
                            _framesMixed += take;
                            todo -= take;
                        }
                        else if (Stream.Loop && length > 0)
                        {
                            Seek(Stream.LoopOffset);
                            Loops++;
                        }
                        else
                        {
                            mixedThisStep = frames - todo;
                            _active = false;
                            todo = 0;
                        }
                    }
                    return mixedThisStep;
                }
                case AxAudioStreamKind.Wav:
                {
                    while (todo > 0)
                    {
                        if (_framesMixed >= length) { _active = false; break; }
                        // aux = (end_limit - offset) / increment + 1, with end_limit = len - 1 and increment 1.
                        long target = Math.Min(length - _framesMixed, todo);
                        if (target <= 0) { _active = false; break; }
                        todo -= (int)target;
                        _framesMixed += target;
                    }
                    return frames - todo;
                }
                default:   // Ogg
                {
                    while (todo > 0 && _active)
                    {
                        int mixed = (int)Math.Min(Math.Max(0, length - _framesMixed), todo);
                        todo -= mixed;
                        _framesMixed += mixed;
                        // No packets and no samples left: the whole stream has been decoded.
                        if (_framesMixed >= length)
                        {
                            if (Stream.Loop && (mixed > 0 || length > 0)) { Seek(Stream.LoopOffset); Loops++; }
                            else _active = false;
                        }
                    }
                    return frames - todo;
                }
            }
        }
    }

    /// <summary>
    /// The original's <c>AudioServer</c> as far as timing goes: the playback list with its states, and the mixer that runs
    /// 512-frame steps when the driver asks for frames. In Unity it is driven by the game's ticks (Movie Maker's rule:
    /// <see cref="MixRate"/> / <see cref="Fps"/> frames after each drawn frame), so playback timing is the same on every
    /// run, as in the original recordings.
    /// </summary>
    /// <remarks>
    /// <para>Ported from the original engine <c>servers/audio/audio_server.cpp</c>: <c>_driver_process</c> (the
    /// <c>to_mix</c> carry-over between calls), <c>_mix_step</c> (per playback: skip PAUSED, mix
    /// <see cref="BufferSize"/> frames, a short mix means AWAITING_DELETION, then delete or finish pausing),
    /// <c>start_playback_stream</c>, <c>stop_playback_stream</c>, <c>set_playback_paused</c>,
    /// <c>is_playback_active</c>, <c>is_playback_paused</c> and <c>get_playback_position</c>. Bus mixing, effects and
    /// the sample data are not here; the Unity layer plays the actual sound.</para>
    /// <para>The original recordings run in Movie Maker mode at 60 fps, whose audio mix rate is 48000 Hz
    /// (<c>editor/movie_writer/mix_rate</c>), so 800 frames are mixed after every frame. Those are the defaults.</para>
    /// </remarks>
    public sealed class AxAudioServer
    {
        /// <summary>Frames per mix step (the original's hard-coded <c>buffer_size</c>).</summary>
        public const int BufferSize = 512;

        /// <summary>The original's <c>AudioStreamPlaybackListNode::PlaybackState</c>.</summary>
        public enum PlaybackState { Paused, Playing, FadeOutToPause, FadeOutToDeletion, AwaitingDeletion }

        private sealed class Node
        {
            public AxAudioPlayback Playback = null!;
            public PlaybackState State;
            public float PitchScale;
        }

        private readonly List<Node> _list = new();
        private int _toMix;

        /// <summary>Mix rate in Hz (Movie Maker's 48000).</summary>
        public int MixRate = 48000;
        /// <summary>Frames per second the driver mixes for (Movie Maker's 60).</summary>
        public int Fps = 60;
        /// <summary>The original's <c>playback_speed_scale</c> (1 unless the game changes it).</summary>
        public float PlaybackSpeedScale = 1f;

        /// <summary>The original's <c>mix_count</c>: driver calls so far.</summary>
        public ulong MixCount { get; private set; }

        /// <summary>Frames already mixed but not yet handed to the driver (the original's <c>to_mix</c>, 0 to 511).</summary>
        public int ToMix { get => _toMix; set => _toMix = value; }

        /// <summary>Number of playbacks in the list (any state).</summary>
        public int PlaybackCount => _list.Count;

        /// <summary>The original's <c>start_playback_stream</c>: starts the playback at <paramref name="fromSeconds"/> and adds it as PLAYING.</summary>
        public void StartPlayback(AxAudioPlayback playback, double fromSeconds, float pitchScale)
        {
            playback.Start(fromSeconds);
            _list.Add(new Node { Playback = playback, State = PlaybackState.Playing, PitchScale = pitchScale });
        }

        /// <summary>The original's <c>stop_playback_stream</c>: fades out to deletion (still mixed once more, then removed).</summary>
        public void StopPlayback(AxAudioPlayback playback)
        {
            if (!playback.IsPlaying) playback.Stop();
            var node = Find(playback);
            if (node == null || node.State == PlaybackState.AwaitingDeletion) return;
            node.State = PlaybackState.FadeOutToDeletion;
        }

        /// <summary>The original's <c>set_playback_paused</c>.</summary>
        public void SetPlaybackPaused(AxAudioPlayback playback, bool paused)
        {
            var node = Find(playback);
            if (node == null) return;
            if (!paused && node.State == PlaybackState.Playing) return;
            if (paused && (node.State == PlaybackState.Paused || node.State == PlaybackState.FadeOutToPause)) return;
            node.State = paused ? PlaybackState.FadeOutToPause : PlaybackState.Playing;
        }

        /// <summary>The original's <c>set_playback_pitch_scale</c>.</summary>
        public void SetPlaybackPitchScale(AxAudioPlayback playback, float pitchScale)
        {
            var node = Find(playback);
            if (node != null) node.PitchScale = pitchScale;
        }

        /// <summary>The original's <c>is_playback_active</c>: in the list and PLAYING.</summary>
        public bool IsPlaybackActive(AxAudioPlayback playback) => Find(playback)?.State == PlaybackState.Playing;

        /// <summary>The original's <c>is_playback_paused</c>: in the list and PAUSED or fading out to pause.</summary>
        public bool IsPlaybackPaused(AxAudioPlayback playback)
        {
            var s = Find(playback)?.State;
            return s == PlaybackState.Paused || s == PlaybackState.FadeOutToPause;
        }

        /// <summary>The playback's state, or null once it has been removed from the list.</summary>
        public PlaybackState? GetState(AxAudioPlayback playback) => Find(playback)?.State;

        /// <summary>The original's <c>get_playback_position</c>: the playback's position as a float, or 0 once it has been removed.</summary>
        public float GetPlaybackPosition(AxAudioPlayback playback)
        {
            var node = Find(playback);
            return node == null ? 0f : (float)node.Playback.PlaybackPosition;
        }

        /// <summary>Removes every playback and resets the carry-over and mix count (a new run or a test).</summary>
        public void Reset(int toMix = 0)
        {
            _list.Clear();
            _toMix = toMix;
            MixCount = 0;
        }

        /// <summary>
        /// Movie Maker's per-frame audio step (<c>AudioDriverDummy::mix_audio(mix_rate / fps)</c> into
        /// <c>_driver_process</c>): hands out <c>MixRate / Fps</c> frames, running a 512-frame mix step whenever the
        /// carried-over frames run out. Call once per drawn frame, after the frame's game logic.
        /// </summary>
        public void MixFrame() => DriverProcess(MixRate / Fps);

        /// <summary>The original's <c>_driver_process(frames)</c> without the sample copy.</summary>
        public void DriverProcess(int frames)
        {
            MixCount++;
            int todo = frames;
            while (todo > 0)
            {
                if (_toMix == 0) MixStep();
                int toCopy = Math.Min(_toMix, todo);
                todo -= toCopy;
                _toMix -= toCopy;
            }
        }

        /// <summary>The original's <c>_mix_step</c> for the playback list: mix, mark finished ones, delete or pause.</summary>
        private void MixStep()
        {
            _toMix = BufferSize;
            for (int n = 0; n < _list.Count; n++)
            {
                var node = _list[n];
                if (node.State == PlaybackState.Paused) continue;
                int mixed = node.Playback.Mix(BufferSize, node.PitchScale, MixRate, PlaybackSpeedScale);
                if (mixed != BufferSize) node.State = PlaybackState.AwaitingDeletion;
                switch (node.State)
                {
                    case PlaybackState.AwaitingDeletion:
                    case PlaybackState.FadeOutToDeletion:
                        _list.RemoveAt(n);
                        n--;
                        break;
                    case PlaybackState.FadeOutToPause:
                        node.State = PlaybackState.Paused;
                        break;
                }
            }
        }

        private Node? Find(AxAudioPlayback playback)
        {
            foreach (var node in _list) if (ReferenceEquals(node.Playback, playback)) return node;
            return null;
        }
    }
}
