using System;
using System.Collections.Generic;

namespace AxiomForce.GodotCompat
{
    /// <summary>
    /// Engine-free port of Godot 4's <c>Tween</c>: steps made of tweeners, chain/parallel layout,
    /// per-tweener delay/transition/ease, loops, and the leftover-delta hand-off between steps.
    /// </summary>
    /// <remarks>
    /// Phase 5a port. The caller supplies the frame delta through <see cref="Step"/> (a Unity
    /// driver in the Runtime assembly calls it once per tick); nothing here reads a clock.
    /// A property is tweened through a getter and setter over a <c>double[]</c> of components
    /// (one for a float, two for a Vector2, four for a Color), so the same code serves every type.
    /// Semantics follow Godot's <c>tween.cpp</c>: the first step starts on the first
    /// <see cref="Step"/> call, a step ends when all its tweeners end, and time left over inside a
    /// frame carries into the next step. The tween kills itself when its loops are done.
    /// </remarks>
    public sealed class GodotTween
    {
        private readonly List<List<Tweener>> _steps = new List<List<Tweener>>();
        private bool _defaultParallel;
        private bool _parallelNext;
        private int _current;
        private int _loops = 1;
        private int _loopsDone;
        private bool _started;
        private bool _running = true;

        /// <summary>Default transition for tweeners that do not set their own (Godot default: Linear).</summary>
        public GodotTrans DefaultTrans { get; private set; } = GodotTrans.Linear;

        /// <summary>Default ease for tweeners that do not set their own (Godot default: InOut).</summary>
        public GodotEase DefaultEase { get; private set; } = GodotEase.InOut;

        /// <summary>True while the tween can still advance; false after it finished or was killed.</summary>
        public bool IsValid { get; private set; } = true;

        /// <summary>True while not paused and not finished.</summary>
        public bool IsRunning => _running && IsValid;

        /// <summary>Raised once when the last loop completes (not when killed).</summary>
        public event Action? Finished;

        /// <summary>Raised after each step completes, with the step index (Godot <c>step_finished</c>).</summary>
        public event Action<int>? StepFinished;

        /// <summary>Raised after each full pass through all steps, with the pass number from 1 (Godot <c>loop_finished</c>).</summary>
        public event Action<int>? LoopFinished;

        /// <summary>Makes every following tweener run alongside the previous one (Godot <c>set_parallel</c>).</summary>
        public GodotTween SetParallel(bool parallel = true) { _defaultParallel = parallel; _parallelNext = parallel; return this; }

        /// <summary>Sets the default transition for tweeners added with no transition of their own.</summary>
        public GodotTween SetTrans(GodotTrans trans) { DefaultTrans = trans; return this; }

        /// <summary>Sets the default ease for tweeners added with no ease of their own.</summary>
        public GodotTween SetEase(GodotEase ease) { DefaultEase = ease; return this; }

        /// <summary>Sets how many times the steps repeat; 0 means forever (Godot <c>set_loops</c>).</summary>
        public GodotTween SetLoops(int loops = 0) { _loops = loops; return this; }

        /// <summary>The next tweener runs in the same step as the previous one.</summary>
        public GodotTween Parallel() { _parallelNext = true; return this; }

        /// <summary>The next tweener starts a new step after the previous one ends.</summary>
        public GodotTween Chain() { _parallelNext = false; return this; }

        /// <summary>Pauses the tween; <see cref="Step"/> does nothing until <see cref="Play"/>.</summary>
        public void Pause() { _running = false; }

        /// <summary>Resumes a paused tween.</summary>
        public void Play() { _running = true; }

        /// <summary>Ends the tween without raising <see cref="Finished"/>.</summary>
        public void Kill() { IsValid = false; _running = false; }

        /// <summary>
        /// Adds a property tweener. <paramref name="get"/> is read when the step starts (the start value);
        /// <paramref name="set"/> receives the interpolated components each step.
        /// </summary>
        public PropertyTweener TweenProperty(Func<double[]> get, Action<double[]> set, double[] finalValue, double duration)
            => Add(new PropertyTweener(this, get, set, finalValue, duration));

        /// <summary>Tweens one float property.</summary>
        public PropertyTweener TweenFloat(Func<double> get, Action<double> set, double finalValue, double duration)
            => TweenProperty(() => new[] { get() }, v => set(v[0]), new[] { finalValue }, duration);

        /// <summary>Waits for <paramref name="time"/> seconds (Godot <c>tween_interval</c>).</summary>
        public IntervalTweener TweenInterval(double time) => Add(new IntervalTweener(this, time));

        /// <summary>Calls <paramref name="callback"/> when its step is reached (Godot <c>tween_callback</c>).</summary>
        public CallbackTweener TweenCallback(Action callback) => Add(new CallbackTweener(this, callback));

        private T Add<T>(T tweener) where T : Tweener
        {
            if (_steps.Count == 0 || !_parallelNext) _steps.Add(new List<Tweener>());
            _steps[_steps.Count - 1].Add(tweener);
            _parallelNext = _defaultParallel; // Godot re-arms the default after every add.
            return tweener;
        }

