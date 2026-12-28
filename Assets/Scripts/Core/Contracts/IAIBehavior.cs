using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    public struct AIDecision
    {
        public Vector2D DesiredVelocity;
        public bool ShouldKick;
        public bool PreferSkill;
        public Vector2D KickDirection;
    }

    public interface IAIBehavior
    {
        string RoleName { get; }
        AIRoleConfig Config { get; }
        AIDecision Decide(PlayerDisc self, BallEntity ball, Vector2D ownGoal, Vector2D enemyGoal, Vector2D teammatePos);
    }
}
