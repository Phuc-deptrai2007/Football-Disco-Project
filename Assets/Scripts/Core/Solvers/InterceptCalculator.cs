using System;
using System.Collections.Generic;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Solvers
{
    /// <summary>
    /// [Bộ Phân Vai Chiến Thuật Động 3v3 - Dynamic Role Assignment]
    /// Tự động phân chia lại 3 vai trò mỗi bước thời gian cho từng đội (không có thủ môn đứng chết 1 chỗ):
    ///   1. Chaser ("Mine!"): Con gần bóng nhất (~80%-85% tốc độ Player #7) -> vòng ra sau bóng thẳng hàng Bot -> Bóng -> Gôn đối thủ rồi lao vào húc.
    ///   2. Support: Con gần bóng thứ hai (~62% tốc độ #7) -> giữ khoảng cách an toàn, chạy song song cánh trống đón bóng bật ra.
    ///   3. Sweeper: Con xa bóng nhất / gần gôn nhà nhất (~58% tốc độ #7) -> lùi về đứng trên đường nối Bóng - Gôn nhà để bịt góc sút.
    /// </summary>
    public sealed class DynamicRoleAssigner : IRoleAssigner
    {
        public static readonly DynamicRoleAssigner DefaultInstance = new DynamicRoleAssigner();

        public const float PlayerReferenceSpeed = 4.40f; // 100% (#7)
        public const float ChaserSpeed = 3.60f;          // ~82% ("Mine!")
        public const float SupportSpeed = 2.75f;         // ~62.5% (Support)
        public const float SweeperSpeed = 2.55f;         // ~58% (Sweeper / Defense)

        public void AssignRoles(
            IReadOnlyList<PlayerDisc> allDiscs,
            ISet<PlayerDisc> humanControlledDiscs,
            BallEntity ball,
            Vector2D leftGoalCenter,
            Vector2D rightGoalCenter)
        {
            if (allDiscs == null || ball == null) return;

            AssignRolesForTeam(Team.Blue, allDiscs, humanControlledDiscs, ball, leftGoalCenter);
            AssignRolesForTeam(Team.Red, allDiscs, humanControlledDiscs, ball, rightGoalCenter);
        }

        public static void AssignAllRoles(
            IReadOnlyList<PlayerDisc> allDiscs,
            ISet<PlayerDisc> humanControlledDiscs,
            BallEntity ball,
            Vector2D leftGoalCenter,
            Vector2D rightGoalCenter)
            => DefaultInstance.AssignRoles(allDiscs, humanControlledDiscs, ball, leftGoalCenter, rightGoalCenter);

        private static void AssignRolesForTeam(
            Team team,
            IReadOnlyList<PlayerDisc> allDiscs,
            ISet<PlayerDisc> humanControlledDiscs,
            BallEntity ball,
            Vector2D ownGoalCenter)
        {
            var bots = new List<PlayerDisc>(4);
            float closestHumanDist = float.MaxValue;

            for (int i = 0; i < allDiscs.Count; i++)
            {
                PlayerDisc d = allDiscs[i];
                if (d == null || d.Team != team) continue;

                bool isHuman = humanControlledDiscs != null && humanControlledDiscs.Contains(d);
                if (isHuman)
                {
                    d.AssignedDynamicRole = DynamicTacticalRole.None;
                    float hd = Vector2D.Distance(d.Position, ball.Position);
                    if (hd < closestHumanDist) closestHumanDist = hd;
                }
                else
                {
                    bots.Add(d);
                }
            }

            if (bots.Count == 0) return;

            // Sắp xếp các Bot theo khoảng cách tới bóng (kèm độ trễ Hysteresis 0.35m cho con đang giữ "Mine!" để không nhấp nháy nhãn)
            bots.Sort((a, b) =>
            {
                float da = Vector2D.Distance(a.Position, ball.Position) - (a.AssignedDynamicRole == DynamicTacticalRole.Chaser ? 0.35f : 0f);
                float db = Vector2D.Distance(b.Position, ball.Position) - (b.AssignedDynamicRole == DynamicTacticalRole.Chaser ? 0.35f : 0f);
                return da.CompareTo(db);
            });

            float closestBotDist = Vector2D.Distance(bots[0].Position, ball.Position);
            // Nếu người chơi (#7) đang đứng gần bóng hơn (hoặc ngang ngửa) đồng đội AI, đồng đội AI nhường quyền tranh bóng cho #7
            bool humanIsAlreadyChasing = closestHumanDist <= closestBotDist + 0.65f;

            if (humanIsAlreadyChasing)
            {
                if (bots.Count == 1)
                {
                    bots[0].AssignedDynamicRole = DynamicTacticalRole.Sweeper;
                }
                else
                {
                    // Con gần khung thành nhà hơn về bọc lót Sweeper, con còn lại dâng cánh Support cho #7
                    PlayerDisc sweeper = PickBestSweeper(bots, startIndex: 0, ball.Position, ownGoalCenter);
                    for (int i = 0; i < bots.Count; i++)
                    {
                        bots[i].AssignedDynamicRole = ReferenceEquals(bots[i], sweeper)
                            ? DynamicTacticalRole.Sweeper
                            : DynamicTacticalRole.Support;
                    }
                }
                return;
            }

            // Đội không có người chơi gần bóng (ví dụ toàn bộ Đội Đỏ 3 Bot, hoặc khi #7 lùi sâu phòng ngự):
            // 1. Con gần bóng nhất nhận nhiệm vụ Chaser -> Hiện chữ "Mine!"
            bots[0].AssignedDynamicRole = DynamicTacticalRole.Chaser;

            if (bots.Count == 1) return;

            if (bots.Count == 2)
            {
                bots[1].AssignedDynamicRole = DynamicTacticalRole.Sweeper;
                return;
            }

            // Với >= 3 Bot: Con xa bóng nhất / gần khung thành nhà nhất làm Sweeper, con gần bóng thứ 2 làm Support
            PlayerDisc chosenSweeper = PickBestSweeper(bots, startIndex: 1, ball.Position, ownGoalCenter);
            for (int i = 1; i < bots.Count; i++)
            {
                bots[i].AssignedDynamicRole = ReferenceEquals(bots[i], chosenSweeper)
                    ? DynamicTacticalRole.Sweeper
                    : DynamicTacticalRole.Support;
            }
        }

        private static PlayerDisc PickBestSweeper(
            List<PlayerDisc> bots,
            int startIndex,
            Vector2D ballPos,
            Vector2D ownGoalCenter)
        {
            PlayerDisc best = bots[bots.Count - 1];
            float bestScore = float.MinValue;

            for (int i = startIndex; i < bots.Count; i++)
            {
                PlayerDisc candidate = bots[i];
                float distToBall = Vector2D.Distance(candidate.Position, ballPos);
                float distToOwnGoal = Vector2D.Distance(candidate.Position, ownGoalCenter);
                float hysteresis = candidate.AssignedDynamicRole == DynamicTacticalRole.Sweeper ? 0.35f : 0f;
                // Ưu tiên con vừa xa bóng vừa gần khung thành đội nhà nhất
                float score = distToBall - 0.85f * distToOwnGoal + hysteresis;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }

        public static float GetRoleTargetSpeed(PlayerDisc agent, DynamicTacticalRole role)
        {
            float baseCap = MathF.Max(0.5f, agent.EffectiveMoveSpeed);
            float difficultyScale = MathF.Max(1.0f, agent.BaseMoveSpeed / ChaserSpeed);
            return role switch
            {
                DynamicTacticalRole.Support => MathF.Min(baseCap, SupportSpeed * difficultyScale),
                DynamicTacticalRole.Sweeper => MathF.Min(baseCap, SweeperSpeed * difficultyScale),
                _ => baseCap // Chaser chạy ở tốc độ tối đa của Bot theo độ khó Easy / Normal / Hard
            };
        }
    }

    /// <summary>
    /// [TV2 Phương pháp 1] Bộ giải phương trình phi tuyến đón lõng bóng bằng lặp Newton-Raphson có bảo vệ biên:
    ///   Giải g(t) = ||p_ball(t) - p_agent||^2 - (v_agent * t)^2 = 0
    ///   với p_ball(t) = p_0 + v_0 * (1 - exp(-gamma * t)) / gamma.
    /// </summary>
    public sealed class NewtonInterceptSolver : ITacticalPlanner
    {
        private readonly float _epsilon;
        private readonly int _maxIter;
        private readonly float _dampingGamma;
        private readonly float _maxHorizon;
        private readonly bool _throwOnNonConvergence;
        private readonly UtilityAISelector _utilitySelector = new UtilityAISelector();

        public string PlannerName => "NewtonIntercept";
        public float Epsilon => _epsilon;
        public int MaxIter => _maxIter;

        public NewtonInterceptSolver(
            float epsilon = 1e-4f,
            int maxIter = 25,
            float dampingGamma = 0.65f,
            float maxHorizon = 2.5f,
            bool throwOnNonConvergence = false)
        {
            if (epsilon <= 0f || float.IsNaN(epsilon))
                throw new OutOfDomainParameterException(nameof(epsilon), epsilon, "> 0");
            if (maxIter < 1)
                throw new OutOfDomainParameterException(nameof(maxIter), maxIter, ">= 1");

            _epsilon = epsilon;
            _maxIter = maxIter;
            _dampingGamma = MathF.Max(0f, dampingGamma);
            _maxHorizon = MathF.Max(0.2f, maxHorizon);
            _throwOnNonConvergence = throwOnNonConvergence;
        }

        public (Vector2D InterceptPoint, float TimeStar, int Iterations, float Residual) SolveIntercept(
            Vector2D agentPos,
            float agentSpeed,
            BallEntity ball)
        {
            if (ball == null) throw new ArgumentNullException(nameof(ball));
            if (agentSpeed <= 0.05f || float.IsNaN(agentSpeed))
                throw new OutOfDomainParameterException(nameof(agentSpeed), agentSpeed, "> 0.05 m/s");

            float initialDist = Vector2D.Distance(agentPos, ball.Position);
            if (initialDist < 1e-3f)
                return (ball.Position, 0f, 0, 0f);

            float closingSpeed = agentSpeed + ball.Velocity.Magnitude;
            float t = Math.Clamp(initialDist / closingSpeed, 0.02f, _maxHorizon);
            float residual = float.MaxValue;
            int iter = 0;

            for (iter = 1; iter <= _maxIter; iter++)
            {
                (Vector2D pBall, Vector2D vBall) = PredictDampedBall(ball.Position, ball.Velocity, _dampingGamma, t);
                Vector2D diff = pBall - agentPos;

                float g = diff.SqrMagnitude - (agentSpeed * agentSpeed * t * t);
                residual = MathF.Abs(g);
                if (residual <= _epsilon)
                {
                    return (pBall, t, iter, residual);
                }

                float dg = 2f * Vector2D.Dot(diff, vBall) - 2f * agentSpeed * agentSpeed * t;

                if (MathF.Abs(dg) < 1e-5f)
                {
                    t = Math.Clamp(t * 0.75f, 0.02f, _maxHorizon);
                }
                else
                {
                    float step = g / dg;
                    t = Math.Clamp(t - Math.Clamp(step, -0.8f, 0.8f), 0.01f, _maxHorizon);
                }
            }

            if (_throwOnNonConvergence && residual > _epsilon)
            {
                throw new NonConvergenceException(PlannerName, _maxIter, residual);
            }

            (Vector2D fallbackPos, _) = PredictDampedBall(ball.Position, ball.Velocity, _dampingGamma, t);
            return (fallbackPos, t, _maxIter, residual);
        }

        public TacticalPlan ComputePlan(
            PlayerDisc agent,
            BallEntity ball,
            Vector2D ownGoalCenter,
            Vector2D enemyGoalCenter,
            IReadOnlyList<PlayerDisc> allDiscs,
            IReadOnlyList<ObstacleEntity> obstacles,
            float aggression)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            if (ball == null) throw new ArgumentNullException(nameof(ball));

            DynamicTacticalRole role = ResolveEffectiveRole(agent, ball, allDiscs);
            float roleSpeed = DynamicRoleAssigner.GetRoleTargetSpeed(agent, role);

            if (role == DynamicTacticalRole.Sweeper)
            {
                return ComputeSweeperShotBlockPlan(agent, ball, ownGoalCenter, enemyGoalCenter, roleSpeed);
            }

            var (interceptPt, _, iters, res) = SolveIntercept(agent.Position, roleSpeed, ball);
            Vector2D bestTeammate = FindBestTeammatePosition(agent, allDiscs, enemyGoalCenter);
            AIActionType action = _utilitySelector.SelectBestAction(agent.Position, ball.Position, enemyGoalCenter, bestTeammate, aggression);

            Vector2D moveTarget = role == DynamicTacticalRole.Chaser
                ? ComputeChaserAlignAndRamTarget(agent.Position, interceptPt, enemyGoalCenter)
                : ComputeWingSupportTarget(agent, ball.Position, ownGoalCenter, enemyGoalCenter);

            Vector2D toMove = moveTarget - agent.Position;
            Vector2D desiredVel;
            if (toMove.Magnitude <= 0.06f)
            {
                desiredVel = Vector2D.Zero;
            }
            else if (role == DynamicTacticalRole.Chaser)
            {
                Vector2D steer = toMove - agent.Velocity * 0.16f;
                if (steer.SqrMagnitude < 1e-4f) steer = toMove;
                desiredVel = steer.Normalized * roleSpeed;
            }
            else
            {
                float smoothFactor = toMove.Magnitude < 0.7f ? (toMove.Magnitude / 0.7f) : 1.0f;
                desiredVel = toMove.Normalized * (roleSpeed * smoothFactor);
            }

            float distToBall = Vector2D.Distance(agent.Position, ball.Position);
            float distBallToGoal = Vector2D.Distance(ball.Position, enemyGoalCenter);
            bool inShootZone = distBallToGoal <= 5.4f && IsAlignedBehindBall(agent.Position, ball.Position, enemyGoalCenter, minCos: 0.65f);
            bool viableForwardPass = action == AIActionType.Pass
                && Vector2D.Distance(bestTeammate, enemyGoalCenter) + 1.8f < distBallToGoal
                && IsAlignedBehindBall(agent.Position, ball.Position, bestTeammate, minCos: 0.55f);

            // Ở giữa sân Bot dẫn bóng êm sát chân (canKick = false); chỉ tung cú sút/chuyền mạnh khi đã vào tầm dứt điểm hoặc có khe chuyền thoáng
            bool canKick = role == DynamicTacticalRole.Chaser
                && (inShootZone || viableForwardPass)
                && distToBall <= agent.EffectiveRadius + ball.Radius + 0.14f;
            bool shouldSkill = role == DynamicTacticalRole.Chaser
                && agent.Cooldown.IsReady
                && agent.Stamina >= agent.ActiveSkill.StaminaCost
                && ((canKick && distBallToGoal < 5.2f) ||
                    (agent.ActiveSkill.Name == "AccelerationBurst" && distToBall > 2.6f && distToBall < 4.4f));
            Vector2D kickDir = ComputeSmartKickDirection(agent, ball, enemyGoalCenter, bestTeammate, action);

            return new TacticalPlan(moveTarget, desiredVel, kickDir, canKick, shouldSkill, iters, res);
        }

        internal static DynamicTacticalRole ResolveEffectiveRole(
            PlayerDisc agent,
            BallEntity ball,
            IReadOnlyList<PlayerDisc> allDiscs)
        {
            if (agent.AssignedDynamicRole != DynamicTacticalRole.None)
                return agent.AssignedDynamicRole;

            if (agent.RoleTag == "Goalkeeper")
                return DynamicTacticalRole.Sweeper;

            return IsClosestOutfieldTeammateToBall(agent, ball, allDiscs)
                ? DynamicTacticalRole.Chaser
                : DynamicTacticalRole.Support;
        }

        /// <summary>
        /// [Vai trò 3: Sweeper / Hậu vệ thòng]
        /// Tự động lùi về đứng trên đường thẳng nối Quả bóng và Khung thành đội nhà để bịt góc sút.
        /// Chỉ lao lên phá bóng khi bóng lăn sát vào vòng cấm (< 2.65m).
        /// </summary>
        internal static TacticalPlan ComputeSweeperShotBlockPlan(
            PlayerDisc sweeper,
            BallEntity ball,
            Vector2D ownGoalCenter,
            Vector2D enemyGoalCenter,
            float roleSpeed)
        {
            Vector2D goalToBall = ball.Position - ownGoalCenter;
            float distGoalToBall = goalToBall.Magnitude;
            Vector2D target;

            if (distGoalToBall < 2.65f)
            {
                // Bóng lăn sát vào vòng cấm -> vòng nhẹ ra sau bóng rồi húc phá lên trên
                target = ComputeChaserAlignAndRamTarget(sweeper.Position, ball.Position, enemyGoalCenter);
            }
            else
            {
                // Đứng chặn ngay trên đường thẳng nối Khung thành nhà <-> Quả bóng
                Vector2D lineDir = distGoalToBall > 1e-4f
                    ? goalToBall * (1f / distGoalToBall)
                    : (ownGoalCenter.X > 0f ? -Vector2D.Right : Vector2D.Right);
                float guardDist = Math.Clamp(distGoalToBall * 0.28f, 1.35f, 2.95f);
                Vector2D rawPoint = ownGoalCenter + lineDir * guardDist;
                target = new Vector2D(
                    Math.Clamp(rawPoint.X, -7.2f, 7.2f),
                    Math.Clamp(rawPoint.Y, -2.6f, 2.6f));
            }

            Vector2D diff = target - sweeper.Position;
            float d = diff.Magnitude;
            Vector2D desiredVel;
            if (d <= 0.06f)
            {
                desiredVel = Vector2D.Zero;
            }
            else
            {
                // Giảm tốc êm khi đã vào đúng đường chặn góc sút để không trượt quá đà
                float arriveScale = d < 0.75f ? MathF.Max(0.25f, d / 0.75f) : 1.0f;
                desiredVel = diff.Normalized * (roleSpeed * arriveScale);
            }

            float distToBall = Vector2D.Distance(sweeper.Position, ball.Position);
            bool canClear = distGoalToBall < 2.85f
                && IsAlignedBehindBall(sweeper.Position, ball.Position, enemyGoalCenter, minCos: 0.0f)
                && distToBall <= sweeper.EffectiveRadius + ball.Radius + 0.20f;
            bool useDefenseSkill = distGoalToBall < 2.4f
                && distToBall < 1.35f
                && sweeper.Cooldown.IsReady
                && sweeper.Stamina >= sweeper.ActiveSkill.StaminaCost;
            Vector2D clearDir = (enemyGoalCenter - ball.Position).Normalized;
            if (clearDir.SqrMagnitude < 1e-4f) clearDir = ownGoalCenter.X > 0f ? -Vector2D.Right : Vector2D.Right;

            return new TacticalPlan(target, desiredVel, clearDir, canClear, useDefenseSkill, 1, d);
        }

        /// <summary>
        /// [Vai trò 1: Chaser ("Mine!")]
        /// Cua vòng rộng ra phía sau quả bóng sao cho Bot -> Bóng -> Khung thành đối thủ thẳng hàng, rồi mới lao thẳng vào húc!
        /// </summary>
        internal static Vector2D ComputeChaserAlignAndRamTarget(
            Vector2D agentPos,
            Vector2D ballTargetPos,
            Vector2D enemyGoalCenter)
        {
            Vector2D attackDir = (enemyGoalCenter - ballTargetPos).Normalized;
            if (attackDir.SqrMagnitude < 1e-4f) return ballTargetPos;

            Vector2D agentToBall = ballTargetPos - agentPos;
            float dist = agentToBall.Magnitude;
            float cosAlign = dist > 1e-4f ? Vector2D.Dot(agentToBall * (1f / dist), attackDir) : 1f;

            // 1. Khi đã thẳng hàng Bot -> Bóng -> Khung thành đối thủ (góc lệch < ~25 độ): LAO THẲNG VÀO HÚC XUYÊN QUA BÓNG!
            if (cosAlign >= 0.90f)
            {
                return ballTargetPos + attackDir * 0.45f;
            }

            // 2. Khi đang ở lệch phía trước bóng (giữa bóng và khung thành đối phương): cua vòng rộng kiểu AI Easy (không đá phản lưới, không bị khựng!)
            if (dist < 2.6f && cosAlign < 0.18f)
            {
                float dy = agentPos.Y - ballTargetPos.Y;
                float sideY;
                if (ballTargetPos.Y > 3.1f)
                    sideY = -1f;
                else if (ballTargetPos.Y < -3.1f)
                    sideY = 1f;
                else if (dy > 0.22f)
                    sideY = 1f;
                else if (dy < -0.22f)
                    sideY = -1f;
                else
                    sideY = ballTargetPos.Y >= 0f ? -1f : 1f;

                return new Vector2D(
                    Math.Clamp(ballTargetPos.X - attackDir.X * 0.85f, -7.5f, 7.5f),
                    Math.Clamp(ballTargetPos.Y + sideY * 0.92f, -4.05f, 4.05f));
            }

            // 3. Đang ở nửa sau bóng nhưng chưa thẳng hàng -> lùi vào điểm căn ngắm offset phía sau bóng để chỉnh thẳng trục sút
            float alignOffset = Math.Clamp(dist * 0.50f, 0.44f, 0.80f);
            return new Vector2D(
                Math.Clamp(ballTargetPos.X - attackDir.X * alignOffset, -7.6f, 7.6f),
                Math.Clamp(ballTargetPos.Y - attackDir.Y * alignOffset, -4.15f, 4.15f));
        }

        /// <summary>
        /// [Vai trò 2: Support (Hỗ trợ tấn công)]
        /// Giữ khoảng cách an toàn không tranh bóng của đồng đội, chạy song song sang cánh trống hoặc dâng gần vòng cấm đối phương chờ bóng bật ra.
        /// </summary>
        internal static Vector2D ComputeWingSupportTarget(
            PlayerDisc agent,
            Vector2D ballPos,
            Vector2D ownGoalCenter,
            Vector2D enemyGoalCenter)
        {
            float attackSign = enemyGoalCenter.X > ownGoalCenter.X ? 1f : -1f;
            // Dâng lên song song hoặc đón đầu gần vòng cấm đối phương
            float targetX = Math.Clamp(ballPos.X + attackSign * 1.55f, -5.8f, 5.8f);
            // Chọn hành lang cánh trống đối diện vị trí Y của bóng
            float openWingY = ballPos.Y >= 0f ? -2.25f : 2.25f;
            return new Vector2D(targetX, openWingY);
        }

        internal static bool IsAlignedBehindBall(Vector2D agentPos, Vector2D ballPos, Vector2D enemyGoalCenter, float minCos)
        {
            Vector2D attackDir = (enemyGoalCenter - ballPos).Normalized;
            Vector2D agentToBall = ballPos - agentPos;
            if (agentToBall.SqrMagnitude < 1e-5f || attackDir.SqrMagnitude < 1e-5f) return true;
            return Vector2D.Dot(agentToBall.Normalized, attackDir) >= minCos;
        }

        internal static bool IsClosestOutfieldTeammateToBall(
            PlayerDisc self,
            BallEntity ball,
            IReadOnlyList<PlayerDisc> allDiscs)
        {
            if (allDiscs == null || allDiscs.Count == 0) return true;
            float myDist = Vector2D.Distance(self.Position, ball.Position);

            for (int i = 0; i < allDiscs.Count; i++)
            {
                PlayerDisc other = allDiscs[i];
                if (other == null || ReferenceEquals(other, self) || other.Team != self.Team) continue;
                if (other.RoleTag == "Goalkeeper") continue;

                float otherDist = Vector2D.Distance(other.Position, ball.Position);
                if (otherDist < myDist - 0.05f)
                    return false;
            }
            return true;
        }

        internal static Vector2D ComputeSmartKickDirection(
            PlayerDisc agent,
            BallEntity ball,
            Vector2D enemyGoalCenter,
            Vector2D bestTeammate,
            AIActionType action)
        {
            if (action == AIActionType.Pass && Vector2D.Distance(bestTeammate, enemyGoalCenter) + 1.4f < Vector2D.Distance(agent.Position, enemyGoalCenter))
            {
                Vector2D passDir = (bestTeammate - ball.Position).Normalized;
                if (passDir.SqrMagnitude > 1e-4f) return passDir;
            }

            float cornerOffsetY = ball.Position.Y >= 0f ? -0.38f : 0.38f;
            Vector2D aimGoal = new Vector2D(enemyGoalCenter.X, enemyGoalCenter.Y + cornerOffsetY);
            Vector2D shotDir = (aimGoal - ball.Position).Normalized;
            if (shotDir.SqrMagnitude < 1e-4f)
                shotDir = (enemyGoalCenter - agent.Position).Normalized;
            return shotDir;
        }

        internal static (Vector2D Pos, Vector2D Vel) PredictDampedBall(Vector2D p0, Vector2D v0, float gamma, float t)
        {
            if (gamma < 1e-4f)
                return (p0 + v0 * t, v0);
            float exp = MathF.Exp(-gamma * t);
            Vector2D pos = p0 + v0 * ((1f - exp) / gamma);
            Vector2D vel = v0 * exp;
            return (pos, vel);
        }

        internal static Vector2D FindBestTeammatePosition(PlayerDisc self, IReadOnlyList<PlayerDisc> allDiscs, Vector2D enemyGoal)
        {
            if (allDiscs == null) return enemyGoal;
            Vector2D best = enemyGoal;
            float bestDist = float.MaxValue;
            for (int i = 0; i < allDiscs.Count; i++)
            {
                var d = allDiscs[i];
                if (d == null || ReferenceEquals(d, self) || d.Team != self.Team) continue;
                if (d.AssignedDynamicRole == DynamicTacticalRole.Sweeper || d.RoleTag == "Goalkeeper") continue;
                float dist = Vector2D.Distance(d.Position, enemyGoal);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = d.Position;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// [TV2 Phương pháp 2] Quy hoạch Trường thế Nhân tạo (Artificial Potential Field - APF) kết hợp Phân vai Động 3v3:
    ///   F_total = F_attractive(roleTarget) + Sum_j F_repulsive(obstacle_j) + Sum_k F_separation(teammate_k).
    /// </summary>
    public sealed class PotentialFieldPlanner : ITacticalPlanner
    {
        private readonly float _attractiveGain;
        private readonly float _obstacleRepulsiveGain;
        private readonly float _teammateSeparationGain;
        private readonly UtilityAISelector _utilitySelector = new UtilityAISelector();

        public string PlannerName => "PotentialField";

        public PotentialFieldPlanner(
            float attractiveGain = 2.8f,
            float obstacleRepulsiveGain = 4.2f,
            float teammateSeparationGain = 2.8f)
        {
            _attractiveGain = MathF.Max(0.1f, attractiveGain);
            _obstacleRepulsiveGain = MathF.Max(0f, obstacleRepulsiveGain);
            _teammateSeparationGain = MathF.Max(0f, teammateSeparationGain);
        }

        public TacticalPlan ComputePlan(
            PlayerDisc agent,
            BallEntity ball,
            Vector2D ownGoalCenter,
            Vector2D enemyGoalCenter,
            IReadOnlyList<PlayerDisc> allDiscs,
            IReadOnlyList<ObstacleEntity> obstacles,
            float aggression)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            if (ball == null) throw new ArgumentNullException(nameof(ball));

            DynamicTacticalRole role = NewtonInterceptSolver.ResolveEffectiveRole(agent, ball, allDiscs);
            float roleSpeed = DynamicRoleAssigner.GetRoleTargetSpeed(agent, role);

            if (role == DynamicTacticalRole.Sweeper)
            {
                return NewtonInterceptSolver.ComputeSweeperShotBlockPlan(agent, ball, ownGoalCenter, enemyGoalCenter, roleSpeed);
            }

            Vector2D teammatePos = NewtonInterceptSolver.FindBestTeammatePosition(agent, allDiscs, enemyGoalCenter);
            AIActionType action = _utilitySelector.SelectBestAction(agent.Position, ball.Position, enemyGoalCenter, teammatePos, aggression);

            Vector2D leadBall = ball.Position + ball.Velocity * 0.20f;
            Vector2D anchorTarget = role == DynamicTacticalRole.Chaser
                ? NewtonInterceptSolver.ComputeChaserAlignAndRamTarget(agent.Position, leadBall, enemyGoalCenter)
                : NewtonInterceptSolver.ComputeWingSupportTarget(agent, leadBall, ownGoalCenter, enemyGoalCenter);

            // 1. Lực hút về mục tiêu chiến thuật của vai trò hiện tại (kèm bù trượt quán tính ngang cho Chaser khi cua vòng)
            Vector2D toTarget = anchorTarget - agent.Position;
            float distToTarget = toTarget.Magnitude;
            Vector2D pdSteer = role == DynamicTacticalRole.Chaser ? (toTarget - agent.Velocity * 0.16f) : toTarget;
            if (pdSteer.SqrMagnitude < 1e-4f) pdSteer = toTarget;
            Vector2D totalForce = distToTarget > 0.04f
                ? pdSteer.Normalized * (_attractiveGain * MathF.Max(1.2f, distToTarget))
                : Vector2D.Zero;

            // 2. Lực đẩy từ chướng ngại vật (phục vụ kiểm thử trường thế / kịch bản đặc biệt)
            if (obstacles != null)
            {
                for (int i = 0; i < obstacles.Count; i++)
                {
                    if (obstacles[i] != null)
                        totalForce += obstacles[i].ComputeRepulsiveForce(agent.Position, 2.3f, _obstacleRepulsiveGain);
                }
            }

            // 3. Lực tách giãn đồng đội giữ cự ly đội hình 3v3 tự nhiên, tránh bu chụm 1 chỗ
            if (allDiscs != null)
            {
                float sepRadius = role == DynamicTacticalRole.Chaser ? 1.55f : 2.35f;
                for (int i = 0; i < allDiscs.Count; i++)
                {
                    PlayerDisc mate = allDiscs[i];
                    if (mate == null || ReferenceEquals(mate, agent) || mate.Team != agent.Team) continue;
                    Vector2D sep = agent.Position - mate.Position;
                    float d = sep.Magnitude;
                    if (d > 1e-3f && d < sepRadius)
                    {
                        totalForce += sep.Normalized * (_teammateSeparationGain * (sepRadius - d) / d);
                    }
                }
            }

            Vector2D desiredVel;
            if (totalForce.Magnitude <= 0.04f)
            {
                desiredVel = Vector2D.Zero;
            }
            else if (role == DynamicTacticalRole.Chaser)
            {
                desiredVel = totalForce.Normalized * roleSpeed;
            }
            else
            {
                // Support giảm tốc êm khi đã vào vị trí cánh trống (không trượt quá đà)
                float arriveScale = distToTarget < 0.8f ? MathF.Max(0.2f, distToTarget / 0.8f) : 1.0f;
                desiredVel = totalForce.Normalized * (roleSpeed * arriveScale);
            }

            float distToBall = Vector2D.Distance(agent.Position, ball.Position);
            float distBallToGoal = Vector2D.Distance(ball.Position, enemyGoalCenter);
            bool inShootZone = distBallToGoal <= 5.4f && NewtonInterceptSolver.IsAlignedBehindBall(agent.Position, ball.Position, enemyGoalCenter, minCos: 0.65f);
            bool viableForwardPass = action == AIActionType.Pass
                && Vector2D.Distance(teammatePos, enemyGoalCenter) + 1.8f < distBallToGoal
                && NewtonInterceptSolver.IsAlignedBehindBall(agent.Position, ball.Position, teammatePos, minCos: 0.55f);

            // Ở giữa sân Bot dẫn bóng êm sát chân (canKick = false); chỉ tung cú sút/chuyền mạnh khi đã vào tầm dứt điểm hoặc có khe chuyền thoáng
            bool canKick = role == DynamicTacticalRole.Chaser
                && (inShootZone || viableForwardPass)
                && distToBall <= agent.EffectiveRadius + ball.Radius + 0.14f;
            bool shouldSkill = role == DynamicTacticalRole.Chaser
                && agent.Cooldown.IsReady
                && agent.Stamina >= agent.ActiveSkill.StaminaCost
                && ((canKick && distBallToGoal < 5.2f) ||
                    (agent.ActiveSkill.Name == "AccelerationBurst" && distToBall > 2.6f && distToBall < 4.4f));
            Vector2D kickDir = NewtonInterceptSolver.ComputeSmartKickDirection(agent, ball, enemyGoalCenter, teammatePos, action);

            return new TacticalPlan(anchorTarget, desiredVel, kickDir, canKick, shouldSkill, 1, distToTarget);
        }
    }

    /// <summary>
    /// Lớp tiện ích tương thích với các lớp AI Strategy hiện có, ủy quyền tính điểm đón lõng sang NewtonInterceptSolver.
    /// </summary>
    public class InterceptCalculator
    {
        private readonly NewtonInterceptSolver _newtonSolver = new NewtonInterceptSolver(1e-3f, 15, 0.55f);

        public Vector2D PredictInterceptPoint(Vector2D aiPos, float aiSpeed, BallEntity ball, float maxLookAhead = 1.5f)
        {
            if (ball == null) return aiPos;
            if (aiSpeed <= 0.05f) return ball.Position;
            var (pt, t, _, _) = _newtonSolver.SolveIntercept(aiPos, aiSpeed, ball);
            if (t > maxLookAhead)
                return ball.Position + ball.Velocity * maxLookAhead;
            return pt;
        }
    }
}
