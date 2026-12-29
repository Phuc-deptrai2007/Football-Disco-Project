namespace DiscoFootball.Core.Domain
{
    /// <summary>
    /// [Shared Deterministic Contract] Bộ sinh số giả ngẫu nhiên tất định phục vụ tái lập thực nghiệm 100% theo Seed.
    /// </summary>
    public interface IRng
    {
        ulong Seed { get; }
        ulong State { get; }
        void ResetSeed(ulong seed);
        void RestoreState(ulong seed, ulong internalState);
        float NextFloat();
        float NextRange(float min, float max);
        Vector2D NextInsideCircle(float radius);
    }
}
