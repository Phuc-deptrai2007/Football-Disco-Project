using System.Collections.Generic;
using NUnit.Framework;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Tests
{
    /// <summary>
    /// [Regression Tests cho Bug Log - Mục 5.2 & 5.3 (9 Ca Kiểm Thử Hồi Quy Thực Chất)]
    /// Mỗi lỗi thực tế trong Docs/BugLog.md đều được tái hiện và khóa chặt bằng Regression Test tự động chạy Headless.
    /// </summary>
    [TestFixture]
    public class RegressionAndBugLogTests
    {
        private const float Eps = 1e-4f;

        private sealed class InMemorySaveStorage : ISaveStorage
        {
            private SaveGameData _saved;
            private LeagueSaveData _league;
            public string SaveFilePath => "memory://savegame.json";
            public bool HasSavedMatch() => _saved != null;
            public void SaveGame(SaveGameData data)
            {
                if (data == null) throw new SaveCorruptedException("Null save data.");
                _saved = data;
            }
            public SaveGameData LoadGame() => _saved ?? throw new SaveCorruptedException("No save in memory.");
            public bool HasSavedLeague() => _league != null;
            public void SaveLeague(LeagueSaveData data) => _league = data;
            public LeagueSaveData LoadLeague() => _league;
            public void ClearSavedLeague() => _league = null;
            public HighScoreDatabase LoadHighScores() => new HighScoreDatabase();
            public void RecordMatchResult(HighScoreEntry entry) { }
            public void SaveAudioConfig(AudioConfigData cfg) { }
            public AudioConfigData LoadAudioConfig() => new AudioConfigData();
        }

        private sealed class CustomTacticalPressSkill : ISkillStrategy
        {
            public string Name => "TacticalPress";
            public float StaminaCost => 20f;
            public float CooldownDuration => 3f;
            public int ActivatedCount { get; private set; }

            public float CalculateKickForce(float baseForce) => baseForce * 1.25f;

            public void OnActivated(PlayerDisc owner)
            {
                ActivatedCount++;
                owner.ApplyBuff("PressBoost", duration: 1.5f, speedMult: 1.35f, kickMult: 1.0f, shieldBonus: 0.12f, massBonus: 0.30f);
            }

            public void ApplyBallSkillEffect(PlayerDisc owner, BallEntity ball, Vector2D direction, float finalKickForce)
            {
                ball.Velocity = direction.Normalized * finalKickForce;
                ball.Spin = 3.2f;
            }
        }

        private sealed class StubFixedRoleAssigner : IRoleAssigner
        {
            public int AssignCalls { get; private set; }

            public void AssignRoles(
                IReadOnlyList<PlayerDisc> allDiscs,
                ISet<PlayerDisc> humanControlledDiscs,
                BallEntity ball,
                Vector2D leftGoalCenter,
                Vector2D rightGoalCenter)
            {
                AssignCalls++;
                for (int i = 0; i < allDiscs.Count; i++)
                {
                    allDiscs[i].AssignedDynamicRole = DynamicTacticalRole.Support;
                }
            }
        }

        [Test]
        public void RT01_Bug1_RestoreState_ShouldEmitScoreRestoredWithoutFalseGoalEvent()
        {
            var bus = new MatchEventBus();
            int goalEvents = 0;
            int scoreRestoredEvents = 0;
            int lastBlue = -1, lastRed = -1;

            bus.OnGoalScored += (_, _, _) => goalEvents++;
            bus.OnScoreRestored += (b, r) =>
            {
                scoreRestoredEvents++;
                lastBlue = b;
                lastRed = r;
            };

            var sm = new MatchStateMachine(bus, matchDurationSeconds: 180f);
            sm.RestoreState(blueScore: 2, redScore: 1, timeRemaining: 95.5f, state: MatchState.Playing);

            Assert.AreEqual(0, goalEvents);
            Assert.AreEqual(1, scoreRestoredEvents);
            Assert.AreEqual(2, lastBlue);
            Assert.AreEqual(1, lastRed);
            Assert.AreEqual(MatchState.Playing, sm.CurrentState);
            Assert.That(sm.TimeRemaining, Is.EqualTo(95.5f).Within(Eps));
        }

        [Test]
        public void RT02_Bug2_StepByStepWhilePaused_ShouldConsumeTimeWithoutFalseEvents()
        {
            var bus = new MatchEventBus();
            int goalEvents = 0;
            int scoreRestoredEvents = 0;
            int stateChangesAfterPause = 0;

            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                bus,
                new XorShiftRng(2026UL),
                matchDurationSeconds: 60f);

            var bundle = new MatchSetupBundle
            {
                Bounds = new ArenaBounds(8.1f, 4.65f, 1.2f),
                Material = new PhysicsMaterialSpec("Classic", surfaceFriction: 0.95f)
            };
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero) { Velocity = new Vector2D(3f, 0f) });
            runner.StateMachine.SetPaused(true);

            bus.OnGoalScored += (_, _, _) => goalEvents++;
            bus.OnScoreRestored += (_, _) => scoreRestoredEvents++;
            bus.OnStateChanged += _ => stateChangesAfterPause++;

            for (int i = 0; i < 5; i++)
            {
                runner.Step(0.02f, allowWhenPaused: true);
            }

            Assert.AreEqual(MatchState.Paused, runner.StateMachine.CurrentState);
            Assert.That(runner.StateMachine.TimeRemaining, Is.EqualTo(59.90f).Within(1e-3f));
            Assert.That(runner.Ball.Position.X, Is.GreaterThan(0.20f));
            Assert.AreEqual(0, goalEvents);
            Assert.AreEqual(0, scoreRestoredEvents);
            Assert.AreEqual(0, stateChangesAfterPause);
        }

        [Test]
        public void RT03_Bug3_SaveAndLoad_ShouldPreserveNonZeroDiscVelocitiesCooldownsGoalPhaseAndRng()
        {
            var factory = new EntityFactory(new ArenaDatabase(), new BalancingDatabase());
            var bus = new MatchEventBus();
            int falseGoalEvents = 0;
            bus.OnGoalScored += (_, _, _) => falseGoalEvents++;

            var runner1 = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                bus,
                new XorShiftRng(202604090UL),
                matchDurationSeconds: 180f);

            var bundle1 = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 3);
            bundle1.LeftGoal = new GoalFrame(Team.Blue, -8.1f, 1.2f, isMoving: true, amplitude: 1.1f, angularFrequency: 1.8f);
            bundle1.RightGoal = new GoalFrame(Team.Red, 8.1f, 1.2f, isMoving: true, amplitude: 1.1f, angularFrequency: 1.8f);
            runner1.LoadSetup(bundle1, new BallEntity(new Vector2D(1.25f, -0.85f))
            {
                Velocity = new Vector2D(6.4f, -2.1f),
                Spin = 1.75f
            });

            for (int s = 0; s < 20; s++) runner1.Step(0.02f);
            _ = runner1.Rng.NextFloat();
            PlayerDisc d0 = runner1.AllDiscs[0];
            d0.Position = new Vector2D(-1.45f, 0.95f);
            d0.Velocity = new Vector2D(3.85f, -1.65f);
            d0.TryUseSkill(8f, out _);
            d0.Tick(1.2f);

            float expectedCooldown = d0.Cooldown.Remaining;
            float expectedGoalY = runner1.LeftGoal.CenterY;
            ISaveStorage storage = new InMemorySaveStorage();

            SaveGameData saved = MatchSnapshotService.CaptureSnapshot(
                runner1, GameMode.Campaign, "Classic", ControlScheme.Hybrid, 3, "Screamer", d0);
            storage.SaveGame(saved);

            var runner2 = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                bus,
                new XorShiftRng(1UL),
                matchDurationSeconds: 180f);
            var bundle2 = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 3);
            bundle2.LeftGoal = new GoalFrame(Team.Blue, -8.1f, 1.2f, isMoving: true, amplitude: 1.1f, angularFrequency: 1.8f);
            bundle2.RightGoal = new GoalFrame(Team.Red, 8.1f, 1.2f, isMoving: true, amplitude: 1.1f, angularFrequency: 1.8f);
            runner2.LoadSetup(bundle2, new BallEntity(Vector2D.Zero));

            MatchSnapshotService.RestoreSnapshotIntoRunner(runner2, factory, storage.LoadGame());

            PlayerDisc restoredD0 = runner2.AllDiscs[0];
            Assert.AreEqual(0, falseGoalEvents);
            Assert.That(restoredD0.Position.X, Is.EqualTo(-1.45f).Within(Eps));
            Assert.That(restoredD0.Position.Y, Is.EqualTo(0.95f).Within(Eps));
            Assert.That(restoredD0.Velocity.X, Is.EqualTo(3.85f).Within(Eps));
            Assert.That(restoredD0.Velocity.Y, Is.EqualTo(-1.65f).Within(Eps));
            Assert.That(restoredD0.Cooldown.Remaining, Is.EqualTo(expectedCooldown).Within(1e-3f));
            Assert.That(runner2.LeftGoal.CenterY, Is.EqualTo(expectedGoalY).Within(Eps));
            Assert.That(runner2.Rng.NextFloat(), Is.EqualTo(runner1.Rng.NextFloat()).Within(1e-6f));
        }

        [Test]
        public void RT04_Bug4_LiveOcpSkills_OnActivatedShouldApplyJsonConfigAndCustomSkillsWithoutStringChecks()
        {
            // 1. Kiểm chứng Skill mới hoàn toàn (CustomTacticalPressSkill) chạy ngay qua OnActivated mà không sửa 1 dòng trong PlayerDisc
            var customSkill = new CustomTacticalPressSkill();
            var disc = new PlayerDisc(customSkill);
            float baseSpeed = disc.EffectiveMoveSpeed;
            float baseRadius = disc.EffectiveRadius;
            var ball = new BallEntity(new Vector2D(0.55f, 0f));

            var cmd = new ActivateSkillCommand(disc, ball, baseKickForce: 8.0f, kickRange: 1.2f);
            cmd.Execute();

            Assert.IsTrue(cmd.WasTriggered);
            Assert.AreEqual(1, customSkill.ActivatedCount);
            Assert.That(disc.EffectiveMoveSpeed, Is.EqualTo(baseSpeed * 1.35f).Within(Eps));
            Assert.That(disc.EffectiveRadius, Is.EqualTo(baseRadius + 0.12f).Within(Eps));
            Assert.That(ball.Spin, Is.EqualTo(3.2f).Within(Eps));

            // 2. Kiểm chứng AccelerationBurstSkill đọc đúng speedMultiplier & buffDuration từ SkillConfig (không bị hard-code 1.6f / 2.5f)
            var jsonCfg = new SkillConfig
            {
                id = "AccelerationBurst",
                staminaCost = 25f,
                cooldown = 4f,
                speedMultiplier = 1.90f,
                buffDuration = 1.20f,
                powerMultiplier = 1.10f,
                dashImpulse = 1.40f
            };
            var burstDisc = new PlayerDisc(new AccelerationBurstSkill(jsonCfg));
            float v0 = burstDisc.BaseMoveSpeed;
            burstDisc.TryUseSkill(8f, out _);

            Assert.That(burstDisc.EffectiveMoveSpeed, Is.EqualTo(v0 * 1.90f).Within(Eps));
            burstDisc.Tick(1.30f); // Hết 1.20s từ JSON (nếu còn hard-code 2.5s cũ thì buff vẫn chưa tắt!)
            Assert.That(burstDisc.EffectiveMoveSpeed, Is.EqualTo(v0).Within(Eps));
        }

        [Test]
        public void RT05_Bug5_AntiTunneling_HighSpeedBallAtStep005_ShouldCollideWithThinBumperInsteadOfTunneling()
        {
            // Với dt = 0.05s và v = 10.5 m/s, bóng đi 0.525m trong 1 bước — lớn hơn đường kính của cả bóng (0.42m) lẫn bumper mỏng (0.36m).
            // Nếu không có StepPhysicsWithAntiTunneling chia bước con, bóng sẽ nhảy vọt từ X = -0.26 sang X = +0.265 xuyên qua bumper ở (0, 0)!
            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(4090UL));

            var bundle = new MatchSetupBundle
            {
                Bounds = new ArenaBounds(8.1f, 4.65f, 1.2f),
                Material = new PhysicsMaterialSpec("NeonDisco", surfaceFriction: 0.1f, wallRestitution: 0.9f)
            };
            bundle.Obstacles.Add(new ObstacleEntity("PinballBumper", Vector2D.Zero, radius: 0.18f, power: 1.2f));

            var fastBall = new BallEntity(new Vector2D(-0.26f, 0f)) { Velocity = new Vector2D(10.5f, 0f) };
            runner.LoadSetup(bundle, fastBall);

            runner.Step(0.05f);

            // Bóng bắt buộc phải va vào bumper và bật ngược sang chiều âm (-X), tuyệt đối không xuyên sang +X
            Assert.That(runner.Ball.Velocity.X, Is.LessThan(-5.0f));
            Assert.That(runner.Ball.Position.X, Is.LessThan(0f));
        }

        [Test]
        public void RT06_Bug6_KickoffReset2v2SpawnConsistency_AndDrawOutcomeShouldNotCountAsVictory()
        {
            var factory = new EntityFactory(new ArenaDatabase(), new BalancingDatabase());
            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(11UL));

            // Trong trận 2v2, cầu thủ thứ 2 Đội Xanh (#10) xuất phát ở (-5.5, 0)
            var bundle = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 2);
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero));
            PlayerDisc blueSecond = runner.AllDiscs[1];
            Assert.That(blueSecond.Position.X, Is.EqualTo(-5.5f).Within(Eps));
            Assert.That(blueSecond.Position.Y, Is.EqualTo(0.0f).Within(Eps));

            // Di chuyển cầu thủ đi chỗ khác rồi gọi ResetEntitiesToKickoff -> phải về đúng (-5.5, 0), KHÔNG bị lệch sang (-4.2, 1.65) của 3v3!
            blueSecond.Position = new Vector2D(2.1f, -3.0f);
            blueSecond.Velocity = new Vector2D(4f, 2f);
            MatchRulesEngine.ResetEntitiesToKickoff(runner);

            Assert.That(blueSecond.Position.X, Is.EqualTo(-5.5f).Within(Eps));
            Assert.That(blueSecond.Position.Y, Is.EqualTo(0.0f).Within(Eps));
            Assert.That(blueSecond.Velocity.Magnitude, Is.EqualTo(0f).Within(Eps));

            // Luật kết quả trận đấu: tỉ số hòa 1-1 phải là Draw (isVictory = false, isDraw = true)
            Assert.AreEqual(MatchOutcome.Draw, MatchRulesEngine.EvaluateOutcome(1, 1));
            HighScoreEntry drawEntry = MatchRulesEngine.CreateMatchRecord("13/12 22:00", GameMode.Campaign, "Classic", 1, 1);
            Assert.IsFalse(drawEntry.isVictory);
            Assert.IsTrue(drawEntry.isDraw);
        }

        [Test]
        public void RT07_Bug7_StrictConfigValidationAndInjectableRoleAssigner_ShouldRejectInvalidNamesAndSupportStub()
        {
            var arenaDb = new ArenaDatabase();
            arenaDb.arenas.Add(new ArenaConfig { id = "Classic", friction = 0.95f, wallBounciness = 0.72f, goalWidth = 2.4f });
            var factory = new EntityFactory(arenaDb, new BalancingDatabase());

            // Tên lạ trong cấu hình phải ném ConfigLoadException rõ ràng, không lặng lẽ nuốt lỗi về mặc định
            Assert.Throws<ConfigLoadException>(() => factory.CreatePhysicsSolver("QuantumSolver99"));
            Assert.Throws<ConfigLoadException>(() => factory.CreateTacticalPlanner("RandomWalkAI"));
            Assert.Throws<ConfigLoadException>(() => factory.CreateSkill("FireballUltimate"));
            Assert.Throws<ConfigLoadException>(() => factory.CreateAI("BenchWarmer"));
            Assert.Throws<ConfigLoadException>(() => factory.CreateMatchSetup(GameMode.Campaign, "UnknownMarsPitch", 3));

            // Save hỏng chứa NaN phải ném SaveCorruptedException
            var runner = new MatchSimulationRunner(
                new SemiImplicitEulerSolver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(7UL),
                roleAssigner: new StubFixedRoleAssigner());

            var badSave = new SaveGameData { formatVersion = 3, arenaId = "Classic", ballPosX = float.NaN };
            Assert.Throws<SaveCorruptedException>(() => MatchSnapshotService.RestoreSnapshotIntoRunner(runner, factory, badSave));

            // Kiểm chứng IRoleAssigner tiêm qua DI hoạt động độc lập không bị khóa cứng vào lớp static
            var stubAssigner = (StubFixedRoleAssigner)runner.RoleAssigner;
            var bundle = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 2);
            runner.LoadSetup(bundle);
            runner.Step(0.02f);
            Assert.GreaterOrEqual(stubAssigner.AssignCalls, 2);
            Assert.AreEqual(DynamicTacticalRole.Support, runner.AllDiscs[0].AssignedDynamicRole);
        }

        [Test]
        public void RT08_Bug8_DomainEncapsulationAndKickBallCommand_ShouldGuardAllMutatorsAndKickInCore()
        {
            var disc = new PlayerDisc(new ScreamerSkill());

            // Mọi setter/mutator trên PlayerDisc đều chặn giá trị âm, 0 hoặc NaN
            Assert.Throws<OutOfDomainParameterException>(() => disc.BaseMoveSpeed = 0f);
            Assert.Throws<OutOfDomainParameterException>(() => disc.BaseMoveSpeed = -3.5f);
            Assert.Throws<NumericalInstabilityException>(() => disc.DriveAcceleration = new Vector2D(float.NaN, 0f));
            Assert.Throws<OutOfDomainParameterException>(() => disc.ApplyBuff("BadDur", duration: 0f, speedMult: 1.2f));
            Assert.Throws<OutOfDomainParameterException>(() => disc.ApplyBuff("BadSpeed", duration: 1f, speedMult: -0.5f));

            // Luật sút bóng KickBallCommand thực thi hoàn toàn trong Core không cần GameBootstrapper
            disc.Position = new Vector2D(0f, 0f);
            var ball = new BallEntity(new Vector2D(0.65f, 0f));
            var kickCmd = new KickBallCommand(disc, ball, kickSpeed: 8.8f);
            kickCmd.Execute();

            Assert.IsTrue(kickCmd.DidKickBall);
            Assert.That(ball.Velocity.X, Is.EqualTo(8.8f).Within(1e-3f));
        }

        [Test]
        public void RT09_SuddenDeathRuleInCore_FirstGoalShouldImmediatelyTransitionToEnded()
        {
            var runner = new MatchSimulationRunner(
                new SemiImplicitEulerSolver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(55UL));

            var bundle = new MatchSetupBundle
            {
                Mode = GameMode.SuddenDeath,
                Bounds = new ArenaBounds(8.1f, 4.65f, 1.2f),
                LeftGoal = new GoalFrame(Team.Blue, -8.1f, 1.2f),
                RightGoal = new GoalFrame(Team.Red, 8.1f, 1.2f)
            };
            // Bóng sát vạch vôi khung thành Đội Đỏ đang bay vào lưới
            var ball = new BallEntity(new Vector2D(8.02f, 0f)) { Velocity = new Vector2D(9.5f, 0f) };
            runner.LoadSetup(bundle, ball);

            runner.Step(0.02f);

            Assert.AreEqual(1, runner.StateMachine.BlueScore);
            Assert.AreEqual(MatchState.Ended, runner.StateMachine.CurrentState);
        }

        [Test]
        public void RT10_SoftFirstTouchAndDribbleControl_RunningIntoBallShouldKeepBallCloseToFeet()
        {
            var factory = new EntityFactory(new ArenaDatabase(), new BalancingDatabase());
            var runner = new MatchSimulationRunner(
                new RungeKutta4Solver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                new MatchEventBus(),
                new XorShiftRng(2026UL));

            var bundle = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 1);
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero));
            PlayerDisc p7 = runner.AllDiscs[0];
            runner.SetHumanControlled(p7, true);

            // 1. Đỡ bóng bước một: Bóng đang bay nhanh (-8.0 m/s) đập vào chân cầu thủ đang đứng yên -> bóng phải được hãm êm (< 0.8 m/s), không dội ngược đi xa
            p7.Position = new Vector2D(-1.0f, 0f);
            p7.Velocity = Vector2D.Zero;
            runner.Ball.Position = new Vector2D(-0.48f, 0f);
            runner.Ball.Velocity = new Vector2D(-8.0f, 0f);
            runner.Step(1f / 60f);
            Assert.That(runner.Ball.Velocity.Magnitude, Is.LessThan(0.85f));

            // 2. Dẫn bóng: Cầu thủ chạy đều sang phải (DriveAcceleration) đẩy quả bóng trong 0.35s -> khoảng cách mép giày tới bóng luôn sát (< 0.45m)
            p7.Position = new Vector2D(-2.0f, 0f);
            p7.Velocity = new Vector2D(4.4f, 0f);
            runner.Ball.Position = new Vector2D(-1.42f, 0f);
            runner.Ball.Velocity = Vector2D.Zero;
            float gamma = SemiImplicitEulerSolver.ComputeDiscLinearDamping(p7, runner.Material, 1f);

            for (int i = 0; i < 21; i++)
            {
                p7.DriveAcceleration = new Vector2D(4.4f * gamma, 0f);
                runner.Step(1f / 60f);
            }

            float gapBetweenShoeAndBall = Vector2D.Distance(p7.Position, runner.Ball.Position) - (p7.EffectiveRadius + runner.Ball.Radius);
            Assert.That(gapBetweenShoeAndBall, Is.LessThan(0.45f));
        }
    }
}
