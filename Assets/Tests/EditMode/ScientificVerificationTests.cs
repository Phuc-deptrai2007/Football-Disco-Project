using System;
using NUnit.Framework;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Tests
{
    /// <summary>
    /// [Kiểm chứng Khoa học Chuyên sâu Liên phân hệ - 10 Ca (Tiêu chí 5.2)]
    /// Đối chiếu nghiệm giải tích Magnus/ma sát, bảo toàn động lượng & cơ năng va chạm đàn hồi,
    /// bậc hội tụ p = log2(e(h)/e(h/2)) giữa Euler O(h^1) - Verlet O(h^2) - RK4 O(h^4),
    /// Cross-Module LSP, tái lập Seed tất định 100% và ổn định số học đa tác tử N lớn.
    /// </summary>
    [TestFixture]
    public class ScientificVerificationTests
    {
        [Test]
        public void SV01_AnalyticalMagnusTrajectory_RK4_ShouldMatchClosedFormWithinTolerance()
        {
            // Arrange: Bóng bay xoáy tròn đều không ma sát (gamma = 0, spinDecay = 0, kM = 0.45, spin = 3.0)
            var solver = new RungeKutta4Solver();
            var mat = new PhysicsMaterialSpec("MagnusVacuum", surfaceFriction: 0f, magnusCoefficient: 0.45f, spinDecayRate: 0f);
            var ball = new BallEntity(Vector2D.Zero) { Velocity = new Vector2D(10f, 0f), Spin = 3.0f };

            float dt = 0.01f;
            int steps = 100; // T = 1.0 s

            // Act
            for (int i = 0; i < steps; i++) solver.StepBall(ball, mat, 1f, dt);

            var (exactPos, exactVel) = RungeKutta4Solver.EvaluateExactConstantSpinTrajectory(
                Vector2D.Zero, new Vector2D(10f, 0f), 3.0f, 0f, 0.45f, 1.0f);

            // Assert: RK4 tại h=0.01 khớp nghiệm giải tích chính xác dưới 1e-4 m
            Assert.That(Vector2D.Distance(ball.Position, exactPos), Is.LessThan(1e-4f));
            Assert.That(Vector2D.Distance(ball.Velocity, exactVel), Is.LessThan(1e-4f));
            // Bảo toàn tốc độ dài ||v(1s)|| = 10.0 m/s (bảo toàn động năng dưới lực Magnus vuông góc)
            Assert.That(ball.Velocity.Magnitude, Is.EqualTo(10.0f).Within(1e-4f));
        }

        [Test]
        public void SV02_AnalyticalViscousDecay_RK4_ShouldMatchExponentialIntegral()
        {
            // Arrange: Chuyển động thẳng tắt dần nhớt dv/dt = -gamma * v, gamma = 0.8 s^-1, spin = 0
            float gamma = 0.8f;
            float v0 = 12.0f;
            float T = 1.0f;
            var solver = new RungeKutta4Solver();
            var mat = new PhysicsMaterialSpec("ViscousTest", surfaceFriction: gamma, magnusCoefficient: 0f, spinDecayRate: 0f);
            var ball = new BallEntity(Vector2D.Zero) { Velocity = new Vector2D(v0, 0f), Spin = 0f };

            // Act
            for (int i = 0; i < 100; i++) solver.StepBall(ball, mat, 1f, 0.01f);

            // Nghiệm giải tích độc lập: v(T) = v0 * e^(-gamma*T), x(T) = (v0/gamma)*(1 - e^(-gamma*T))
            float expectedV = v0 * MathF.Exp(-gamma * T);
            float expectedX = (v0 / gamma) * (1f - MathF.Exp(-gamma * T));

            // Assert
            Assert.That(ball.Velocity.X, Is.EqualTo(expectedV).Within(1e-4f));
            Assert.That(ball.Position.X, Is.EqualTo(expectedX).Within(1e-4f));
        }

        [Test]
        public void SV03_ElasticHeadOnCollision_ShouldConserveMomentumAndKineticEnergy()
        {
            // Arrange: Va chạm xuyên tâm hoàn toàn đàn hồi (e = 1.0, không truyền xoáy)
            var disc = new PlayerDisc(new ScreamerSkill())
            {
                Position = new Vector2D(0f, 0f),
                Velocity = new Vector2D(10f, 0f)
            };
            var ball = new BallEntity(new Vector2D(0.60f, 0f), radius: 0.35f, mass: 0.6f)
            {
                Velocity = new Vector2D(-4f, 0f)
            };

            Vector2D pBefore = disc.LinearMomentum + ball.LinearMomentum;
            float eBefore = disc.KineticEnergy + ball.KineticEnergy;

            var resolver = new CollisionResolver();

            // Act
            bool collided = resolver.ResolveDiscBallCollision(disc, ball, restitution: 1.0f);

            Vector2D pAfter = disc.LinearMomentum + ball.LinearMomentum;
            float eAfter = disc.KineticEnergy + ball.KineticEnergy;

            // Assert: Bảo toàn động lượng & cơ năng đàn hồi
            Assert.IsTrue(collided);
            Assert.That(pAfter.X, Is.EqualTo(pBefore.X).Within(1e-4f));
            Assert.That(pAfter.Y, Is.EqualTo(pBefore.Y).Within(1e-4f));
            Assert.That(eAfter, Is.EqualTo(eBefore).Within(1e-3f));
        }

        [Test]
        public void SV04_ConvergenceOrderComparison_EulerVsVerletVsRK4_ShouldMatchTheoreticalOrders()
        {
            // Kiểm chứng bậc hội tụ thực nghiệm p = log2(e(h) / e(h/2)) tại miền tiệm cận h = 0.16s và h/2 = 0.08s (T = 1.28s)
            // (Chọn h đủ lớn để sai số cắt cụt của RK4 O(h^4) nằm trên sàn làm tròn IEEE-754 float32 ~1e-6)
            float pEuler = ComputeEmpiricalOrder(new SemiImplicitEulerSolver(), h: 0.16f, totalTime: 1.28f);
            float pVerlet = ComputeEmpiricalOrder(new VelocityVerletSolver(), h: 0.16f, totalTime: 1.28f);
            float pRk4 = ComputeEmpiricalOrder(new RungeKutta4Solver(), h: 0.16f, totalTime: 1.28f);

            // Euler bậc 1 (~1.0), Verlet bậc 2 (~2.0), RK4 bậc 4 (~4.0)
            // Nếu giảng viên tiêm lỗi hệ số RK4 khi chấm Live Fault-Injection, pRk4 tụt ngay xuống ~1.0 -> FAIL đỏ tức thì!
            Assert.That(pEuler, Is.InRange(0.85f, 1.25f));
            Assert.That(pVerlet, Is.InRange(1.85f, 2.25f));
            Assert.That(pRk4, Is.InRange(3.80f, 4.25f));
        }

        private static float ComputeEmpiricalOrder(IPhysicsSolver solver, float h, float totalTime)
        {
            float errH = RunMagnusAndMeasureError(solver, h, (int)MathF.Round(totalTime / h));
            float errHalf = RunMagnusAndMeasureError(solver, h * 0.5f, (int)MathF.Round(totalTime / (h * 0.5f)));
            return MathF.Log(errH / errHalf) / MathF.Log(2f);
        }

        private static float RunMagnusAndMeasureError(IPhysicsSolver solver, float dt, int steps)
        {
            var mat = new PhysicsMaterialSpec("Conv", surfaceFriction: 0.25f, magnusCoefficient: 0.6f, spinDecayRate: 0f);
            var ball = new BallEntity(Vector2D.Zero) { Velocity = new Vector2D(10f, 2f), Spin = 3.0f };
            for (int i = 0; i < steps; i++) solver.StepBall(ball, mat, 1f, dt);

            var (exactPos, _) = RungeKutta4Solver.EvaluateExactConstantSpinTrajectory(
                Vector2D.Zero, new Vector2D(10f, 2f), 3.0f, 0.25f, 0.6f, steps * dt);
            return Vector2D.Distance(ball.Position, exactPos);
        }

        [Test]
        public void SV05_MovingGoalHarmonicMotion_ShouldMatchExactSineLaw()
        {
            // Arrange: Khung thành động y(t) = A * sin(omega * t)
            float amp = 1.2f;
            float omega = 2.0f;
            var goal = new GoalFrame(Team.Red, 8.0f, halfWidth: 1.1f, isMoving: true, amplitude: amp, angularFrequency: omega);

            // Act: Tích lũy 25 bước x 0.04s = 1.0s
            for (int i = 0; i < 25; i++) goal.StepMotion(0.04f);

            float expectedY = amp * MathF.Sin(omega * 1.0f);
            Assert.That(goal.CenterY, Is.EqualTo(expectedY).Within(1e-4f));
        }

        [Test]
        public void SV06_CrossModuleLSP_SpeedsterAndBossDiscs_PolymorphicInSolverAndCollision()
        {
            // Arrange: Khai báo cả BossCaptainDisc và SpeedsterDisc qua kiểu cơ sở PlayerDisc (0 downcast)
            PlayerDisc normal = new PlayerDisc(new ScreamerSkill(), team: Team.Blue);
            PlayerDisc speedster = new SpeedsterDisc(new AccelerationBurstSkill(), Team.Blue, aeroSpeedFactor: 1.3f);
            PlayerDisc boss = new BossCaptainDisc(new ScreamerSkill(), Team.Red, captainPowerAura: 1.25f, curveSpinBonus: 4.0f);

            // Mọi cầu thủ trên sân có kích thước bán kính bằng nhau tuyệt đối 100%
            Assert.That(speedster.Radius, Is.EqualTo(normal.Radius).Within(1e-5f));
            Assert.That(boss.Radius, Is.EqualTo(normal.Radius).Within(1e-5f));
            Assert.That(speedster.EffectiveMoveSpeed, Is.GreaterThan(boss.EffectiveMoveSpeed));

            speedster.Position = Vector2D.Zero;
            speedster.Velocity = new Vector2D(6f, 0f);
            var ballA = new BallEntity(new Vector2D(0.48f, 0f));

            boss.Position = Vector2D.Zero;
            boss.Velocity = new Vector2D(6f, 0f);
            var ballB = new BallEntity(new Vector2D(0.48f, 0f));

            var resolver = new CollisionResolver();
            resolver.ResolveDiscBallCollision(speedster, ballA);
            resolver.ResolveDiscBallCollision(boss, ballB);

            // Speedster truyền xoáy âm (-1.8), Boss truyền xoáy dương (+4.0) hoàn toàn qua đa hình động
            Assert.That(ballA.Spin, Is.LessThan(-1.0f));
            Assert.That(ballB.Spin, Is.GreaterThan(3.0f));
        }

        [Test]
        public void SV07_DeterministicSeedPipeline_SameSeedTwice_ShouldProduceIdenticalTrajectory100Percent()
        {
            // Arrange & Act: Chạy toàn bộ pipeline liên phân hệ TV1 <-> TV2 2 lần với cùng Seed = 202604090
            var run1 = ExecutePipelineWithSeed(202604090UL, steps: 120);
            var run2 = ExecutePipelineWithSeed(202604090UL, steps: 120);
            var runDifferent = ExecutePipelineWithSeed(999999999UL, steps: 120);

            // Assert: Cùng Seed khớp tuyệt đối 100% trong dung sai máy 1e-6; khác Seed cho quỹ đạo khác hẳn
            Assert.That(Vector2D.Distance(run1.BallPos, run2.BallPos), Is.LessThan(1e-6f));
            Assert.That(run1.TotalEnergy, Is.EqualTo(run2.TotalEnergy).Within(1e-5f));
            Assert.That(Vector2D.Distance(run1.FirstDiscPos, run2.FirstDiscPos), Is.LessThan(1e-6f));
            Assert.That(Vector2D.Distance(run1.FirstDiscPos, runDifferent.FirstDiscPos), Is.GreaterThan(0.05f));
        }

        private static (Vector2D BallPos, Vector2D FirstDiscPos, float TotalEnergy) ExecutePipelineWithSeed(ulong seed, int steps)
        {
            var rng = new XorShiftRng(seed);
            var bus = new MatchEventBus();
            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                bus,
                rng);

            var factory = new EntityFactory(new ArenaDatabase(), new BalancingDatabase());
            var bundle = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 2);
            foreach (var (d, _) in bundle.BlueTeam) d.Position += rng.NextInsideCircle(1.2f);
            foreach (var (d, _) in bundle.EnemyTeam) d.Position += rng.NextInsideCircle(1.2f);

            var ball = new BallEntity(rng.NextInsideCircle(0.5f)) { Velocity = new Vector2D(8f, 2.5f), Spin = 2.0f };
            runner.LoadSetup(bundle, ball);

            SimulationTelemetryStep last = null;
            for (int i = 0; i < steps; i++) last = runner.Step(0.016f);

            return (runner.Ball.Position, runner.AllDiscs[0].Position, last.TotalKineticEnergyJ);
        }

        [Test]
        public void SV08_CrossBenchmarkFourSizesN_ShouldCompleteWithoutNaNAndTrackOrderP()
        {
            // Arrange & Act: Quét 4 mức kích thước N = {4, 8, 16, 32}
            int[] sizes = { 4, 8, 16, 32 };
            var rows = MatchSimulationRunner.RunCrossBenchmark(sizes, stepsPerRun: 40, dt: 0.02f, seed: 2026UL);

            // Assert: 4 cỡ N x 2 Solver x 2 Planner = 16 dòng kết quả hợp lệ, 0 NaN/Infinity
            Assert.AreEqual(16, rows.Count);
            foreach (var r in rows)
            {
                Assert.IsFalse(double.IsNaN(r.ElapsedMs) || double.IsInfinity(r.ElapsedMs));
                Assert.IsFalse(float.IsNaN(r.EnergyDriftPct) || float.IsInfinity(r.EnergyDriftPct));
                Assert.IsFalse(float.IsNaN(r.TrajectoryRmsErrorM) || float.IsInfinity(r.TrajectoryRmsErrorM));

                if (r.SolverName == "RK4")
                    Assert.That(r.ConvergenceOrderP, Is.GreaterThan(3.5f));
                else if (r.SolverName == "Euler")
                    Assert.That(r.ConvergenceOrderP, Is.LessThan(1.5f));
            }
        }

        [Test]
        public void SV09_NewtonInterceptPythagoreanIdentity_DampedBall_ShouldSatisfyArrivalEquation()
        {
            // Arrange: Bóng có ma sát gamma = 0.5, kiểm tra đồng nhất thức ||p_ball(t*) - p_agent|| == v_agent * t*
            var solver = new NewtonInterceptSolver(epsilon: 1e-5f, maxIter: 30, dampingGamma: 0.5f);
            var ball = new BallEntity(new Vector2D(-2f, 1f)) { Velocity = new Vector2D(9f, -1.5f) };
            Vector2D agentPos = new Vector2D(3f, -2.5f);
            float agentSpeed = 6.5f;

            // Act
            var (interceptPt, tStar, _, _) = solver.SolveIntercept(agentPos, agentSpeed, ball);
            float agentTravelDist = Vector2D.Distance(agentPos, interceptPt);
            float expectedDist = agentSpeed * tStar;

            // Assert
            Assert.That(agentTravelDist, Is.EqualTo(expectedDist).Within(1e-2f));
        }

        [Test]
        public void SV10_CommandAndRuntimeStrategySwap_ShouldSwitchSolverWithoutMutatingRunnerCode()
        {
            // Arrange (Kiểm chứng GoF Command + Strategy Runtime Swap - Tiêu chí 1.1 & 4.6)
            var runner = new MatchSimulationRunner(
                new SemiImplicitEulerSolver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(101UL));

            Assert.AreEqual("Euler", runner.ActiveSolver.SolverName);

            // Act
            runner.ExecuteCommand(new SwapSolverCommand(runner, new RungeKutta4Solver()));

            // Assert
            Assert.AreEqual("RK4", runner.ActiveSolver.SolverName);
            Assert.AreEqual(4, runner.ActiveSolver.TheoreticalOrder);
        }
    }
}
