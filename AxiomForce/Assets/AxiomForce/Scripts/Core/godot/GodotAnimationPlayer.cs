using System;

namespace AxiomForce.GodotCompat
{
    /// <summary>How an animation behaves at its last frame (Godot <c>SpriteFrames.LoopMode</c>).</summary>
    public enum GodotLoopMode
    {
        /// <summary>Stop on the last frame and report <c>animation_finished</c>.</summary>
        None,
        /// <summary>Jump back to the first frame.</summary>
        Linear,
        /// <summary>Reverse direction at each end.</summary>
        PingPong,
    }

    /// <summary>The animation data <see cref="GodotAnimationPlayer"/> reads: what Godot's <c>SpriteFrames</c> resource answers.</summary>
    public interface IGodotAnimationSource
    {
        /// <summary>True when an animation with this name exists.</summary>
        bool HasAnimation(string name);

        /// <summary>Number of frames in the animation (0 when it does not exist).</summary>
        int GetFrameCount(string name);

        /// <summary>Frames per second (Godot <c>speed</c>).</summary>
        double GetSpeed(string name);

        /// <summary>The loop behaviour of the animation.</summary>
        GodotLoopMode GetLoopMode(string name);

        /// <summary>Relative duration of one frame (Godot <c>duration</c>; 1.0 is one frame time). 1.0 for a bad index.</summary>
        double GetFrameDuration(string name, int frame);
    }

    /// <summary>
    /// Engine-free port of the timing and state of Godot's <c>AnimatedSprite2D</c>: current animation, frame, progress within
    /// the frame, play, pause and stop, speed scaling, backwards play, looping and the four signals.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 6. Follows Godot 4.7.2 <c>animated_sprite_2d.cpp</c> statement by statement, including the details
    /// scripts can see: <c>set_animation</c> resets the frame (to the last one when playing backwards), <c>play</c> with the
    /// current animation restarts only when it already finished, a frame's duration scales the time it is shown, and
    /// <see cref="Process"/> never loops more than the frame count in one call. The drawing is in
    /// <see cref="GodotAnimatedSprite2D"/>. Signals are C# events raised at the same points as Godot's, in the same order.
    /// </remarks>
    public sealed class GodotAnimationPlayer
    {
        private IGodotAnimationSource? _frames;
        private string _animation = "default";
        private int _frame;
        // Godot stores frame_progress as a 32-bit real_t; the rounding decides on which step a frame boundary falls (10 steps of 0.1
        // leave a sliver of time over, so the frame advances in the same step), so it is kept as a float here too.
        private float _frameProgress;
        private double _customSpeedScale = 1.0;
        private double _frameSpeedScale = 1.0;
        private float _speedScale = 1f;
        private bool _playing;

        /// <summary>Raised when the shown frame changes (Godot <c>frame_changed</c>).</summary>
        public event Action? FrameChanged;

        /// <summary>Raised when the current animation changes (Godot <c>animation_changed</c>).</summary>
        public event Action? AnimationChanged;

        /// <summary>Raised when a non-looping animation reaches its end (Godot <c>animation_finished</c>).</summary>
        public event Action? AnimationFinished;

        /// <summary>Raised each time a looping animation wraps or ping-pongs (Godot <c>animation_looped</c>).</summary>
        public event Action? AnimationLooped;

        /// <summary>Raised when the frames resource is replaced (Godot <c>sprite_frames_changed</c>).</summary>
        public event Action? SpriteFramesChanged;

        /// <summary>Raised whenever something that changes the picture changes (the sprite redraws).</summary>
        public event Action? Redraw;

        /// <summary>The animation data (Godot <c>sprite_frames</c>); setting it stops playback, as Godot does.</summary>
        public IGodotAnimationSource? Frames => _frames;

        /// <summary>The current animation name (Godot <c>animation</c>).</summary>
        public string Animation
        {
            get => _animation;
            set => SetAnimation(value);
        }

        /// <summary>The shown frame (Godot <c>frame</c>). Setting it also resets the progress, to the end when playing backwards.</summary>
        public int Frame
        {
            get => _frame;
            set => SetFrameAndProgress(value, IsNegative(GetPlayingSpeed()) ? 1.0 : 0.0);
        }

