using System;

namespace AxiomForce.Compat
{
    /// <summary>The original's <c>Tween.TransitionType</c>, with the same numeric values as the engine enum.</summary>
    public enum AxTrans { Linear = 0, Sine = 1, Quint = 2, Quart = 3, Quad = 4, Expo = 5, Elastic = 6, Cubic = 7, Circ = 8, Bounce = 9, Back = 10, Spring = 11 }

    /// <summary>The original's <c>Tween.EaseType</c>, with the same numeric values as the engine enum.</summary>
    public enum AxEase { In = 0, Out = 1, InOut = 2, OutIn = 3 }

    /// <summary>
    /// The original's tween equations (Robert Penner's set, as in the engine's <c>easing_equations.cpp</c>).
    /// Every function is <c>f(t, b, c, d)</c>: elapsed time, start value, total change, duration.
    /// </summary>
    /// <remarks>
    /// Phase 5a port. Written in double precision; the original golden table in
    /// <c>Tests/Fixtures/tween_curves.json</c> (made with <c>Tween.InterpolateValue</c>) is the gate.
    /// Linear ignores the ease type, as in the original.
    /// </remarks>
    public static class AxEasing
    {
        /// <summary>Evaluates a transition and ease at time <paramref name="t"/> of <paramref name="d"/>.</summary>
        public static double Run(AxTrans trans, AxEase ease, double t, double b, double c, double d)
        {
            // The original evaluates these curves in 32-bit float (real_t); rounding the inputs and the result
            // to float reproduces its values to float precision.
            return (float)RunDouble(trans, ease, (float)t, (float)b, (float)c, (float)d);
        }

        private static double RunDouble(AxTrans trans, AxEase ease, double t, double b, double c, double d)
        {
            if (trans == AxTrans.Linear) return c * t / d + b;
            switch (ease)
            {
                case AxEase.In: return In(trans, t, b, c, d);
                case AxEase.Out: return Out(trans, t, b, c, d);
                case AxEase.InOut: return InOut(trans, t, b, c, d);
                default: return OutIn(trans, t, b, c, d);
            }
        }

        private static double In(AxTrans k, double t, double b, double c, double d)
        {
            switch (k)
            {
                case AxTrans.Sine: return -c * Math.Cos(t / d * (Math.PI / 2)) + c + b;
                case AxTrans.Quint: { t /= d; return c * t * t * t * t * t + b; }
                case AxTrans.Quart: { t /= d; return c * t * t * t * t + b; }
                case AxTrans.Quad: { t /= d; return c * t * t + b; }
                case AxTrans.Expo: return t == 0 ? b : c * Math.Pow(2, 10 * (t / d - 1)) + b - c * 0.001;
                case AxTrans.Elastic:
                {
                    if (t == 0) return b;
                    t /= d; if (t == 1) return b + c;
                    double p = d * .3, a = c, s = p / 4;
                    t -= 1; double post = a * Math.Pow(2, 10 * t);
                    return -(post * Math.Sin((t * d - s) * (2 * Math.PI) / p)) + b;
                }
                case AxTrans.Circ: { t /= d; return -c * (Math.Sqrt(1 - t * t) - 1) + b; }
                case AxTrans.Bounce: return c - BounceOut(d - t, 0, c, d) + b;
                case AxTrans.Back: { const double s = 1.70158; t /= d; return c * t * t * ((s + 1) * t - s) + b; }
                case AxTrans.Spring: return c - SpringOut(d - t, 0, c, d) + b;
                default: { t /= d; return c * t * t * t + b; } // Cubic
            }
        }

        private static double Out(AxTrans k, double t, double b, double c, double d)
        {
            switch (k)
            {
                case AxTrans.Sine: return c * Math.Sin(t / d * (Math.PI / 2)) + b;
                case AxTrans.Quint: { t = t / d - 1; return c * (t * t * t * t * t + 1) + b; }
                case AxTrans.Quart: { t = t / d - 1; return -c * (t * t * t * t - 1) + b; }
                case AxTrans.Quad: { t /= d; return -c * t * (t - 2) + b; }
                case AxTrans.Expo: return t == d ? b + c : c * 1.001 * (-Math.Pow(2, -10 * t / d) + 1) + b;
                case AxTrans.Elastic:
                {
                    if (t == 0) return b;
                    t /= d; if (t == 1) return b + c;
                    double p = d * .3, a = c, s = p / 4;
                    return a * Math.Pow(2, -10 * t) * Math.Sin((t * d - s) * (2 * Math.PI) / p) + c + b;
                }
                case AxTrans.Circ: { t = t / d - 1; return c * Math.Sqrt(1 - t * t) + b; }
                case AxTrans.Bounce: return BounceOut(t, b, c, d);
                case AxTrans.Back: { const double s = 1.70158; t = t / d - 1; return c * (t * t * ((s + 1) * t + s) + 1) + b; }
                case AxTrans.Spring: return SpringOut(t, b, c, d);
                default: { t = t / d - 1; return c * (t * t * t + 1) + b; } // Cubic
            }
        }

