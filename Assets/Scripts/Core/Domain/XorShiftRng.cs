using System;

namespace DiscoFootball.Core.Domain
{
    /// <summary>
    /// Bộ sinh số giả ngẫu nhiên XorShift64* hoàn toàn tất định (Deterministic Seed).
    /// Chạy lại cùng Seed đảm bảo tái lập 100% kịch bản xuyên suốt TV1 <-> TV2.
    /// </summary>
    public sealed class XorShiftRng : IRng
    {
        private ulong _state;
        public ulong Seed { get; private set; }
        public ulong State => _state;

        public XorShiftRng(ulong seed = 202604090UL)
        {
            ResetSeed(seed);
        }

        public void ResetSeed(ulong seed)
        {
            Seed = seed == 0UL ? 0x9E3779B97F4A7C15UL : seed;
            _state = Seed;
        }

        public void RestoreState(ulong seed, ulong internalState)
        {
            Seed = seed == 0UL ? 0x9E3779B97F4A7C15UL : seed;
            _state = internalState == 0UL ? Seed : internalState;
        }

        private ulong NextUInt64()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * 2685821657736338717UL;
        }

        public float NextFloat()
        {
            uint bits = (uint)(NextUInt64() >> 40);
            return bits / 16777216f;
        }

        public float NextRange(float min, float max)
        {
            if (max < min) (min, max) = (max, min);
            return min + (max - min) * NextFloat();
        }

        public Vector2D NextInsideCircle(float radius)
        {
            if (radius < 0f || float.IsNaN(radius))
                throw new OutOfDomainParameterException(nameof(radius), radius, ">= 0");
            float angle = NextRange(0f, MathF.PI * 2f);
            float r = MathF.Sqrt(NextFloat()) * radius;
            return new Vector2D(MathF.Cos(angle) * r, MathF.Sin(angle) * r);
        }
    }
}