        /// <summary>
        /// Advances the tween by <paramref name="delta"/> seconds (Godot <c>Tween::step</c>).
        /// </summary>
        /// <returns>True while the tween is still running afterwards.</returns>
        public bool Step(double delta)
        {
            if (!IsValid) return false;
            if (!_running) return true;
            if (_steps.Count == 0) { IsValid = false; return false; }
            if (!_started) { StartStep(0); _started = true; }

            double rem = delta;
            int guard = 0;
            while (rem > 0 && _running && IsValid)
            {
                double stepDelta = rem;
                bool stepActive = false;
                foreach (Tweener t in _steps[_current])
                {
                    double temp = rem;
                    bool active = t.StepBy(ref temp);
                    stepActive = active || stepActive;
                    stepDelta = Math.Min(temp, stepDelta);
                }
                rem = stepDelta;
                if (stepActive) break;

                StepFinished?.Invoke(_current);
                _current++;
                if (_current == _steps.Count)
                {
                    _loopsDone++;
                    LoopFinished?.Invoke(_loopsDone);
                    if (_loops > 0 && _loopsDone >= _loops)
                    {
                        _running = false; IsValid = false;
                        Finished?.Invoke();
                        return false;
                    }
                    _current = 0;
                }
                StartStep(_current);
                // A loop of only zero-length steps would spin forever; Godot stops it with an error.
                if (++guard > 10000) { Kill(); return false; }
            }
            return IsValid;
        }

        private void StartStep(int index)
        {
            foreach (Tweener t in _steps[index]) t.Start();
        }

        /// <summary>Base of every tweener: one unit of work inside a step.</summary>
        public abstract class Tweener
        {
            /// <summary>The tween this tweener belongs to.</summary>
            protected readonly GodotTween Owner;

            /// <summary>Time since this tweener started.</summary>
            protected double Elapsed;

            /// <summary>Creates a tweener owned by <paramref name="owner"/>.</summary>
            protected Tweener(GodotTween owner) { Owner = owner; }

            /// <summary>Resets time and captures start state (Godot <c>Tweener::start</c>).</summary>
            internal abstract void Start();

            /// <summary>
            /// Consumes <paramref name="delta"/>; on exit it holds the time left over after this tweener finished
            /// (0 while it is still running). Returns true while still running.
            /// </summary>
            internal abstract bool StepBy(ref double delta);
        }

        /// <summary>Tweens a property from its current value to a final value.</summary>
        public sealed class PropertyTweener : Tweener
        {
            private readonly Func<double[]> _get;
            private readonly Action<double[]> _set;
            private readonly double[] _final;
            private readonly double _duration;
            private double[] _initial = Array.Empty<double>();
            private double[] _change = Array.Empty<double>();
            private double[]? _from;
            private bool _fromCurrent;
            private bool _relative;
            private double _delay;
            private GodotTrans? _trans;
            private GodotEase? _ease;

            internal PropertyTweener(GodotTween owner, Func<double[]> get, Action<double[]> set, double[] finalValue, double duration)
                : base(owner) { _get = get; _set = set; _final = finalValue; _duration = duration; }

            /// <summary>Overrides the transition for this tweener.</summary>
            public PropertyTweener SetTrans(GodotTrans trans) { _trans = trans; return this; }

            /// <summary>Overrides the ease for this tweener.</summary>
            public PropertyTweener SetEase(GodotEase ease) { _ease = ease; return this; }

            /// <summary>Delays the start by <paramref name="delay"/> seconds.</summary>
            public PropertyTweener SetDelay(double delay) { _delay = delay; return this; }

            /// <summary>Starts from <paramref name="value"/> instead of the current value.</summary>
            public PropertyTweener From(double[] value) { _from = value; return this; }

            /// <summary>Starts from the value the property has when the tweener is created (Godot <c>from_current</c>).</summary>
            public PropertyTweener FromCurrent() { _from = _get(); _fromCurrent = true; return this; }

            /// <summary>Treats the final value as an offset from the start value.</summary>
            public PropertyTweener AsRelative() { _relative = true; return this; }

            internal override void Start()
            {
                Elapsed = 0;
                _initial = _from != null ? (double[])_from.Clone() : _get();
                _change = new double[_final.Length];
                for (int i = 0; i < _final.Length; i++)
                    _change[i] = _relative ? _final[i] : _final[i] - _initial[i];
            }

            internal override bool StepBy(ref double delta)
            {
                Elapsed += delta;
                if (Elapsed < _delay) { delta = 0; return true; }
                double time = Math.Min(Elapsed - _delay, _duration);
                if (time < _duration)
                {
                    GodotTrans trans = _trans ?? Owner.DefaultTrans;
                    GodotEase ease = _ease ?? Owner.DefaultEase;
                    var v = new double[_change.Length];
                    for (int i = 0; i < v.Length; i++)
                        v[i] = GodotEasing.Run(trans, ease, time, _initial[i], _change[i], _duration);
                    _set(v);
                    delta = 0;
                    return true;
                }
                var end = new double[_change.Length];
                for (int i = 0; i < end.Length; i++) end[i] = _initial[i] + _change[i];
                _set(end);
                delta = Elapsed - _delay - _duration;
                return false;
            }
        }

        /// <summary>Waits a fixed time.</summary>
        public sealed class IntervalTweener : Tweener
        {
            private readonly double _duration;

            internal IntervalTweener(GodotTween owner, double duration) : base(owner) { _duration = duration; }

            internal override void Start() { Elapsed = 0; }

            internal override bool StepBy(ref double delta)
            {
                Elapsed += delta;
                if (Elapsed < _duration) { delta = 0; return true; }
                delta = Elapsed - _duration;
                return false;
            }
        }

        /// <summary>Runs a callback once, after an optional delay.</summary>
        public sealed class CallbackTweener : Tweener
        {
            private readonly Action _callback;
            private double _delay;

            internal CallbackTweener(GodotTween owner, Action callback) : base(owner) { _callback = callback; }

            /// <summary>Waits <paramref name="delay"/> seconds before calling.</summary>
            public CallbackTweener SetDelay(double delay) { _delay = delay; return this; }

            internal override void Start() { Elapsed = 0; }

            internal override bool StepBy(ref double delta)
            {
                Elapsed += delta;
                if (Elapsed < _delay) { delta = 0; return true; }
                _callback();
                delta = Elapsed - _delay;
                return false;
            }
        }
    }
}