        /// <summary>How far through the current frame, 0 to 1 (Godot <c>frame_progress</c>).</summary>
        public double FrameProgress { get => _frameProgress; set => _frameProgress = (float)value; }

        /// <summary>Godot <c>speed_scale</c> (default 1); a negative value plays backwards.</summary>
        public float SpeedScale { get => _speedScale; set => _speedScale = value; }

        /// <summary>True while an animation is playing (Godot <c>is_playing</c>).</summary>
        public bool IsPlaying => _playing;

        /// <summary>The effective speed scale: zero when not playing (Godot <c>get_playing_speed</c>).</summary>
        public float GetPlayingSpeed() => _playing ? (float)(_speedScale * _customSpeedScale) : 0f;

        /// <summary>True for -0.0 as well as negative numbers (C++ <c>std::signbit</c>).</summary>
        private static bool IsNegative(double v) => v < 0.0 || (v == 0.0 && 1.0 / v < 0.0);

        /// <summary>Replaces the animation data (Godot <c>set_sprite_frames</c>): picks a valid animation, then stops.</summary>
        /// <param name="frames">The new data, or null for none.</param>
        /// <param name="firstAnimation">The first animation name in the data, used when the current one is missing; null for none.</param>
        public void SetSpriteFrames(IGodotAnimationSource? frames, string? firstAnimation)
        {
            if (ReferenceEquals(_frames, frames)) return;
            _frames = frames;
            if (_frames != null)
            {
                if (firstAnimation == null) _animation = "";   // an empty list sets the empty name
                else if (!_frames.HasAnimation(_animation)) SetAnimation(firstAnimation);
            }
            Stop();
            Redraw?.Invoke();
            SpriteFramesChanged?.Invoke();
        }

        /// <summary>Godot <c>set_animation</c>: switches animation and resets the frame without starting playback.</summary>
        public void SetAnimation(string name)
        {
            if (_animation == name) return;
            _animation = name;
            AnimationChanged?.Invoke();

            if (_frames == null)
            {
                _animation = "";
                Stop();
                return;
            }
            // GetFrameCount is 0 for an unknown name (Godot logs an error and returns 0), so that case stops here too and
            // the unknown name is kept, exactly as Godot does.
            if (_animation.Length == 0 || _frames.GetFrameCount(_animation) == 0)
            {
                Stop();
                return;
            }
            if (IsNegative(GetPlayingSpeed())) SetFrameAndProgress(_frames.GetFrameCount(_animation) - 1, 1.0);
            else SetFrameAndProgress(0, 0.0);
            Redraw?.Invoke();
        }

        /// <summary>Godot <c>set_frame_and_progress</c>: clamps the frame, recomputes the frame's speed scale and reports a change.</summary>
        public void SetFrameAndProgress(int frame, double progress)
        {
            if (_frames == null) return;
            bool has = _frames.HasAnimation(_animation);
            int end = has ? Math.Max(0, _frames.GetFrameCount(_animation) - 1) : 0;
            bool changed = _frame != frame;

            if (frame < 0) _frame = 0;
            else if (has && frame > end) _frame = end;
            else _frame = frame;

            CalcFrameSpeedScale();
            _frameProgress = (float)progress;
            if (!changed) return;   // no change, no redraw
            Redraw?.Invoke();
            FrameChanged?.Invoke();
        }

        /// <summary>Godot <c>play</c>: starts the named animation (or resumes the current one when the name is empty).</summary>
        /// <param name="name">Animation name; null or empty keeps the current one.</param>
        /// <param name="customScale">Godot <c>custom_speed_scale</c>; -1 plays backwards.</param>
        /// <param name="fromEnd">Start at the last frame instead of the first.</param>
        /// <returns>False when the animation does not exist (Godot logs an error and does nothing).</returns>
        public bool Play(string? name = null, float customScale = 1f, bool fromEnd = false)
        {
            string n = string.IsNullOrEmpty(name) ? _animation : name!;
            if (_frames == null || !_frames.HasAnimation(n)) return false;
            if (_frames.GetFrameCount(n) == 0) return true;

            _playing = true;
            _customSpeedScale = customScale;

            if (n != _animation)
            {
                _animation = n;
                int end = Math.Max(0, _frames.GetFrameCount(_animation) - 1);
                if (fromEnd) SetFrameAndProgress(end, 1.0);
                else SetFrameAndProgress(0, 0.0);
                AnimationChanged?.Invoke();
            }
            else
            {
                int end = Math.Max(0, _frames.GetFrameCount(_animation) - 1);
                bool backward = IsNegative(_speedScale * _customSpeedScale);
                if (fromEnd && backward && _frame == 0 && _frameProgress <= 0.0) SetFrameAndProgress(end, 1.0);
                else if (!fromEnd && !backward && _frame == end && _frameProgress >= 1.0) SetFrameAndProgress(0, 0.0);
            }
            Redraw?.Invoke();
            return true;
        }

