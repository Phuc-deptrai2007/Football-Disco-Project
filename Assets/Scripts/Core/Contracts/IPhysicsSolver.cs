using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [TV1 Contract] Bộ giải vi phân chuyển động vật lý 2D (Euler, Verlet, RK4).
    /// Hoán đổi trực tiếp tại Runtime theo mẫu Strategy.
    /// </summary>
    public interface IPhysicsSolver
    {
        string SolverName { get; }
        int TheoreticalOrder { get; }

        void StepBall(BallEntity ball, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime);
        void StepDisc(PlayerDisc disc, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime);
    }
}
