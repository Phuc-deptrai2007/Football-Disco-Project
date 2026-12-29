using NUnit.Framework;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Tests
{
    /// <summary>
    /// [TV2 Unit Tests - 10 Tests] Kiểm thử đơn vị Phân hệ Chiến thuật AI (NewtonIntercept, PotentialField, UtilityAI),
    /// Máy trạng thái rời rạc (MatchStateMachine Guards) và ≥2 ca Fake/Stub cô lập phân hệ vật lý TV1.
    /// </summary>
    [TestFixture]
    public class TV2_TacticsAndStateTests
    {
        private const float Eps = 1e-3f;

        // --- Test Doubles cô lập TV1 (FakePhysicsSolver & NoOpCollisionEngine) ---
        private sealed class FakeKinematicSolver : IPhysicsSolver
        {
            public string SolverName => "FakeKinematic";
            public int TheoreticalOrder => 1;
            public int DiscStepsCount { get; private set; }

            public void StepBall(BallEntity ball, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
            {
                ball.Position += ball.Velocity * deltaTime;
            }

            public void StepDisc(PlayerDisc disc, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
            {
                DiscStepsCount++;
                disc.Position += disc.Velocity * deltaTime;
            }
        }

        private sealed class StubPassThroughCollision : ICollisionEngine
        {
            public bool LastWallHitWasGoalPost => false;
            public bool ResolveDiscBallCollision(PlayerDisc disc, BallEntity ball, float restitution = 0.85f) => false;
            public bool ResolveDiscDiscCollision(PlayerDisc discA, PlayerDisc discB, float restitution = 0.80f) => false;
            public bool ResolveBallWallCollision(BallEntity ball, ArenaBounds bounds, GoalFrame l, GoalFrame r, float e) => false;
            public void ResolveDiscWallCollision(PlayerDisc disc, ArenaBounds bounds, float restitution) { }
            public bool ResolveBallObstacleCollision(BallEntity ball, ObstacleEntity obstacle) => false;
        }

        [Test]
        public void TC11_NewtonInterceptSolver_OrthogonalBall_ShouldConvergeWithinEpsilon()
        {
            // Arrange: Bóng ở (0, 0) bay ngang sang phải v_b = (6, 0) không ma sát (gamma = 0).
            // Cầu thủ ở (3, -4) với tốc độ v_a = 4 m/s -> tại t* = 1.0s bóng tới (6, 0), khoảng cách từ (3,-4) tới (6,0) = sqrt(3^2 + 4^2) = 5...
            // Chọn cầu thủ ở (6, -4) tốc độ v_a = 4 m/s -> tại t* = 1.0s bóng ở (6, 0), cầu thủ đi đúng 4m tới (6, 0)!
            var solver = new NewtonInterceptSolver(epsilon: 1e-4f, maxIter: 25, dampingGamma: 0f);
            var ball = new BallEntity(Vector2D.Zero) { Velocity = new Vector2D(6f, 0f) };

            // Act
            var (pt, tStar, iters, residual) = solver.SolveIntercept(new Vector2D(6f, -4f), agentSpeed: 4f, ball);

            // Assert: Nghiệm chính xác t* = 1.0s, điểm đón (6, 0)
            Assert.That(tStar, Is.EqualTo(1.0f).Within(1e-2f));
            Assert.That(pt.X, Is.EqualTo(6.0f).Within(1e-2f));
            Assert.That(pt.Y, Is.EqualTo(0.0f).Within(1e-2f));
            Assert.That(residual, Is.LessThanOrEqualTo(1e-3f));
            Assert.LessOrEqual(iters, 25);
        }

        [Test]
        public void TC12_NewtonInterceptSolver_StrictMaxIterOne_ShouldThrowNonConvergenceException()
        {
            // Arrange: Bật cờ throwOnNonConvergence = true với maxIter = 1 trên bài toán xa nghiệm khởi tạo
            var strictSolver = new NewtonInterceptSolver(epsilon: 1e-7f, maxIter: 1, dampingGamma: 0.8f, throwOnNonConvergence: true);
            var ball = new BallEntity(new Vector2D(-5f, 2f)) { Velocity = new Vector2D(14f, -3f) };

            // Act & Assert
            Assert.Throws<NonConvergenceException>(() => strictSolver.SolveIntercept(new Vector2D(4f, -3f), 5f, ball));
        }

        [Test]
        public void TC13_PotentialFieldPlanner_ObstacleInPath_ShouldDeflectAroundPinballBumper()
        {
            // Arrange: Cầu thủ ở (-2, 0), bóng ở (2, 0), nhưng giữa đường tại (0, 0.1) có PinballBumper
            var planner = new PotentialFieldPlanner(attractiveGain: 2.0f, obstacleRepulsiveGain: 6.0f);
            var agent = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(-1.6f, 0f), RoleTag = "Striker" };
            var ball = new BallEntity(new Vector2D(2.0f, 0f));
            var obstacles = new[] { new ObstacleEntity("PinballBumper", new Vector2D(-0.4f, 0.25f), radius: 0.6f, power: 1.5f) };

            // Act
            TacticalPlan plan = planner.ComputePlan(
                agent, ball, new Vector2D(-8f, 0f), new Vector2D(8f, 0f), new[] { agent }, obstacles, aggression: 0.8f);

            // Assert: Bumper nằm lệch trên (+Y) nên lực đẩy làm vector vận tốc mong muốn bẻ lệch xuống âm (-Y) để vòng tránh
            Assert.That(plan.DesiredVelocity.Y, Is.LessThan(-0.1f));
        }

        [Test]
        public void TC14_PotentialFieldPlanner_CloseTeammates_ShouldGenerateSeparationForce()
        {
            // Arrange: Hai đồng đội đứng quá gần nhau tại (-3, 0) và (-3, 0.5)
            var planner = new PotentialFieldPlanner(attractiveGain: 0.5f, obstacleRepulsiveGain: 0f, teammateSeparationGain: 5.0f);
            var d1 = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(-3f, 0f), RoleTag = "Striker" };
            var d2 = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(-3f, 0.6f), RoleTag = "Playmaker" };
            var ball = new BallEntity(new Vector2D(-2.5f, 0f));

            // Act
            TacticalPlan plan = planner.ComputePlan(
                d1, ball, new Vector2D(-8f, 0f), new Vector2D(8f, 0f), new[] { d1, d2 }, null, aggression: 0.7f);

            // Assert: d2 ở phía trên (+Y) đẩy d1 dịch xuống (-Y)
            Assert.That(plan.DesiredVelocity.Y, Is.LessThan(-0.2f));
        }

        [Test]
        public void TC15_UtilityAISelector_DecisionRegions_ShouldSelectShootPassAndMarkCorrectly()
        {
            var selector = new UtilityAISelector();
            Vector2D goal = new Vector2D(8f, 0f);

            // Sát bóng + gần khung thành + hung hăng cao -> Shoot
            AIActionType actShoot = selector.SelectBestAction(
                new Vector2D(6.0f, 0f), new Vector2D(6.5f, 0f), goal, new Vector2D(2f, 2f), aggression: 0.95f);
            Assert.AreEqual(AIActionType.Shoot, actShoot);

            // Xa bóng -> Mark bọc lót
            AIActionType actMark = selector.SelectBestAction(
                new Vector2D(-2.0f, 0f), new Vector2D(4.0f, 0f), goal, new Vector2D(5f, 0f), aggression: 0.4f);
            Assert.AreEqual(AIActionType.Mark, actMark);
        }

        [Test]
        public void TC16_MatchStateMachine_Guard_ShouldBlockIllegalTransitionFromEndedToPaused()
        {
            // Arrange (State Diagram Guard Verification - Tiêu chí 4.2)
            var bus = new MatchEventBus();
            var sm = new MatchStateMachine(bus, matchDurationSeconds: 10f);

            // Act: Đếm ngược hết 10s sang trạng thái Ended
            sm.Tick(10.5f);
            Assert.AreEqual(MatchState.Ended, sm.CurrentState);

            // Assert: Cố tình TogglePause, SetPaused(true), RegisterGoal hoặc ResumeAfterGoal từ Ended phải bị Guard chặn bằng InvalidMatchStateException
            Assert.Throws<InvalidMatchStateException>(() => sm.TogglePause());
            Assert.Throws<InvalidMatchStateException>(() => sm.SetPaused(true));
            Assert.Throws<InvalidMatchStateException>(() => sm.RegisterGoal(Team.Blue));
            Assert.Throws<InvalidMatchStateException>(() => sm.ResumeAfterGoal());
        }

        [Test]
        public void TC17_MatchStateMachine_GoalAndResumeFlow_ShouldUpdateScoreAndStates()
        {
            var bus = new MatchEventBus();
            var sm = new MatchStateMachine(bus, 60f);

            sm.RegisterGoal(Team.Blue);
            Assert.AreEqual(1, sm.BlueScore);
            Assert.AreEqual(MatchState.GoalCelebration, sm.CurrentState);

            sm.ResumeAfterGoal();
            Assert.AreEqual(MatchState.Playing, sm.CurrentState);
        }

        [Test]
        public void TC18_RunnerWithFakeTV1Solver_GoalCrossing_ShouldTriggerTV2GoalStateCleanly()
        {
            // Arrange: Dùng FakeKinematicSolver + StubPassThroughCollision cô lập hoàn toàn TV1 thật
            var fakeSolver = new FakeKinematicSolver();
            var stubCollision = new StubPassThroughCollision();
            var bus = new MatchEventBus();
            var runner = new MatchSimulationRunner(
                fakeSolver,
                stubCollision,
                new PotentialFieldPlanner(),
                bus,
                new XorShiftRng(777UL));

            var bundle = new MatchSetupBundle
            {
                Bounds = new ArenaBounds(8.0f, 4.5f, 1.2f),
                LeftGoal = new GoalFrame(Team.Blue, -8.0f, 1.2f),
                RightGoal = new GoalFrame(Team.Red, 8.0f, 1.2f)
            };
            var ball = new BallEntity(new Vector2D(7.7f, 0f), radius: 0.35f) { Velocity = new Vector2D(10f, 0f) };
            runner.LoadSetup(bundle, ball);

            // Act
            runner.Step(0.02f);

            // Assert: Bóng vượt vạch vôi phải -> Đội Xanh ghi bàn 1-0
            Assert.AreEqual(1, runner.StateMachine.BlueScore);
            Assert.AreEqual(MatchState.GoalCelebration, runner.StateMachine.CurrentState);
        }

        [Test]
        public void TC19_RunnerWithFakeTV1Solver_MultiAgentFormation_ShouldDriveAllAIAgentsTowardsBall()
        {
            // Arrange
            var fakeSolver = new FakeKinematicSolver();
            var stubCollision = new StubPassThroughCollision();
            var factory = new EntityFactory(new ArenaDatabase(), new BalancingDatabase());
            var bundle = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 3);

            var runner = new MatchSimulationRunner(
                fakeSolver, stubCollision, new NewtonInterceptSolver(), new MatchEventBus(), new XorShiftRng(123UL));
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero));

            // Act
            runner.Step(0.02f);

            // Assert: Cả 6 cầu thủ (3v3) đều được FakeSolver tích phân
            Assert.AreEqual(6, runner.AllDiscs.Count);
            Assert.AreEqual(6, fakeSolver.DiscStepsCount);
        }

        [Test]
        public void TC20_RedBotAtKickoff_ShouldActivelyAdvanceToContestBallInBothHalves()
        {
            // Arrange: Cầu thủ Đội Đỏ ở (2.8, 0), bóng ở giữa sân (0, 0) và cả khi bóng sang sân Đội Xanh (-3.5, 0)
            var planner = new PotentialFieldPlanner();
            var redStriker = new BossCaptainDisc(new ScreamerSkill(), Team.Red) { Position = new Vector2D(2.8f, 0f) };
            var redGk = new PlayerDisc(new MagneticShieldSkill(), team: Team.Red) { Position = new Vector2D(6.5f, 0f), RoleTag = "Goalkeeper" };
            var discs = new[] { redStriker, redGk };

            Vector2D redOwnGoal = new Vector2D(8.1f, 0f);
            Vector2D blueEnemyGoal = new Vector2D(-8.1f, 0f);

            // Act 1: Bóng ở giữa sân (0, 0) -> Bot Đỏ phải lao thẳng sang trái (-X) tranh bóng, không được lùi về gôn nhà!
            TacticalPlan kickoffPlan = planner.ComputePlan(
                redStriker, new BallEntity(Vector2D.Zero), redOwnGoal, blueEnemyGoal, discs, null, aggression: 0.85f);

            // Act 2: Bóng ở bên phần sân Đội Xanh (-3.5, 0) -> Bot Đỏ ở (0.5, 0) vẫn phải dâng sang phần sân Xanh áp sát tranh bóng!
            redStriker.Position = new Vector2D(0.5f, 0f);
            TacticalPlan pressPlan = planner.ComputePlan(
                redStriker, new BallEntity(new Vector2D(-3.5f, 0f)), redOwnGoal, blueEnemyGoal, discs, null, aggression: 0.85f);

            // Assert
            Assert.That(kickoffPlan.DesiredVelocity.X, Is.LessThan(-2.0f));
            Assert.That(pressPlan.DesiredVelocity.X, Is.LessThan(-2.0f));
        }

        [Test]
        public void TC21_RedBotWrongSideOfStationaryBall_ShouldBypassWithoutStallingAndDriveBallTowardsBlueGoal()
        {
            // Arrange: Tái hiện chính xác tình huống trong video của người chơi:
            // Bot Đỏ đang đứng ở bên trái bóng (1.5, 0.3), bóng đứng yên ở (2.2, 0.3) -> Bot Đỏ phải vòng mượt ra sau bóng rồi sút về gôn Xanh (-8.1, 0), TUYỆT ĐỐI không bị khựng!
            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(2026UL));

            var bundle = new MatchSetupBundle
            {
                Mode = GameMode.Campaign,
                Bounds = new ArenaBounds(8.1f, 4.65f, 1.2f),
                Material = new PhysicsMaterialSpec("Classic", surfaceFriction: 1.15f, wallRestitution: 0.68f),
                LeftGoal = new GoalFrame(Team.Blue, -8.1f, 1.2f),
                RightGoal = new GoalFrame(Team.Red, 8.1f, 1.2f)
            };

            var redStriker = new BossCaptainDisc(new ScreamerSkill(1f), Team.Red) { Position = new Vector2D(1.5f, 0.3f) };
            var redGk = new PlayerDisc(new MagneticShieldSkill(), team: Team.Red) { Position = new Vector2D(6.5f, 0f), RoleTag = "Goalkeeper" };
            bundle.EnemyTeam.Add((redStriker, null));
            bundle.EnemyTeam.Add((redGk, null));

            var ball = new BallEntity(new Vector2D(2.2f, 0.3f));
            runner.LoadSetup(bundle, ball);

            // Act: Chạy 150 bước mô phỏng thực tế (t = 2.5 giây)
            for (int i = 0; i < 150; i++)
            {
                runner.Step(1f / 60f);
            }

            // Assert: Bot Đỏ đã vòng ra sau bóng và sút bóng bay sang phía khung thành Đội Xanh (X < 0.5m, không bị mắc kẹt ở X = 2.2m!)
            Assert.That(runner.Ball.Position.X, Is.LessThan(0.5f));
        }

        [Test]
        public void TC22_DynamicRoleAssignment_3v3RedTeam_ShouldPartitionIntoChaserMineSupportAndSweeper()
        {
            // Arrange: Đội Đỏ 3 Bot (#18, #8, #3) không có thủ môn chết một chỗ
            var r18 = new PlayerDisc(new ScreamerSkill(), team: Team.Red) { JerseyNumber = 18, Position = new Vector2D(1.5f, 0.2f) };
            var r8  = new PlayerDisc(new ScreamerSkill(), team: Team.Red) { JerseyNumber = 8,  Position = new Vector2D(3.8f, -1.6f) };
            var r3  = new PlayerDisc(new ScreamerSkill(), team: Team.Red) { JerseyNumber = 3,  Position = new Vector2D(6.2f, 0.5f) };
            var all = new[] { r18, r8, r3 };
            Vector2D leftGoal = new Vector2D(-8.1f, 0f);
            Vector2D rightGoal = new Vector2D(8.1f, 0f);

            // Act 1: Bóng ở giữa sân (0, 0) -> #18 gần nhất làm Chaser ("Mine!"), #8 làm Support, #3 xa nhất làm Sweeper
            DynamicRoleAssigner.AssignAllRoles(all, null, new BallEntity(Vector2D.Zero), leftGoal, rightGoal);

            Assert.AreEqual(DynamicTacticalRole.Chaser, r18.AssignedDynamicRole);
            Assert.IsTrue(r18.IsCallingMine);
            Assert.AreEqual(DynamicTacticalRole.Support, r8.AssignedDynamicRole);
            Assert.IsFalse(r8.IsCallingMine);
            Assert.AreEqual(DynamicTacticalRole.Sweeper, r3.AssignedDynamicRole);
            Assert.IsFalse(r3.IsCallingMine);

            // Act 2: Bóng bay sâu về gần #3 tại (6.5, 0.6) -> #3 tự động đổi vai lên nhận "Mine!" (Chaser), #18 không còn tranh bóng mù quáng!
            DynamicRoleAssigner.AssignAllRoles(all, null, new BallEntity(new Vector2D(6.5f, 0.6f)), leftGoal, rightGoal);

            Assert.AreEqual(DynamicTacticalRole.Chaser, r3.AssignedDynamicRole);
            Assert.IsTrue(r3.IsCallingMine);
            Assert.IsFalse(r18.IsCallingMine);
        }

        [Test]
        public void TC23_SweeperRole_ShouldPositionDirectlyOnBallToOwnGoalShotLine()
        {
            // Arrange: Bóng ở (-1.0, 2.4), khung thành nhà Đỏ ở (8.1, 0.0) -> Sweeper phải lấy điểm đích nằm trên đoạn thẳng nối Bóng <-> Gôn nhà
            var planner = new PotentialFieldPlanner();
            var sweeper = new PlayerDisc(new ScreamerSkill(), team: Team.Red)
            {
                Position = new Vector2D(6.0f, -1.5f),
                AssignedDynamicRole = DynamicTacticalRole.Sweeper
            };
            var ball = new BallEntity(new Vector2D(-1.0f, 2.4f));
            Vector2D ownGoal = new Vector2D(8.1f, 0f);
            Vector2D enemyGoal = new Vector2D(-8.1f, 0f);

            // Act
            TacticalPlan plan = planner.ComputePlan(sweeper, ball, ownGoal, enemyGoal, new[] { sweeper }, null, aggression: 0.3f);

            // Assert: Điểm chặn góc sút TargetPosition thẳng hàng với vector (ownGoal -> ball)
            Vector2D lineDir = (ball.Position - ownGoal).Normalized;
            Vector2D targetDir = (plan.TargetPosition - ownGoal).Normalized;
            Assert.That(Vector2D.Dot(lineDir, targetDir), Is.GreaterThan(0.995f));
        }

        [Test]
        public void TC24_SpeedInertiaRatios_CloseDribbleTouchVsIntentionalKick()
        {
            // Kiểm chứng tỉ lệ tốc độ & Linear Damping đúng bảng quy chiếu:
            // Player (#7 = 100%) > Bot Chaser (~82%) > Bot Support (~62.5%) > Bot Sweeper (~58%)
            Assert.That(DynamicRoleAssigner.ChaserSpeed / DynamicRoleAssigner.PlayerReferenceSpeed, Is.InRange(0.79f, 0.86f));
            Assert.That(DynamicRoleAssigner.SupportSpeed / DynamicRoleAssigner.PlayerReferenceSpeed, Is.InRange(0.55f, 0.70f));
            Assert.That(DynamicRoleAssigner.SweeperSpeed / DynamicRoleAssigner.PlayerReferenceSpeed, Is.InRange(0.50f, 0.65f));

            var chaser = new PlayerDisc(new ScreamerSkill()) { AssignedDynamicRole = DynamicTacticalRole.Chaser };
            var support = new PlayerDisc(new ScreamerSkill()) { AssignedDynamicRole = DynamicTacticalRole.Support };
            Assert.That(chaser.LinearDamping, Is.InRange(4.0f, 5.0f));
            Assert.That(support.LinearDamping, Is.InRange(5.0f, 6.0f));

            // 1. Khi Player (#7) chỉ chạy chạm bóng (chưa bấm Sút), va chạm mềm (e = 0.16) giữ bóng lăn nhẹ sát chân để dẫn bóng (~0.85x - 1.05x tốc độ chạy, KHÔNG nảy văng xa)
            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(7UL));

            var bundle = new MatchSetupBundle
            {
                Bounds = new ArenaBounds(8.1f, 4.65f, 1.2f),
                Material = new PhysicsMaterialSpec("Classic", surfaceFriction: 0.95f, wallRestitution: 0.72f, discBallRestitution: 0.16f)
            };
            var player7 = new PlayerDisc(new ScreamerSkill(), team: Team.Blue)
            {
                JerseyNumber = 7,
                Position = new Vector2D(-0.52f, 0f),
                Velocity = new Vector2D(DynamicRoleAssigner.PlayerReferenceSpeed, 0f)
            };
            bundle.BlueTeam.Add((player7, null));
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero));
            runner.SetHumanControlled(player7, true);
            player7.Velocity = new Vector2D(DynamicRoleAssigner.PlayerReferenceSpeed, 0f);

            runner.Step(1f / 60f);

            float dribbleRatio = runner.Ball.Velocity.Magnitude / DynamicRoleAssigner.PlayerReferenceSpeed;
            Assert.That(dribbleRatio, Is.InRange(0.80f, 1.08f));

            // 2. Khi Player (#7) chủ động bấm Sút (KickBallCommand), bóng mới văng nhanh (~1.8x - 2.2x tốc độ chạy)
            runner.ExecuteCommand(new KickBallCommand(player7, runner.Ball, kickSpeed: 8.8f));
            float kickRatio = runner.Ball.Velocity.Magnitude / DynamicRoleAssigner.PlayerReferenceSpeed;
            Assert.That(kickRatio, Is.InRange(1.75f, 2.30f));
        }
    }
}
