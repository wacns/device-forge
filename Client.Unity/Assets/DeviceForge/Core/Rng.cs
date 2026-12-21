using System;

namespace DeviceForge.Core
{
    /// <summary>PCG32 (O'Neill), state kept in the save so a loaded game continues the same stream.</summary>
    public sealed class Rng
    {
        private ulong _state, _inc;

        public Rng(ulong seed, ulong seq = 54)
        {
            _state = 0; _inc = (seq << 1) | 1u;
            NextUInt(); _state += seed; NextUInt();
        }

        private Rng() { }

        public static Rng FromState(ulong state, ulong inc) { return new Rng { _state = state, _inc = inc }; }
        public void Save(out ulong state, out ulong inc) { state = _state; inc = _inc; }

        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * 6364136223846793005UL + _inc);
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// <summary>Uniform in [0, 1).</summary>
        public double Next() { return NextUInt() / 4294967296.0; }
        public double Range(double lo, double hi) { return lo + (hi - lo) * Next(); }
        public int Int(int lo, int hiExclusive) { return lo + (int)(Next() * (hiExclusive - lo)); }
        public bool Chance(double p) { return Next() < p; }

        /// <summary>Standard normal (Box-Muller).</summary>
        public double Normal(double mean, double sd)
        {
            double u1 = Math.Max(1e-12, Next()), u2 = Next();
            return mean + sd * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }
    }
}