        private static double InOut(AxTrans k, double t, double b, double c, double d)
        {
            switch (k)
            {
                case AxTrans.Sine: return -c / 2 * (Math.Cos(Math.PI * t / d) - 1) + b;
                case AxTrans.Quint:
                    t /= d / 2; if (t < 1) return c / 2 * t * t * t * t * t + b;
                    t -= 2; return c / 2 * (t * t * t * t * t + 2) + b;
                case AxTrans.Quart:
                    t /= d / 2; if (t < 1) return c / 2 * t * t * t * t + b;
                    t -= 2; return -c / 2 * (t * t * t * t - 2) + b;
                case AxTrans.Quad:
                    t /= d / 2; if (t < 1) return c / 2 * t * t + b;
                    t -= 1; return -c / 2 * (t * (t - 2) - 1) + b;
                case AxTrans.Expo:
                    if (t == 0) return b;
                    if (t == d) return b + c;
                    t /= d / 2; if (t < 1) return c / 2 * Math.Pow(2, 10 * (t - 1)) + b - c * 0.0005;
                    t -= 1; return c / 2 * 1.0005 * (-Math.Pow(2, -10 * t) + 2) + b;
                case AxTrans.Elastic:
                {
                    if (t == 0) return b;
                    t /= d / 2; if (t == 2) return b + c;
                    double p = d * (.3 * 1.5), a = c, s = p / 4;
                    if (t < 1)
                    {
                        t -= 1; double post = a * Math.Pow(2, 10 * t);
                        return -.5 * (post * Math.Sin((t * d - s) * (2 * Math.PI) / p)) + b;
                    }
                    t -= 1; double post2 = a * Math.Pow(2, -10 * t);
                    return post2 * Math.Sin((t * d - s) * (2 * Math.PI) / p) * .5 + c + b;
                }
                case AxTrans.Circ:
                    t /= d / 2; if (t < 1) return -c / 2 * (Math.Sqrt(1 - t * t) - 1) + b;
                    t -= 2; return c / 2 * (Math.Sqrt(1 - t * t) + 1) + b;
                case AxTrans.Bounce:
                    return t < d / 2 ? In(AxTrans.Bounce, t * 2, 0, c, d) * .5 + b
                                     : BounceOut(t * 2 - d, 0, c, d) * .5 + c * .5 + b;
                case AxTrans.Back:
                {
                    double s = 1.70158 * 1.525;
                    t /= d / 2; if (t < 1) return c / 2 * (t * t * ((s + 1) * t - s)) + b;
                    t -= 2; return c / 2 * (t * t * ((s + 1) * t + s) + 2) + b;
                }
                case AxTrans.Spring:
                    return t < d / 2 ? In(AxTrans.Spring, t * 2, 0, c, d) * .5 + b
                                     : SpringOut(t * 2 - d, 0, c, d) * .5 + c * .5 + b;
                default: // Cubic
                    t /= d / 2; if (t < 1) return c / 2 * t * t * t + b;
                    t -= 2; return c / 2 * (t * t * t + 2) + b;
            }
        }

        /// <summary>Out-in: the first half eases out over half the change, the second half eases in.</summary>
        private static double OutIn(AxTrans k, double t, double b, double c, double d)
            => t < d / 2 ? Out(k, t * 2, b, c / 2, d) : In(k, t * 2 - d, b + c / 2, c / 2, d);

        private static double BounceOut(double t, double b, double c, double d)
        {
            t /= d;
            if (t < 1 / 2.75) return c * (7.5625 * t * t) + b;
            if (t < 2 / 2.75) { t -= 1.5 / 2.75; return c * (7.5625 * t * t + .75) + b; }
            if (t < 2.5 / 2.75) { t -= 2.25 / 2.75; return c * (7.5625 * t * t + .9375) + b; }
            t -= 2.625 / 2.75; return c * (7.5625 * t * t + .984375) + b;
        }

        private static double SpringOut(double t, double b, double c, double d)
        {
            t /= d;
            double s = 1 - t;
            t = (Math.Sin(t * Math.PI * (.2 + 2.5 * t * t * t)) * Math.Pow(s, 2.2) + t) * (1.0 + 1.2 * s);
            return c * t + b;
        }
    }
}
