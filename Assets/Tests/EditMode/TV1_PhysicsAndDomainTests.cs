using System.Collections.Generic;
using NUnit.Framework;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Tests
{
    /// <summary>
    /// [TV1 Unit Tests - 12 Tests] Kiểm thử đơn vị Phân hệ Vật lý, Va chạm, Miền toán học, Ngoại lệ số học
    /// và ≥2 ca cô lập phân hệ TV2 bằng Stub/Spy (tuyệt đối dùng dung sai epsilon, cấm == cho số thực).
    /// </summary>
    [TestFixture]
    public class TV1_PhysicsAndDomainTests
    {
        private const float Eps = 1e-4f;

        // --- Test Doubles cô lập phân hệ TV2 ---
        private sealed class StubStationaryPlanner : ITacticalPlanner
        {
            public string PlannerName => "StubStationary";
            public int CallCount { get; private set; }

            public TacticalPlan ComputePlan(
                PlayerDisc agent, BallEntity ball, Vector2D ownGoalCenter, Vector2D enemyGoalCenter,
                IReadOnlyList<PlayerDisc> allDiscs, IReadOnlyList<ObstacleEntity> obstacles, float aggression)
            {
                CallCount++;
                return new TacticalPlan(agent.Position, Vector2D.Zero, Vector2D.Right, false, false);
            }
        }

        private sealed class SpyMatchEventBus : IMatchEventBus
        {
            public int CollisionEventsCount { get; private set; }
            public int TelemetryEventsCount { get; private set; }
            public string LastCollisionType { get; private set; }

            public event System.Action<Team, int, int> OnGoalScored;
            public event System.Action<int, int> OnScoreRestored;
            public event System.Action<MatchState> OnStateChanged;
            public event System.Action OnMatchReset;
            public event System.Action<SimulationTelemetryStep> OnTelemetryRecorded;
            public event System.Action<string, Vector2D> OnCollisionOccurred;
            public event System.Action<PlayerDisc, string> OnSkillActivated;
            public event System.Action<PlayerDisc, string> OnEmojiSent;
            public event System.Action OnGoldenGoalStarted;

            public void PublishGoalScored(Team t, int b, int r) => OnGoalScored?.Invoke(t, b, r);
            public void PublishScoreRestored(int b, int r) => OnScoreRestored?.Invoke(b, r);
            public void PublishStateChanged(MatchState s) => OnStateChanged?.Invoke(s);
            public void PublishMatchReset() => OnMatchReset?.Invoke();
            public void PublishTelemetry(SimulationTelemetryStep step)
            {
                TelemetryEventsCount++;
                OnTelemetryRecorded?.Invoke(step);
            }
            public void PublishCollision(string type, Vector2D pos)
            {
                CollisionEventsCount++;
                LastCollisionType = type;
                OnCollisionOccurred?.Invoke(type, pos);
            }
            public void PublishSkillActivated(PlayerDisc owner, string skillName)
                => OnSkillActivated?.Invoke(owner, skillName);
            public void PublishEmojiSent(PlayerDisc sender, string emoteText)
                => OnEmojiSent?.Invoke(sender, emoteText);
            public void PublishGoldenGoalStarted()
                => OnGoldenGoalStarted?.Invoke();
        }

        [Test]
        public void TC01_Vector2D_NaNAndDivideByZero_ShouldThrowNumericalInstabilityException()
        {
            // Arrange & Act & Assert (Ca bệnh lý số học: NaN, Infinity, chia 0)
            Assert.Throws<NumericalInstabilityException>(() => new Vector2D(float.NaN, 1f));
            Assert.Throws<NumericalInstabilityException>(() => new Vector2D(0f, float.PositiveInfinity));

            var v = new Vector2D(4f, -2f);
            Assert.Throws<NumericalInstabilityException>(() => { var _ = v / 0f; });
        }

        [Test]
        public void TC02_PhysicsSolvers_NonPositiveOrHugeStepH_ShouldThrowInvalidStepSizeException()
        {
            // Arrange (BVA biên h = 0, h < 0, h > 0.25)
            var ball = new BallEntity(Vector2D.Zero);
            var mat = new PhysicsMaterialSpec("Classic");
            IPhysicsSolver[] solvers = { new SemiImplicitEulerSolver(), new VelocityVerletSolver(), new RungeKutta4Solver() };

            // Act & Assert
            foreach (var s in solvers)
            {
                Assert.Throws<InvalidStepSizeException>(() => s.StepBall(ball, mat, 1f, 0f));
                Assert.Throws<InvalidStepSizeException>(() => s.StepBall(ball, mat, 1f, -0.01f));
                Assert.Throws<InvalidStepSizeException>(() => s.StepBall(ball, mat, 1f, 0.5f));
            }
        }

        [Test]
        public void TC03_DomainInvariants_NegativeMassOrFriction_ShouldThrowOutOfDomainException()
        {
            Assert.Throws<OutOfDomainParameterException>(() => new BallEntity(Vector2D.Zero, radius: -0.2f, mass: 0.6f));
            Assert.Throws<OutOfDomainParameterException>(() => new BallEntity(Vector2D.Zero, radius: 0.35f, mass: 0f));
            Assert.Throws<OutOfDomainParameterException>(() => new PhysicsMaterialSpec("Bad", surfaceFriction: -0.5f));
            Assert.Throws<OutOfDomainParameterException>(() => new ArenaBounds(halfWidth: 5f, halfHeight: 3f, goalHalfWidth: 4f));
        }

        [Test]
        public void TC04_DecoratorChain_StackedBuffs_ShouldMultiplyAndUnwrapCleanly()
        {
            // Arrange
            var disc = new PlayerDisc(new AccelerationBurstSkill());
            float v0 = disc.EffectiveMoveSpeed;

            // Act: Xếp chồng 2 tầng Decorator có thời hạn khác nhau
            disc.ApplyBuff("SpeedPad", duration: 1.0f, speedMult: 1.5f);
            disc.ApplyBuff("TurboAura", duration: 3.0f, speedMult: 1.2f);

            // Assert tầng đôi: 1.5 * 1.2 = 1.8
            Assert.That(disc.EffectiveMoveSpeed, Is.EqualTo(v0 * 1.8f).Within(Eps));

            // Sau 1.2s: SpeedPad hết hạn, còn lại TurboAura (x1.2)
            disc.Tick(1.2f);
            Assert.That(disc.EffectiveMoveSpeed, Is.EqualTo(v0 * 1.2f).Within(Eps));

            // Sau thêm 2.0s: Cả 2 hết hạn, trở về tốc độ gốc v0
            disc.Tick(2.0f);
            Assert.That(disc.EffectiveMoveSpeed, Is.EqualTo(v0).Within(Eps));
        }

        [Test]
        public void TC05_FlickDiscSlingshot_PullBackVector_ShouldLaunchOppositeDirectionAndConsumeStamina()
        {
            // Arrange
            var disc = new PlayerDisc(new ScreamerSkill(), maxStamina: 100f);
            Vector2D dragLeft = new Vector2D(-2.5f, 0f); // Kéo sang trái -> phóng sang phải (+X)

            // Act
            Vector2D deltaV = disc.ApplyFlickImpulse(dragLeft, maxDragDistance: 2.5f, maxImpulse: 24f);

            // Assert: deltaV.X = 24 / 1.5 = 16 m/s, Stamina giảm 12 -> 88
            Assert.That(deltaV.X, Is.EqualTo(16.0f).Within(Eps));
            Assert.That(disc.Velocity.X, Is.EqualTo(16.0f).Within(Eps));
            Assert.That(disc.Stamina, Is.EqualTo(88.0f).Within(Eps));
        }

        [Test]
        public void TC06_ObstacleZone_IcePatchAndPinballBumper_ShouldModulateFrictionAndBounce()
        {
            // Arrange
            var ice = new ObstacleEntity("IcePatch", new Vector2D(0f, 0f), radius: 1.5f, power: 0.2f);
            var bumper = new ObstacleEntity("PinballBumper", new Vector2D(2f, 0f), radius: 0.6f, power: 1.5f);
            var ball = new BallEntity(new Vector2D(1.25f, 0f), radius: 0.35f) { Velocity = new Vector2D(8f, 0f) };
            var resolver = new CollisionResolver();

            // Act
            float multInside = ice.EvaluateZoneFrictionMultiplier(new Vector2D(0.5f, 0f));
            float multOutside = ice.EvaluateZoneFrictionMultiplier(new Vector2D(4.0f, 0f));
            bool hitBumper = resolver.ResolveBallObstacleCollision(ball, bumper);

            // Assert
            Assert.That(multInside, Is.EqualTo(0.2f).Within(Eps));
            Assert.That(multOutside, Is.EqualTo(1.0f).Within(Eps));
            Assert.IsTrue(hitBumper);
            Assert.That(ball.Velocity.X, Is.LessThan(-10.0f)); // Bật ngược sang -X với tốc độ khuếch đại 8 * 1.5 = 12
        }

        [Test]
        public void TC07_WallCollision_OutsideGoalMouth_ShouldReflectVelocityWithRestitution()
        {
            // Arrange
            var bounds = new ArenaBounds(halfWidth: 8f, halfHeight: 4.5f, goalHalfWidth: 1.2f);
            var leftGoal = new GoalFrame(Team.Blue, -8f, 1.2f);
            var rightGoal = new GoalFrame(Team.Red, 8f, 1.2f);
            var ball = new BallEntity(new Vector2D(7.85f, 3.0f), radius: 0.35f) { Velocity = new Vector2D(10f, 0f) };
            var resolver = new CollisionResolver();

            // Act
            bool hit = resolver.ResolveBallWallCollision(ball, bounds, leftGoal, rightGoal, restitution: 0.8f);

            // Assert: nảy lại v_x = -8.0 m/s
            Assert.IsTrue(hit);
            Assert.That(ball.Velocity.X, Is.EqualTo(-8.0f).Within(Eps));
            Assert.That(ball.Position.X, Is.EqualTo(8f - 0.35f).Within(Eps));
        }

        [Test]
        public void TC08_TelemetryStep_NaNInjection_ShouldBeBlockedImmediately()
        {
            Assert.Throws<NumericalInstabilityException>(() => new SimulationTelemetryStep(
                1, 0.02f, float.NaN, 5f, 3f, 0f, 0f, "RK4", "PotentialField"));
        }

        [Test]
        public void TC09_RunnerWithStubTV2Planner_ShouldStepTV1PhysicsInCompleteIsolation()
        {
            // Arrange: Dùng StubStationaryPlanner giả lập TV2 để kiểm thử riêng tích phân TV1 trong Runner
            var stubPlanner = new StubStationaryPlanner();
            var spyBus = new SpyMatchEventBus();
            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                stubPlanner,
                spyBus,
                new XorShiftRng(42UL));

            var bundle = new MatchSetupBundle
            {
                Mode = GameMode.Campaign,
                Bounds = new ArenaBounds(8f, 4.5f, 1.2f),
                Material = new PhysicsMaterialSpec("Frictionless", surfaceFriction: 0f, magnusCoefficient: 0f, spinDecayRate: 0f)
            };
            var agent = new PlayerDisc(new ScreamerSkill(), team: Team.Red) { Position = new Vector2D(0f, 3f) };
            bundle.EnemyTeam.Add((agent, null));

            var ball = new BallEntity(Vector2D.Zero) { Velocity = new Vector2D(5f, 0f) };
            runner.LoadSetup(bundle, ball);

            // Act: Chạy 10 bước h = 0.02s -> t = 0.2s, bóng đi thẳng x = 5 * 0.2 = 1.0 m
            for (int i = 0; i < 10; i++) runner.Step(0.02f);

            // Assert
            Assert.AreEqual(10, stubPlanner.CallCount);
            Assert.AreEqual(10, spyBus.TelemetryEventsCount);
            Assert.That(runner.Ball.Position.X, Is.EqualTo(1.0f).Within(1e-3f));
        }

        [Test]
        public void TC10_RunnerWithSpyEventBus_DiscBallImpact_ShouldPublishCollisionAndTelemetry()
        {
            // Arrange
            var stubPlanner = new StubStationaryPlanner();
            var spyBus = new SpyMatchEventBus();
            var runner = new MatchSimulationRunner(
                new SemiImplicitEulerSolver(),
                new CollisionResolver(),
                stubPlanner,
                spyBus,
                new XorShiftRng(99UL));

            var bundle = new MatchSetupBundle
            {
                Bounds = new ArenaBounds(8f, 4.5f, 1.2f),
                Material = new PhysicsMaterialSpec("Classic", surfaceFriction: 0.2f)
            };
            var striker = new PlayerDisc(new ScreamerSkill(), team: Team.Blue)
            {
                Position = new Vector2D(-0.7f, 0f),
                Velocity = new Vector2D(12f, 0f)
            };
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero));
            bundle.BlueTeam.Add((striker, null));
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero));
            runner.SetHumanControlled(striker, true); // Giữ nguyên vận tốc sút 12 m/s

            // Act
            runner.Step(0.02f);

            // Assert: Spy xác nhận sự kiện va chạm DiscBall được bắn sang TV2/View
            Assert.GreaterOrEqual(spyBus.CollisionEventsCount, 1);
            Assert.AreEqual("DiscBall", spyBus.LastCollisionType);
            Assert.That(runner.Ball.Velocity.X, Is.GreaterThan(5.0f));
        }
    }
}
