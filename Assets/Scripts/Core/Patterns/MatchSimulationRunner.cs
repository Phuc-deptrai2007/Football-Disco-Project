using System;
using System.Collections.Generic;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Bộ điều phối liên phân hệ TV1 <-> TV2 (SRP: Chỉ điều phối vòng lặp bước đơn)]
    /// Lắp ráp qua Constructor Injection (DIP):
    ///   - TV1: IPhysicsSolver + ICollisionEngine
    ///   - TV2: ITacticalPlanner + IRoleAssigner + IAIBehavior + MatchStateMachine + IMatchEventPublisher
    ///   - Dùng chung: IRng (Seed tất định), ArenaBounds, PhysicsMaterialSpec, MatchTuningConfig.
    /// Không phụ thuộc UnityEngine -> chạy hoàn toàn độc lập ở chế độ Headless Test & Benchmark.
    /// </summary>
    public class MatchSimulationRunner
    {
        private IPhysicsSolver _physicsSolver;
        private readonly IPhysicsSolver _referenceRk4Solver = new RungeKutta4Solver();
        private readonly ICollisionEngine _collisionEngine;
        private ITacticalPlanner _tacticalPlanner;
        private readonly IRoleAssigner _roleAssigner;
        private readonly IMatchEventPublisher _eventBus;
        private readonly IRng _rng;

        private readonly List<PlayerDisc> _allDiscs = new List<PlayerDisc>();
        private readonly Dictionary<PlayerDisc, IAIBehavior> _aiBehaviors = new Dictionary<PlayerDisc, IAIBehavior>();
        private readonly List<ObstacleEntity> _obstacles = new List<ObstacleEntity>();
        private readonly List<SimulationTelemetryStep> _telemetryHistory = new List<SimulationTelemetryStep>();
        private readonly HashSet<PlayerDisc> _humanControlledDiscs = new HashSet<PlayerDisc>();

        private BallEntity _shadowReferenceBall;
        private int _stepCounter;
        private float _elapsedSimTime;

        public MatchStateMachine StateMachine { get; }
        public GameMode Mode { get; private set; } = GameMode.Campaign;
        public AIDifficulty Difficulty { get; private set; } = AIDifficulty.Easy;
        public MatchTuningConfig Tuning { get; private set; } = new MatchTuningConfig();
        public BallEntity Ball { get; private set; }
        public ArenaBounds Bounds { get; private set; }
        public PhysicsMaterialSpec Material { get; private set; }
        public GoalFrame LeftGoal { get; private set; }
        public GoalFrame RightGoal { get; private set; }

        public IPhysicsSolver ActiveSolver => _physicsSolver;
        public ITacticalPlanner ActivePlanner => _tacticalPlanner;
        public IRoleAssigner RoleAssigner => _roleAssigner;
        public IRng Rng => _rng;
        public int StepCount => _stepCounter;
        public float ElapsedTime => _elapsedSimTime;

        public IReadOnlyList<PlayerDisc> AllDiscs => _allDiscs;
        public IReadOnlyList<ObstacleEntity> Obstacles => _obstacles;
        public IReadOnlyList<SimulationTelemetryStep> TelemetryHistory => _telemetryHistory;

        public int MaxTelemetrySamples { get; set; } = 600;

        public MatchSimulationRunner(
            IPhysicsSolver physicsSolver,
            ICollisionEngine collisionEngine,
            ITacticalPlanner tacticalPlanner,
            IMatchEventPublisher eventBus,
            IRng rng,
            float matchDurationSeconds = 180f,
            IRoleAssigner roleAssigner = null)
        {
            _physicsSolver = physicsSolver ?? throw new ArgumentNullException(nameof(physicsSolver));
            _collisionEngine = collisionEngine ?? throw new ArgumentNullException(nameof(collisionEngine));
            _tacticalPlanner = tacticalPlanner ?? throw new ArgumentNullException(nameof(tacticalPlanner));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _roleAssigner = roleAssigner ?? DynamicRoleAssigner.DefaultInstance;

            StateMachine = new MatchStateMachine(_eventBus, matchDurationSeconds);
            Bounds = new ArenaBounds();
            Material = new PhysicsMaterialSpec("Classic");
            LeftGoal = new GoalFrame(Team.Blue, -Bounds.HalfWidth, Bounds.GoalHalfWidth);
            RightGoal = new GoalFrame(Team.Red, Bounds.HalfWidth, Bounds.GoalHalfWidth);
            Ball = new BallEntity(Vector2D.Zero);
            _shadowReferenceBall = Ball.Clone();
        }

        public void LoadSetup(MatchSetupBundle bundle, BallEntity customBall = null)
        {
            if (bundle == null) throw new ArgumentNullException(nameof(bundle));

            Mode = bundle.Mode;
            Difficulty = bundle.Difficulty;
            Tuning = bundle.Tuning ?? new MatchTuningConfig();
            Bounds = bundle.Bounds ?? new ArenaBounds();
            Material = bundle.Material ?? new PhysicsMaterialSpec("Classic");
            LeftGoal = bundle.LeftGoal ?? new GoalFrame(Team.Blue, -Bounds.HalfWidth, Bounds.GoalHalfWidth);
            RightGoal = bundle.RightGoal ?? new GoalFrame(Team.Red, Bounds.HalfWidth, Bounds.GoalHalfWidth);

            _allDiscs.Clear();
            _aiBehaviors.Clear();
            _obstacles.Clear();
            _humanControlledDiscs.Clear();

            RegisterTeamEntries(bundle.BlueTeam);
            RegisterTeamEntries(bundle.EnemyTeam);
            foreach (var obs in bundle.Obstacles) _obstacles.Add(obs);

            Ball = customBall ?? new BallEntity(Vector2D.Zero);
            _shadowReferenceBall = Ball.Clone();
            _telemetryHistory.Clear();
            _stepCounter = 0;
            _elapsedSimTime = 0f;
            _roleAssigner.AssignRoles(_allDiscs, _humanControlledDiscs, Ball, LeftGoal.Center, RightGoal.Center);

            if (bundle.MatchDurationSeconds >= 10f && MathF.Abs(bundle.MatchDurationSeconds - 180f) > 0.1f)
            {
                StateMachine.SetMatchDuration(bundle.MatchDurationSeconds);
            }
            StateMachine.EnableGoldenGoalOvertime = bundle.EnableGoldenGoalOvertime;
            StateMachine.ResetMatch();
        }

        private void RegisterTeamEntries(List<(PlayerDisc Disc, IAIBehavior AI)> teamEntries)
        {
            if (teamEntries == null) return;
            for (int i = 0; i < teamEntries.Count; i++)
            {
                var (disc, ai) = teamEntries[i];
                if (disc == null) continue;
                _allDiscs.Add(disc);
                if (ai != null) _aiBehaviors[disc] = ai;
            }
        }

        public IAIBehavior GetAssignedBehavior(PlayerDisc disc)
            => (disc != null && _aiBehaviors.TryGetValue(disc, out var ai)) ? ai : null;

        public void SetHumanControlled(PlayerDisc disc, bool isHuman)
        {
            if (disc == null) return;
            if (isHuman)
            {
                _humanControlledDiscs.Add(disc);
                disc.BaseMoveSpeed = Tuning.playerReferenceSpeed;
                disc.AssignedDynamicRole = DynamicTacticalRole.None;
            }
            else
            {
                _humanControlledDiscs.Remove(disc);
                disc.BaseMoveSpeed = disc.RoleTag == "Goalkeeper" ? Tuning.sweeperSpeed : Tuning.chaserSpeed;
            }

            if (Ball != null && LeftGoal != null && RightGoal != null)
            {
                _roleAssigner.AssignRoles(_allDiscs, _humanControlledDiscs, Ball, LeftGoal.Center, RightGoal.Center);
            }
        }

        public void RefreshDynamicRolesAndShadowBall()
        {
            LeftGoal?.ResetMotion();
            RightGoal?.ResetMotion();
            if (Ball != null && LeftGoal != null && RightGoal != null)
            {
                _roleAssigner.AssignRoles(_allDiscs, _humanControlledDiscs, Ball, LeftGoal.Center, RightGoal.Center);
            }
            if (Ball != null)
            {
                _shadowReferenceBall = Ball.Clone();
            }
        }

        public void SetPhysicsSolver(IPhysicsSolver solver)
            => _physicsSolver = solver ?? throw new ArgumentNullException(nameof(solver));

        public void SetTacticalPlanner(ITacticalPlanner planner)
            => _tacticalPlanner = planner ?? throw new ArgumentNullException(nameof(planner));

        public void ExecuteCommand(ISimulationCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            command.Execute();
        }

        public void SynchronizeRestoredClockAndShadowBall(int stepCounter, float elapsedSimTime)
        {
            _stepCounter = Math.Max(0, stepCounter);
            _elapsedSimTime = MathF.Max(0f, elapsedSimTime);
            if (Ball != null) _shadowReferenceBall = Ball.Clone();
        }

        /// <summary>
        /// Thực thi đúng 1 bước tính đơn (Step-by-step) đã được phân rã SRP thành 4 giai đoạn ngắn gọn, rõ ràng.
        /// </summary>
        public SimulationTelemetryStep Step(float deltaTime, bool allowWhenPaused = false)
        {
            SolverGuard.ValidateTimeStep(deltaTime);

            if (StateMachine.CurrentState == MatchState.Ended)
                return RecordTelemetry();
            if (StateMachine.CurrentState == MatchState.Paused && !allowWhenPaused)
                return RecordTelemetry();

            PlanAgentsAndRoles(deltaTime);
            StepPhysicsWithAntiTunneling(deltaTime);
            EvaluateGoalsAndClock(deltaTime, allowWhenPaused);

            _stepCounter++;
            _elapsedSimTime += deltaTime;
            return RecordTelemetry();
        }

        private void PlanAgentsAndRoles(float deltaTime)
        {
            LeftGoal.StepMotion(deltaTime);
            RightGoal.StepMotion(deltaTime);
            _roleAssigner.AssignRoles(_allDiscs, _humanControlledDiscs, Ball, LeftGoal.Center, RightGoal.Center);

            for (int i = 0; i < _allDiscs.Count; i++)
            {
                PlayerDisc disc = _allDiscs[i];
                disc.Tick(deltaTime);
                if (_humanControlledDiscs.Contains(disc)) continue;

                PlanSingleAgent(disc);
            }
        }

        private void PlanSingleAgent(PlayerDisc disc)
        {
            Vector2D ownGoal = disc.Team == Team.Blue ? LeftGoal.Center : RightGoal.Center;
            Vector2D enemyGoal = disc.Team == Team.Blue ? RightGoal.Center : LeftGoal.Center;
            IAIBehavior roleBehavior = GetAssignedBehavior(disc);

            float diffAggrBoost = Difficulty == AIDifficulty.Hard ? 0.14f : (Difficulty == AIDifficulty.Normal ? 0.07f : 0f);
            float aggr = disc.AssignedDynamicRole == DynamicTacticalRole.Sweeper
                ? Math.Clamp(0.25f + diffAggrBoost * 0.5f, 0.2f, 0.5f)
                : Math.Clamp((roleBehavior?.Config != null ? roleBehavior.Config.aggression : 0.80f) + diffAggrBoost, 0.15f, 1.0f);

            TacticalPlan plan = _tacticalPlanner.ComputePlan(disc, Ball, ownGoal, enemyGoal, _allDiscs, _obstacles, aggr);

            Vector2D desiredVel = plan.DesiredVelocity;
            Vector2D kickDir = plan.KickDirection;
            bool shouldKick = plan.ShouldKick;
            bool shouldUseSkill = plan.ShouldUseSkill;

            if (roleBehavior != null)
            {
                Vector2D matePos = NewtonInterceptSolver.FindBestTeammatePosition(disc, _allDiscs, enemyGoal);
                AIDecision roleDecision = roleBehavior.Decide(disc, Ball, ownGoal, enemyGoal, matePos);

                if (disc.RoleTag == "Goalkeeper")
                {
                    desiredVel = roleDecision.DesiredVelocity;
                    shouldKick = roleDecision.ShouldKick;
                }
                if (roleDecision.KickDirection.SqrMagnitude > 1e-4f && disc.AssignedDynamicRole == DynamicTacticalRole.Chaser)
                {
                    kickDir = ((plan.KickDirection * 0.65f) + (roleDecision.KickDirection * 0.35f)).Normalized;
                }
                shouldUseSkill = shouldUseSkill || (roleDecision.PreferSkill && disc.AssignedDynamicRole != DynamicTacticalRole.Support);
            }

            float discZone = ComputeZoneFriction(disc.Position);
            float gamma = SemiImplicitEulerSolver.ComputeDiscLinearDamping(disc, Material, discZone);
            disc.DriveAcceleration = gamma > 0.1f
                ? desiredVel * gamma
                : (desiredVel - disc.Velocity) * 4.4f;

            if (shouldUseSkill && disc.Cooldown.IsReady && disc.Stamina >= disc.ActiveSkill.StaminaCost)
            {
                float baseSkillKick = roleBehavior?.Config != null && roleBehavior.Config.kickPower > 1f
                    ? roleBehavior.Config.kickPower * 0.88f
                    : Tuning.botBaseRamSpeed;
                ExecuteCommand(new ActivateSkillCommand(disc, Ball, baseSkillKick, Tuning.skillActivationRange, kickDir, _eventBus));
            }

            if (shouldKick)
            {
                float roleKickBase = (roleBehavior?.Config != null && roleBehavior.Config.kickPower > 1f)
                    ? Math.Clamp(roleBehavior.Config.kickPower * 0.90f, 7.6f, 9.4f)
                    : Tuning.botBaseRamSpeed;
                float ramBallSpeed = roleKickBase * disc.EffectiveKickMultiplier;
                if (Ball.Velocity.Magnitude < ramBallSpeed)
                {
                    Ball.Velocity = (kickDir * ramBallSpeed).ClampMagnitude(Tuning.maxBallSpeed);
                }
                Ball.Spin = Math.Clamp(Ball.Spin + disc.GetBonusSpinOnKick() * 0.25f, -3.5f, 3.5f);
            }
        }

        /// <summary>
        /// Tự động chia bước con vật lý (Anti-Tunneling Sub-stepping) khi h lớn (VD: h = 0.05s) và tốc độ bóng cao (10.5 m/s),
        /// đảm bảo quãng đường dịch chuyển mỗi bước con luôn nhỏ hơn bán kính bóng để không bao giờ xuyên qua vật cản hay tường.
        /// </summary>
        private void StepPhysicsWithAntiTunneling(float deltaTime)
        {
            int subSteps = ComputePhysicsSubStepCount(deltaTime);
            float subDt = deltaTime / subSteps;

            for (int s = 0; s < subSteps; s++)
            {
                IntegrateSinglePhysicsSubStep(subDt);
            }
        }

        private int ComputePhysicsSubStepCount(float deltaTime)
        {
            float maxTravelInStep = Ball.Velocity.Magnitude * deltaTime;
            float safeTravelLimit = MathF.Max(0.10f, Ball.Radius * 0.75f);

            // Chỉ chia nhỏ bước con khi thật sự có nguy cơ xuyên vật cản/tường hoặc khi h vượt ngưỡng lớn (> 0.022s)
            if (maxTravelInStep <= safeTravelLimit && deltaTime <= 0.022f)
                return 1;

            int bySpeed = (int)MathF.Ceiling(maxTravelInStep / safeTravelLimit);
            int byStepCap = (int)MathF.Ceiling(deltaTime / MathF.Max(0.005f, Tuning.maxPhysicsSubStep));
            return Math.Clamp(Math.Max(bySpeed, byStepCap), 1, 12);
        }

        private void IntegrateSinglePhysicsSubStep(float subDt)
        {
            float ballZoneFriction = ComputeZoneFriction(Ball.Position);
            _physicsSolver.StepBall(Ball, Material, ballZoneFriction, subDt);

            float halfDt = subDt * 0.5f;
            _referenceRk4Solver.StepBall(_shadowReferenceBall, Material, ballZoneFriction, halfDt);
            _referenceRk4Solver.StepBall(_shadowReferenceBall, Material, ballZoneFriction, halfDt);

            for (int i = 0; i < _allDiscs.Count; i++)
            {
                PlayerDisc d = _allDiscs[i];
                float discZone = ComputeZoneFriction(d.Position);
                _physicsSolver.StepDisc(d, Material, discZone, subDt);
                _collisionEngine.ResolveDiscWallCollision(d, Bounds, Material.WallRestitution);
            }

            bool ballCollided = ResolveAllSubStepCollisions();
            if (ballCollided)
            {
                _shadowReferenceBall = Ball.Clone();
            }
        }

        private bool ResolveAllSubStepCollisions()
        {
            bool ballCollided = false;
            for (int i = 0; i < _allDiscs.Count; i++)
            {
                for (int j = i + 1; j < _allDiscs.Count; j++)
                {
                    _collisionEngine.ResolveDiscDiscCollision(_allDiscs[i], _allDiscs[j], Tuning.discDiscRestitution);
                }

                float approachSpeed = (Ball.Velocity - _allDiscs[i].Velocity).Magnitude;
                if (_collisionEngine.ResolveDiscBallCollision(_allDiscs[i], Ball, Material.DiscBallRestitution))
                {
                    // Chạm bóng thụ động tuân thủ 100% va chạm mềm (e = 0.16): bóng dính sát mũi giày để rê dắt mượt,
                    // chỉ phát âm thanh chạm bóng khi tốc độ tiếp cận đủ rõ (tránh dội âm liên tục khi đang dẫn bóng sát chân)
                    ballCollided = true;
                    if (approachSpeed >= Tuning.minCollisionSfxSpeed)
                    {
                        _eventBus.PublishCollision("DiscBall", Ball.Position);
                    }
                }
            }

            for (int i = 0; i < _obstacles.Count; i++)
            {
                if (_collisionEngine.ResolveBallObstacleCollision(Ball, _obstacles[i]))
                {
                    ballCollided = true;
                    _eventBus.PublishCollision(_obstacles[i].Type, Ball.Position);
                }
            }

            if (_collisionEngine.ResolveBallWallCollision(Ball, Bounds, LeftGoal, RightGoal, Material.WallRestitution))
            {
                ballCollided = true;
                _eventBus.PublishCollision(_collisionEngine.LastWallHitWasGoalPost ? "GoalPost" : "Wall", Ball.Position);
            }

            return ballCollided;
        }

        private void EvaluateGoalsAndClock(float deltaTime, bool allowWhenPaused)
        {
            if (StateMachine.CurrentState == MatchState.Playing)
            {
                bool suddenEnd = MatchRulesEngine.ShouldEndOnFirstGoal(Mode) || StateMachine.IsGoldenGoalOvertime;
                if (RightGoal.IsGoalScored(Ball))
                {
                    StateMachine.RegisterGoal(Team.Blue);
                    if (suddenEnd) StateMachine.ForceEndMatch();
                }
                else if (LeftGoal.IsGoalScored(Ball))
                {
                    StateMachine.RegisterGoal(Team.Red);
                    if (suddenEnd) StateMachine.ForceEndMatch();
                }
                else
                {
                    StateMachine.Tick(deltaTime);
                }
            }
            else if (allowWhenPaused && StateMachine.CurrentState == MatchState.Paused)
            {
                bool suddenEnd = MatchRulesEngine.ShouldEndOnFirstGoal(Mode) || StateMachine.IsGoldenGoalOvertime;
                if (RightGoal.IsGoalScored(Ball))
                {
                    StateMachine.SetPaused(false);
                    StateMachine.RegisterGoal(Team.Blue);
                    if (suddenEnd) StateMachine.ForceEndMatch();
                }
                else if (LeftGoal.IsGoalScored(Ball))
                {
                    StateMachine.SetPaused(false);
                    StateMachine.RegisterGoal(Team.Red);
                    if (suddenEnd) StateMachine.ForceEndMatch();
                }
                else
                {
                    StateMachine.ConsumeTimeWhilePaused(deltaTime);
                }
            }
        }

        private float ComputeZoneFriction(Vector2D pos)
        {
            float mult = 1.0f;
            for (int i = 0; i < _obstacles.Count; i++)
            {
                mult *= _obstacles[i].EvaluateZoneFrictionMultiplier(pos);
            }
            return mult;
        }

        public SimulationTelemetryStep RecordTelemetry()
        {
            float totalEnergy = Ball.KineticEnergy;
            Vector2D totalMom = Ball.LinearMomentum;

            for (int i = 0; i < _allDiscs.Count; i++)
            {
                totalEnergy += _allDiscs[i].KineticEnergy;
                totalMom += _allDiscs[i].LinearMomentum;
            }

            float trajErr = Vector2D.Distance(Ball.Position, _shadowReferenceBall.Position);
            var step = new SimulationTelemetryStep(
                _stepCounter,
                _elapsedSimTime,
                totalEnergy,
                totalMom.Magnitude,
                Ball.Velocity.Magnitude,
                Ball.Spin,
                trajErr,
                _physicsSolver.SolverName,
                _tacticalPlanner.PlannerName);

            _telemetryHistory.Add(step);
            if (_telemetryHistory.Count > MaxTelemetrySamples)
            {
                _telemetryHistory.RemoveAt(0);
            }
            _eventBus.PublishTelemetry(step);
            return step;
        }

        public static List<BenchmarkResultRow> RunCrossBenchmark(
            IReadOnlyList<int> sizesN,
            int stepsPerRun = 120,
            float dt = 0.01f,
            ulong seed = 202604090UL)
            => SimulationBenchmarkSuite.RunCrossBenchmark(sizesN, stepsPerRun, dt, seed);
    }
}
