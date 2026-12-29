using System;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [4 Chiến lược Cá tính Cầu thủ AI nạp từ balancing.json (aiRoles)]
    /// Phối hợp trực tiếp với IRoleAssigner và ITacticalPlanner trong MatchSimulationRunner.Step():
    /// - CoreGoalkeeperAI: Trấn giữ khung gỗ trong chế độ Đá Tập 1vGK (SkillChallenge) và bọc lót gôn.
    /// - InterceptorAI: Xu hướng cắt bóng nhanh & tỉa bóng dọn cỗ cho đồng đội gần nhất.
    /// - PlaymakerAI: Kiến tạo thông minh dựa trên UtilityAISelector & kích hoạt PhenomenalPass/MagneticShield.
    /// - StrikerAI: Ưu tiên dứt điểm góc hiểm khung thành & kích hoạt Screamer/AccelerationBurst.
    /// </summary>
    public class CoreGoalkeeperAI : IAIBehavior
    {
        private readonly AIRoleConfig _cfg;
        private readonly InterceptCalculator _intercept = new InterceptCalculator();
        public string RoleName => "Goalkeeper";
        public AIRoleConfig Config => _cfg;

        public CoreGoalkeeperAI(AIRoleConfig cfg)
        {
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
        }

        public AIDecision Decide(PlayerDisc self, BallEntity ball, Vector2D ownGoal, Vector2D enemyGoal, Vector2D teammatePos)
        {
            Vector2D predicted = _intercept.PredictInterceptPoint(self.Position, MathF.Max(0.5f, _cfg.moveSpeed), ball, 0.65f);
            float clampY = Math.Clamp(predicted.Y, -1.55f, 1.55f);
            Vector2D target = new Vector2D(ownGoal.X + (ownGoal.X > 0 ? -1.15f : 1.15f), clampY);
            Vector2D toTarget = target - self.Position;
            Vector2D dir = toTarget.Magnitude > 0.05f ? toTarget.Normalized : Vector2D.Zero;

            float distToBall = Vector2D.Distance(self.Position, ball.Position);
            bool kick = distToBall < self.EffectiveRadius + ball.Radius + 0.25f;
            bool useShield = distToBall < 1.85f && ball.Velocity.Magnitude > 5.5f;

            return new AIDecision
            {
                DesiredVelocity = dir * _cfg.moveSpeed,
                ShouldKick = kick,
                PreferSkill = useShield,
                KickDirection = (enemyGoal - ball.Position).Normalized
            };
        }
    }

    public class InterceptorAI : IAIBehavior
    {
        private readonly AIRoleConfig _cfg;
        private readonly InterceptCalculator _intercept = new InterceptCalculator();
        public string RoleName => "Interceptor";
        public AIRoleConfig Config => _cfg;

        public InterceptorAI(AIRoleConfig cfg)
        {
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
        }

        public AIDecision Decide(PlayerDisc self, BallEntity ball, Vector2D ownGoal, Vector2D enemyGoal, Vector2D teammatePos)
        {
            Vector2D target = _intercept.PredictInterceptPoint(self.Position, MathF.Max(0.5f, _cfg.moveSpeed), ball);
            float dist = Vector2D.Distance(self.Position, ball.Position);
            bool hasForwardMate = Vector2D.Distance(teammatePos, enemyGoal) + 1.0f < Vector2D.Distance(self.Position, enemyGoal);
            Vector2D outDir = hasForwardMate ? (teammatePos - ball.Position).Normalized : (enemyGoal - ball.Position).Normalized;

            return new AIDecision
            {
                DesiredVelocity = (target - self.Position).Normalized * _cfg.moveSpeed,
                ShouldKick = dist < self.EffectiveRadius + ball.Radius + 0.20f,
                PreferSkill = dist > 2.2f && dist < 4.2f && self.ActiveSkill?.Name == "AccelerationBurst",
                KickDirection = outDir.SqrMagnitude > 1e-4f ? outDir : (enemyGoal - self.Position).Normalized
            };
        }
    }

    public class PlaymakerAI : IAIBehavior
    {
        private readonly AIRoleConfig _cfg;
        private readonly UtilityAISelector _selector = new UtilityAISelector();
        public string RoleName => "Playmaker";
        public AIRoleConfig Config => _cfg;

        public PlaymakerAI(AIRoleConfig cfg)
        {
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
        }

        public AIDecision Decide(PlayerDisc self, BallEntity ball, Vector2D ownGoal, Vector2D enemyGoal, Vector2D teammatePos)
        {
            AIActionType action = _selector.SelectBestAction(self.Position, ball.Position, enemyGoal, teammatePos, _cfg.aggression);
            Vector2D moveTarget = action == AIActionType.Mark ? (ball.Position + ownGoal) * 0.5f : ball.Position;
            bool passViable = action == AIActionType.Pass && Vector2D.Distance(teammatePos, enemyGoal) < Vector2D.Distance(self.Position, enemyGoal);
            Vector2D kickDir = passViable ? (teammatePos - ball.Position).Normalized : (enemyGoal - ball.Position).Normalized;
            float dist = Vector2D.Distance(self.Position, ball.Position);

            return new AIDecision
            {
                DesiredVelocity = (moveTarget - self.Position).Normalized * _cfg.moveSpeed,
                ShouldKick = action != AIActionType.Mark && dist < self.EffectiveRadius + ball.Radius + 0.20f,
                PreferSkill = dist < 1.25f && passViable,
                KickDirection = kickDir.SqrMagnitude > 1e-4f ? kickDir : (enemyGoal - self.Position).Normalized
            };
        }
    }

    public class StrikerAI : IAIBehavior
    {
        private readonly AIRoleConfig _cfg;
        private readonly InterceptCalculator _intercept = new InterceptCalculator();
        private readonly UtilityAISelector _selector = new UtilityAISelector();
        public string RoleName => "Striker";
        public AIRoleConfig Config => _cfg;

        public StrikerAI(AIRoleConfig cfg)
        {
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
        }

        public AIDecision Decide(PlayerDisc self, BallEntity ball, Vector2D ownGoal, Vector2D enemyGoal, Vector2D teammatePos)
        {
            AIActionType action = _selector.SelectBestAction(self.Position, ball.Position, enemyGoal, teammatePos, _cfg.aggression);
            Vector2D target = _intercept.PredictInterceptPoint(self.Position, MathF.Max(0.5f, _cfg.moveSpeed), ball, 0.8f);
            float dist = Vector2D.Distance(self.Position, ball.Position);
            float distBallGoal = Vector2D.Distance(ball.Position, enemyGoal);
            float cornerY = ball.Position.Y >= 0f ? -0.42f : 0.42f;
            Vector2D aimCorner = new Vector2D(enemyGoal.X, enemyGoal.Y + cornerY);

            return new AIDecision
            {
                DesiredVelocity = (target - self.Position).Normalized * _cfg.moveSpeed,
                ShouldKick = action == AIActionType.Shoot && distBallGoal <= 5.4f && dist < self.EffectiveRadius + ball.Radius + 0.16f,
                PreferSkill = dist < 1.15f && distBallGoal < 5.2f,
                KickDirection = (aimCorner - ball.Position).Normalized
            };
        }
    }
}
