using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [TV1 Contract] Động cơ giải quyết va chạm xung lượng đàn hồi 2D (Đĩa - Bóng - Tường - Chướng ngại vật).
    /// </summary>
    public interface ICollisionEngine
    {
        bool LastWallHitWasGoalPost { get; }
        bool ResolveDiscBallCollision(PlayerDisc disc, BallEntity ball, float restitution = 0.85f);
        bool ResolveDiscDiscCollision(PlayerDisc discA, PlayerDisc discB, float restitution = 0.80f);
        bool ResolveBallWallCollision(BallEntity ball, ArenaBounds bounds, GoalFrame leftGoal, GoalFrame rightGoal, float restitution);
        void ResolveDiscWallCollision(PlayerDisc disc, ArenaBounds bounds, float restitution);
        bool ResolveBallObstacleCollision(BallEntity ball, ObstacleEntity obstacle);
    }
}
