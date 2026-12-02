using System;

namespace AxiomForce.GodotCompat.Particles
{
    /// <summary>
    /// Godot 4.7.2 <c>RandomPCG</c> (the generator behind <c>RandomNumberGenerator</c> and the global <c>Math::rand</c>):
    /// PCG32 (<c>thirdparty/misc/pcg.cpp</c>) with Godot's default stream and its float conversion. Same seed, same
    /// numbers, bit for bit, so seeded effects such as particle bursts come out as in Godot.
    /// </summary>
    /// <remarks>Phase 5d. Only what the ported code uses: seeding, 32-bit draws and <c>randf</c>.</remarks>
    public sealed class GodotRandomPcg
    {
        /// <summary>Godot <c>RandomPCG::DEFAULT_SEED</c>.</summary>
        public const ulong DefaultSeed = 12047754176567800795UL;

        /// <summary>Godot <c>PCG_DEFAULT_INC_64</c>, the stream every Godot generator uses.</summary>
        public const ulong DefaultInc = 1442695040888963407UL;

        private ulong _state, _inc;
        private readonly ulong _currentInc;

        /// <summary>Creates a generator seeded like a new Godot <c>RandomNumberGenerator</c>.</summary>
        public GodotRandomPcg(ulong seed = DefaultSeed, ulong inc = DefaultInc)
        {
            _currentInc = inc;
            Seed(seed);
        }

        /// <summary>Godot <c>RandomPCG::seed</c> (<c>pcg32_srandom_r</c> with the generator's stream).</summary>
        public void Seed(ulong seed)
        {
            _state = 0;
            _inc = (_currentInc << 1) | 1UL;
            Rand();
            _state = unchecked(_state + seed);
            Rand();
        }

        /// <summary>Godot <c>RandomPCG::rand</c> (<c>pcg32_random_r</c>): the next 32-bit number.</summary>
        public uint Rand()
        {
            ulong old = _state;
            _state = unchecked(old * 6364136223846793005UL + (_inc | 1UL));
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// <summary>
        /// Godot <c>RandomPCG::randf</c> (the <c>CLZ32</c> build, as Godot's release builds use): a float in [0, 1] whose
        /// exponent comes from the leading zeros of one draw and whose mantissa comes from a second draw.
        /// </summary>
        public float Randf()
        {
            uint protoExpOffset = Rand();
            if (protoExpOffset == 0) return 0f;
            float mantissa = (float)(Rand() | 0x80000001u);   // uint to float: one rounding, as the C++ cast
            // ldexp by -32 - clz: a multiplication by an exact power of two, so it adds no rounding.
            return (float)(mantissa * Math.Pow(2.0, -32 - LeadingZeros(protoExpOffset)));
        }

        /// <summary>Count of leading zero bits of a non-zero 32-bit value (Godot <c>CLZ32</c>).</summary>
        private static int LeadingZeros(uint x)
        {
            int n = 0;
            while ((x & 0x80000000u) == 0) { x <<= 1; n++; }
            return n;
        }
    }

    /// <summary>
    /// Godot's global generator (<c>Math::rand</c>, which GDScript's <c>randi</c> and <c>seed</c> use). CPUParticles2D
    /// draws its seed from it when <c>use_fixed_seed</c> is off.
    /// </summary>
    public static class GodotMathRandom
    {
        private static readonly GodotRandomPcg Default = new GodotRandomPcg();

        /// <summary>Godot <c>Math::seed</c> (GDScript <c>seed(x)</c>).</summary>
        public static void Seed(ulong seed) => Default.Seed(seed);

        /// <summary>Godot <c>Math::rand</c>: the next 32-bit number from the global generator.</summary>
        public static uint Rand() => Default.Rand();

        /// <summary>Godot <c>Math::randf</c>.</summary>
        public static float Randf() => Default.Randf();
    }
}
