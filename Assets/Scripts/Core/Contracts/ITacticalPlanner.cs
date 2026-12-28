using System.Collections.Generic;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [TV2 Contract] Bộ hoạch định quỹ đạo đón lõng & điều phối chiến thuật đa tác tử.
    /// </summary>
    public interface ITacticalPlanner
    {
        string PlannerName { get; }
        TacticalPlan ComputePlan(
            PlayerDisc agent,
            BallEntity ball,
            Vector2D ownGoalCenter,
            Vector2D enemyGoalCenter,
            IReadOnlyList<PlayerDisc> allDiscs,
            IReadOnlyList<ObstacleEntity> obstacles,
            float aggression);
    }
}