        /// <summary>Godot <c>play_backwards</c>.</summary>
        public bool PlayBackwards(string? name = null) => Play(name, -1f, true);

        /// <summary>Godot <c>pause</c>: stops advancing and keeps the frame.</summary>
        public void Pause() => _playing = false;

        /// <summary>Godot <c>stop</c>: stops, resets the custom speed to 1 and returns to frame 0.</summary>
        public void Stop()
        {
            _playing = false;
            _customSpeedScale = 1.0;
            SetFrameAndProgress(0, 0.0);
        }

        /// <summary>Godot <c>_calc_frame_speed_scale</c>: one over the current frame's relative duration.</summary>
        private void CalcFrameSpeedScale()
        {
            double d = (_frames != null && _frames.HasAnimation(_animation)) ? _frames.GetFrameDuration(_animation, _frame) : 1.0;
            _frameSpeedScale = 1.0 / d;
        }

        /// <summary>
        /// Advances the animation by <paramref name="delta"/> seconds: Godot's <c>NOTIFICATION_INTERNAL_PROCESS</c> for
        /// <c>AnimatedSprite2D</c>. Does nothing while paused (Godot disables the process then).
        /// </summary>
        public void Process(double delta)
        {
            if (!_playing) return;
            if (_frames == null || !_frames.HasAnimation(_animation)) return;

            double remaining = delta;
            int i = 0;
            while (remaining != 0.0)
            {
                // Speed may be changed by animation_finished or frame_changed handlers, so it is read every pass.
                double speed = _frames.GetSpeed(_animation) * _speedScale * _customSpeedScale * _frameSpeedScale;
                double absSpeed = Math.Abs(speed);
                if (speed == 0.0) return;

                int fc = _frames.GetFrameCount(_animation);
                int last = fc - 1;
                if (!IsNegative(speed))
                {
                    if (_frameProgress >= 1.0)
                    {
                        if (_frame >= last)
                        {
                            var loop = _frames.GetLoopMode(_animation);
                            if (loop == GodotLoopMode.None)
                            {
                                _frame = last;
                                Pause();
                                AnimationFinished?.Invoke();
                                return;
                            }
                            if (loop == GodotLoopMode.PingPong) { _frame = last; _customSpeedScale *= -1; }
                            else _frame = 0;
                            AnimationLooped?.Invoke();
                        }
                        else _frame++;
                        CalcFrameSpeedScale();
                        _frameProgress = 0f;
                        Redraw?.Invoke();
                        FrameChanged?.Invoke();
                    }
                    double toProcess = Math.Min((1.0 - _frameProgress) / absSpeed, remaining);
                    _frameProgress = (float)(_frameProgress + toProcess * absSpeed);
                    remaining -= toProcess;
                }
                else
                {
                    if (_frameProgress <= 0.0)
                    {
                        if (_frame <= 0)
                        {
                            var loop = _frames.GetLoopMode(_animation);
                            if (loop == GodotLoopMode.None)
                            {
                                _frame = 0;
                                Pause();
                                AnimationFinished?.Invoke();
                                return;
                            }
                            if (loop == GodotLoopMode.PingPong) { _frame = 0; _customSpeedScale *= -1; }
                            else _frame = last;
                            AnimationLooped?.Invoke();
                        }
                        else _frame--;
                        CalcFrameSpeedScale();
                        _frameProgress = 1f;
                        Redraw?.Invoke();
                        FrameChanged?.Invoke();
                    }
                    double toProcess = Math.Min(_frameProgress / absSpeed, remaining);
                    _frameProgress = (float)(_frameProgress - toProcess * absSpeed);
                    remaining -= toProcess;
                }

                i++;
                if (i > fc) return;   // guards against a freeze when toProcess is always far below remaining
            }
        }
    }
}
