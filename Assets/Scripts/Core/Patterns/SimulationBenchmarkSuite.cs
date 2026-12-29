using System;
using System.Collections.Generic;
using System.Diagnostics;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Bộ Thực nghiệm Benchmark Chéo Liên Phân Hệ TV1 x TV2 - Tách riêng theo SRP]
    /// Quét chéo (Euler O(h^1) vs RK4 O(h^4)) x (NewtonIntercept vs PotentialField) trên >= 4 cỡ N tác tử với cùng Seed cố định.
    /// </summary>
    public static class SimulationBenchmarkSuite
    {
        public static List<BenchmarkResultRow> RunCrossBenchmark(
            IReadOnlyList<int> sizesN,
            int stepsPerRun = 120,
            float dt = 0.01f,
            ulong seed = 202604090UL)
        {
            if (sizesN == null || sizesN.Count == 0)
                throw new ArgumentException("sizesN must contain at least 1 size.");
            SolverGuard.ValidateTimeStep(dt);

            var results = new List<BenchmarkResultRow>();
            IPhysicsSolver[] solvers = { new SemiImplicitEulerSolver(), new RungeKutta4Solver() };
            ITacticalPlanner[] planners = { new NewtonInterceptSolver(), new PotentialFieldPlanner() };

            foreach (int n in sizesN)
            {
                foreach (var solver in solvers)
                {
                    foreach (var planner in planners)
                    {
                        float hConv = 0.16f;
                        int convSteps = 8;
                        float errH = MeasureTrajectoryErrorAtStep(solver, hConv, convSteps, out float energyDrift);
                        float errHalfH = MeasureTrajectoryErrorAtStep(solver, hConv * 0.5f, convSteps * 2, out _);
                        float orderP = (errHalfH > 1e-7f && errH > errHalfH)
                            ? (MathF.Log(errH / errHalfH) / MathF.Log(2f))
                            : solver.TheoreticalOrder;

                        var rng = new XorShiftRng(seed);
                        var bus = new MatchEventBus();
                        var runner = new MatchSimulationRunner(solver, new CollisionResolver(), planner, bus, rng);

                        var bundle = new MatchSetupBundle
                        {
                            Mode = GameMode.Campaign,
                            Bounds = new ArenaBounds(14f, 9f, 1.5f, 0.8f),
                            Material = new PhysicsMaterialSpec("Bench", 0.15f, 0.95f, 0.95f, 0.35f, 0.2f)
                        };
                        bundle.Obstacles.Add(new ObstacleEntity("PinballBumper", new Vector2D(-2f, 1.5f), 0.6f, 1.3f));
                        bundle.Obstacles.Add(new ObstacleEntity("PinballBumper", new Vector2D(2f, -1.5f), 0.6f, 1.3f));

                        var skill = new ScreamerSkill(1.8f);
                        var dummyAi = new StrikerAI(new AIRoleConfig { role = "Striker", moveSpeed = 3.6f, aggression = 0.7f, kickPower = 9.2f });
                        for (int k = 0; k < n; k++)
                        {
                            Team team = (k % 2 == 0) ? Team.Blue : Team.Red;
                            PlayerDisc disc = (k % 3 == 0)
                                ? new SpeedsterDisc(skill, team)
                                : new PlayerDisc(skill, team: team);
                            disc.DiscId = $"Agent_{k}";
                            disc.SetInitialSpawn(rng.NextInsideCircle(6.5f));
                            disc.Velocity = rng.NextInsideCircle(4.0f);
                            if (team == Team.Blue) bundle.BlueTeam.Add((disc, dummyAi));
                            else bundle.EnemyTeam.Add((disc, dummyAi));
                        }

                        var startBall = new BallEntity(Vector2D.Zero)
                        {
                            Velocity = new Vector2D(11f, 3.5f),
                            Spin = 3.5f
                        };
                        runner.LoadSetup(bundle, startBall);

                        var sw = Stopwatch.StartNew();
                        for (int s = 0; s < stepsPerRun; s++)
                        {
                            runner.Step(dt);
                        }
                        sw.Stop();

                        results.Add(new BenchmarkResultRow(
                            n,
                            solver.SolverName,
                            planner.PlannerName,
                            stepsPerRun,
                            sw.Elapsed.TotalMilliseconds,
                            energyDrift,
                            errH,
                            orderP));
                    }
                }
            }

            return results;
        }

        private static float MeasureTrajectoryErrorAtStep(IPhysicsSolver solver, float dt, int steps, out float energyDriftPct)
        {
            var mat = new PhysicsMaterialSpec("ExactTest", surfaceFriction: 0f, wallRestitution: 1f, discBallRestitution: 1f, magnusCoefficient: 0.45f, spinDecayRate: 0f);
            var ball = new BallEntity(Vector2D.Zero)
            {
                Velocity = new Vector2D(10f, 0f),
                Spin = 3.0f
            };
            float e0 = ball.KineticEnergy;
            for (int i = 0; i < steps; i++)
            {
                solver.StepBall(ball, mat, 1.0f, dt);
            }
            float eEnd = ball.KineticEnergy;
            energyDriftPct = e0 > 1e-6f ? MathF.Abs(eEnd - e0) / e0 * 100f : 0f;

            var (exactPos, _) = RungeKutta4Solver.EvaluateExactConstantSpinTrajectory(
                Vector2D.Zero, new Vector2D(10f, 0f), 3.0f, 0f, 0.45f, steps * dt);
            return Vector2D.Distance(ball.Position, exactPos);
        }
    }
}
