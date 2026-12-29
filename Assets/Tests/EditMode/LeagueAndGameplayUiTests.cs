using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Tests
{
    /// <summary>
    /// [Unit Tests cho Hệ thống League 8 đội (14 vòng), Đội hình 4v4, Độ khó AI, Chuyền bóng PassBallCommand & Golden Goal]
    /// Chạy Headless 100% tách biệt UnityEngine.
    /// </summary>
    [TestFixture]
    public class LeagueAndGameplayUiTests
    {
        private const float Eps = 1e-4f;

        [Test]
        public void LG01_LeagueDoubleRoundRobin_ShouldGenerate56UniqueFixturesAcross14RoundsWithHomeAndAway()
        {
            var league = new LeagueSeasonManager(new XorShiftRng(202604090UL));
            league.StartNewSeason("Brazil", teamSize: 3, difficulty: AIDifficulty.Easy, selectedSkillId: "Screamer");

            // 8 đội x 7 cặp x 2 lượt = 56 trận, mỗi vòng 4 trận, mỗi đội gặp đủ 7 đối thủ (1 sân nhà + 1 sân khách)
            Assert.AreEqual(56, league.AllFixtures.Count);
            Assert.AreEqual(1, league.CurrentRound);
            Assert.IsFalse(league.IsSeasonFinished);

            for (int r = 1; r <= LeagueSeasonManager.TotalRounds; r++)
            {
                var roundMatches = league.GetRoundFixtures(r);
                Assert.AreEqual(4, roundMatches.Count);

                var seenInRound = new HashSet<string>();
                foreach (var f in roundMatches)
                {
                    Assert.AreNotEqual(f.homeNationId, f.awayNationId);
                    Assert.IsTrue(seenInRound.Add(f.homeNationId));
                    Assert.IsTrue(seenInRound.Add(f.awayNationId));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(f.arenaId));
                }
            }

            // Kiểm tra từng cặp đấu đều xuất hiện đúng 1 lần lượt đi (A vs B) và 1 lần lượt về (B vs A)
            var directedPairs = new HashSet<string>();
            foreach (var f in league.AllFixtures)
            {
                Assert.IsTrue(directedPairs.Add($"{f.homeNationId}->{f.awayNationId}"));
            }
            Assert.AreEqual(56, directedPairs.Count);
        }

        [Test]
        public void LG02_LeagueSeasonPlaythroughAndDeterministicSeed_ShouldReproduceIdenticalStandingsAndSaveLoad()
        {
            var league1 = new LeagueSeasonManager(new XorShiftRng(4090UL));
            var league2 = new LeagueSeasonManager(new XorShiftRng(4090UL));

            league1.StartNewSeason("Argentina", teamSize: 4, difficulty: AIDifficulty.Normal, selectedSkillId: "PhenomenalPass");
            league2.StartNewSeason("Argentina", teamSize: 4, difficulty: AIDifficulty.Normal, selectedSkillId: "PhenomenalPass");

            // Chơi trọn vẹn 14 vòng với cùng kết quả người chơi -> bảng xếp hạng và vua phá lưới phải trùng khớp 100% theo Seed
            for (int r = 1; r <= LeagueSeasonManager.TotalRounds; r++)
            {
                league1.RecordPlayerRoundResult(playerGoals: 2, opponentGoals: 1);
                league2.RecordPlayerRoundResult(playerGoals: 2, opponentGoals: 1);
            }

            Assert.IsTrue(league1.IsSeasonFinished);
            var st1 = league1.ComputeStandings();
            var st2 = league2.ComputeStandings();
            Assert.AreEqual(8, st1.Count);
            for (int i = 0; i < 8; i++)
            {
                Assert.AreEqual(st1[i].NationId, st2[i].NationId);
                Assert.AreEqual(st1[i].Points, st2[i].Points);
                Assert.AreEqual(st1[i].GoalDifference, st2[i].GoalDifference);
                Assert.AreEqual(14, st1[i].Played);
            }

            // Kiểm chứng Argentina thắng cả 14 trận = 42 điểm đứng đầu bảng
            Assert.AreEqual("Argentina", st1[0].NationId);
            Assert.AreEqual(42, st1[0].Points);
            Assert.IsTrue(st1[0].IsPlayer);
            Assert.Greater(league1.GetTopScorers(5).Count, 0);

            // Kiểm chứng Save -> Restore mùa giải League giữ nguyên 100% BXH & Vua phá lưới
            LeagueSaveData saved = league1.ExportSaveData();
            var restored = new LeagueSeasonManager(new XorShiftRng(1UL));
            restored.RestoreFromSaveData(saved);
            var stRestored = restored.ComputeStandings();
            Assert.AreEqual("Argentina", stRestored[0].NationId);
            Assert.AreEqual(42, stRestored[0].Points);
            Assert.IsTrue(restored.IsSeasonFinished);
        }

        [Test]
        public void LG03_LeagueStandingsTieBreakers_ShouldPrioritizePointsThenWinsThenGDThenGF()
        {
            // Kiểm chứng tiêu chí phụ #2 (Wins): Đội A (2 thắng, 0 hòa = 6 điểm) xếp trên Đội B (1 thắng, 3 hòa = 6 điểm) cùng số điểm!
            var league = new LeagueSeasonManager(new XorShiftRng(77UL));
            var customSave = new LeagueSaveData
            {
                playerNationId = "Brazil",
                currentRound = 5,
                lotTieBreakOrder = NationCatalog.All.Select(n => n.Id).ToList(),
                fixtures = new List<LeagueFixture>
                {
                    // Brazil: 2W 0D 2L = 6 pts (2 wins, GD=0, GF=2)
                    new LeagueFixture { roundNumber = 1, homeNationId = "Brazil", awayNationId = "Mexico", isPlayed = true, homeGoals = 1, awayGoals = 0 },
                    new LeagueFixture { roundNumber = 2, homeNationId = "Brazil", awayNationId = "Spain",  isPlayed = true, homeGoals = 1, awayGoals = 0 },
                    new LeagueFixture { roundNumber = 3, homeNationId = "Brazil", awayNationId = "France", isPlayed = true, homeGoals = 0, awayGoals = 1 },
                    new LeagueFixture { roundNumber = 4, homeNationId = "Brazil", awayNationId = "England",isPlayed = true, homeGoals = 0, awayGoals = 1 },
                    // Argentina: 1W 3D 0L = 6 pts (1 win, GD=+1, GF=4) -> cùng 6 điểm nhưng ít trận thắng hơn Brazil nên xếp SAU Brazil theo luật 3-1-0 Tie-Breaker #2 (Wins)!
                    new LeagueFixture { roundNumber = 1, homeNationId = "Argentina", awayNationId = "UnitedStates", isPlayed = true, homeGoals = 1, awayGoals = 0 },
                    new LeagueFixture { roundNumber = 2, homeNationId = "Argentina", awayNationId = "Portugal",     isPlayed = true, homeGoals = 1, awayGoals = 1 },
                    new LeagueFixture { roundNumber = 3, homeNationId = "Argentina", awayNationId = "Mexico",       isPlayed = true, homeGoals = 1, awayGoals = 1 },
                    new LeagueFixture { roundNumber = 4, homeNationId = "Argentina", awayNationId = "Spain",        isPlayed = true, homeGoals = 1, awayGoals = 1 }
                }
            };
            league.RestoreFromSaveData(customSave);

            var standings = league.ComputeStandings();
            int idxBrazil = standings.FindIndex(r => r.NationId == "Brazil");
            int idxArg = standings.FindIndex(r => r.NationId == "Argentina");

            Assert.AreEqual(6, standings[idxBrazil].Points);
            Assert.AreEqual(6, standings[idxArg].Points);
            Assert.Less(idxBrazil, idxArg);
        }

        [Test]
        public void LG04_TeamSize4v4AndDifficultyScaling_ShouldCreate8DiscsAndScaleBotSpeedProperly()
        {
            var factory = new EntityFactory(new ArenaDatabase(), new BalancingDatabase());

            var easyBundle = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 4, playerPrimarySkill: "Screamer", difficulty: AIDifficulty.Easy);
            var hardBundle = factory.CreateMatchSetup(GameMode.Campaign, "Classic", teamSize: 4, playerPrimarySkill: "Screamer", difficulty: AIDifficulty.Hard);

            Assert.AreEqual(4, easyBundle.BlueTeam.Count);
            Assert.AreEqual(4, easyBundle.EnemyTeam.Count);
            Assert.AreEqual(9, easyBundle.BlueTeam[3].Disc.JerseyNumber);
            Assert.AreEqual(11, easyBundle.EnemyTeam[3].Disc.JerseyNumber);

            // Hard AI có tốc độ nền cao hơn Easy AI rõ rệt, trong khi Player #7 giữ nguyên mốc 4.40 m/s
            Assert.That(easyBundle.BlueTeam[0].Disc.BaseMoveSpeed, Is.EqualTo(4.40f).Within(Eps));
            Assert.That(hardBundle.BlueTeam[0].Disc.BaseMoveSpeed, Is.EqualTo(4.40f).Within(Eps));
            Assert.That(hardBundle.EnemyTeam[0].Disc.BaseMoveSpeed, Is.GreaterThan(easyBundle.EnemyTeam[0].Disc.BaseMoveSpeed * 1.15f));
        }

        [Test]
        public void LG05_PassBallCommand_ShouldPassBallTowardsOpenForwardTeammate()
        {
            var passer = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(-1.0f, 0f) };
            var wingMate = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(2.5f, 2.0f) };
            var backMate = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(-5.0f, -1.0f) };
            var ball = new BallEntity(new Vector2D(-0.55f, 0f));

            var cmd = new PassBallCommand(passer, ball, new[] { passer, wingMate, backMate }, passSpeed: 7.6f);
            cmd.Execute();

            Assert.IsTrue(cmd.DidPassBall);
            Assert.AreSame(wingMate, cmd.TargetTeammate);
            Vector2D expectedDir = (wingMate.Position - ball.Position).Normalized;
            Assert.That(Vector2D.Dot(ball.Velocity.Normalized, expectedDir), Is.GreaterThan(0.99f));
        }

        [Test]
        public void LG06_FriendlyGoldenGoalOvertime_TiedAtFullTimeShouldEnterOvertimeAndEndOnNextGoal()
        {
            var bus = new MatchEventBus();
            int goldenGoalTriggered = 0;
            bus.OnGoldenGoalStarted += () => goldenGoalTriggered++;

            var runner = new MatchSimulationRunner(
                new SemiImplicitEulerSolver(),
                new CollisionResolver(),
                new PotentialFieldPlanner(),
                bus,
                new XorShiftRng(99UL),
                matchDurationSeconds: 15f);

            var bundle = new MatchSetupBundle
            {
                Mode = GameMode.Campaign,
                EnableGoldenGoalOvertime = true,
                MatchDurationSeconds = 15f,
                Bounds = new ArenaBounds(8.1f, 4.65f, 1.2f),
                LeftGoal = new GoalFrame(Team.Blue, -8.1f, 1.2f),
                RightGoal = new GoalFrame(Team.Red, 8.1f, 1.2f)
            };
            runner.LoadSetup(bundle, new BallEntity(Vector2D.Zero));

            // Đưa đồng hồ về sát 0 khi đang hòa 0 - 0 -> bước tiếp theo phải vào hiệp phụ Golden Goal, KHÔNG kết thúc trận
            runner.StateMachine.RestoreState(0, 0, 0.01f, MatchState.Playing);
            runner.Step(0.02f);

            Assert.AreEqual(1, goldenGoalTriggered);
            Assert.IsTrue(runner.StateMachine.IsGoldenGoalOvertime);
            Assert.AreEqual(MatchState.Playing, runner.StateMachine.CurrentState);

            // Ghi bàn thắng vàng -> trận kết thúc ngay lập tức!
            runner.Ball.Position = new Vector2D(8.05f, 0f);
            runner.Ball.Velocity = new Vector2D(8.5f, 0f);
            runner.Step(0.02f);

            Assert.AreEqual(1, runner.StateMachine.BlueScore);
            Assert.AreEqual(MatchState.Ended, runner.StateMachine.CurrentState);
        }
    }
}
