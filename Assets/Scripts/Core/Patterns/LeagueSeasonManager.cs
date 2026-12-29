using System;
using System.Collections.Generic;
using System.Linq;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [TV2 Domain Service - Quản trị Mùa Giải League 8 Đội / 14 Vòng (Home & Away Double Round-Robin)]
    /// Hoàn toàn độc lập UnityEngine (100% Headless Unit-Testable & tái lập tất định 100% theo Seed qua IRng):
    /// - Sinh lịch Berger vòng tròn 2 lượt (14 vòng x 4 trận = 56 trận) kèm chọn sân ngẫu nhiên mỗi vòng (Random Map System).
    /// - Giả lập các trận AI-vs-AI còn lại trong vòng theo chỉ số tấn công/phòng ngự + IRng.
    /// - Xếp hạng đúng đủ 6 bậc tiêu chí phụ: (1) Points (3-1-0), (2) Wins, (3) GD, (4) GF, (5) Head-to-Head, (6) Draw of Lots.
    /// </summary>
    public sealed class LeagueSeasonManager
    {
        public const int TotalRounds = 14;
        public const int FixedLeagueMatchSeconds = 300; // 5 MIN FIXED như thiết kế

        private static readonly string[] DefaultArenaPool = { "Classic", "Ice", "NeonDisco", "Street", "NarrowTurbo" };

        private readonly IRng _rng;
        private readonly List<LeagueFixture> _fixtures = new List<LeagueFixture>();
        private readonly List<TopScorerEntry> _scorers = new List<TopScorerEntry>();
        private readonly List<string> _lotOrder = new List<string>();

        public string PlayerNationId { get; private set; }
        public int TeamSize { get; private set; }
        public AIDifficulty Difficulty { get; private set; }
        public string SelectedSkillId { get; private set; }
        public int MatchDurationSeconds { get; private set; }
        public int CurrentRound { get; private set; }
        public bool IsSeasonFinished { get; private set; }
        public ulong SeasonSeed { get; private set; }

        public IReadOnlyList<LeagueFixture> AllFixtures => _fixtures;

        public LeagueSeasonManager(IRng rng)
        {
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public void StartNewSeason(
            string playerNationId,
            int teamSize = 3,
            AIDifficulty difficulty = AIDifficulty.Easy,
            string selectedSkillId = "Screamer",
            int matchDurationSeconds = FixedLeagueMatchSeconds,
            IReadOnlyList<string> availableArenaIds = null)
        {
            NationInfo chosen = NationCatalog.GetById(playerNationId);
            PlayerNationId = chosen.Id;
            TeamSize = Math.Clamp(teamSize, 3, 4);
            Difficulty = difficulty;
            SelectedSkillId = string.IsNullOrWhiteSpace(selectedSkillId) ? "Screamer" : selectedSkillId;
            MatchDurationSeconds = Math.Max(60, matchDurationSeconds);
            CurrentRound = 1;
            IsSeasonFinished = false;
            SeasonSeed = _rng.Seed;

            _fixtures.Clear();
            _scorers.Clear();
            _lotOrder.Clear();

            IReadOnlyList<string> arenas = (availableArenaIds != null && availableArenaIds.Count > 0)
                ? availableArenaIds
                : DefaultArenaPool;

            // Xáo trộn thứ tự bốc thăm (Tiêu chí phụ #6: Draw of lots) tất định theo IRng
            var nationIds = NationCatalog.All.Select(n => n.Id).ToList();
            _lotOrder.AddRange(nationIds);
            for (int i = _lotOrder.Count - 1; i > 0; i--)
            {
                int j = Math.Clamp((int)(_rng.NextFloat() * (i + 1)), 0, i);
                (_lotOrder[i], _lotOrder[j]) = (_lotOrder[j], _lotOrder[i]);
            }

            GenerateDoubleRoundRobinBergerSchedule(nationIds, arenas);
        }

        private void GenerateDoubleRoundRobinBergerSchedule(List<string> teams, IReadOnlyList<string> arenas)
        {
            int n = teams.Count; // 8 đội
            int halfRounds = n - 1; // 7 vòng lượt đi
            var rotating = new List<string>(teams);

            // Lượt đi: Round 1..7
            var firstHalf = new List<LeagueFixture>();
            for (int r = 0; r < halfRounds; r++)
            {
                int roundNum = r + 1;
                string roundArena = arenas[Math.Clamp((int)(_rng.NextFloat() * arenas.Count), 0, arenas.Count - 1)];

                for (int i = 0; i < n / 2; i++)
                {
                    string tA = rotating[i];
                    string tB = rotating[n - 1 - i];
                    bool flip = (r % 2 == 1 && i == 0);
                    firstHalf.Add(new LeagueFixture
                    {
                        roundNumber = roundNum,
                        homeNationId = flip ? tB : tA,
                        awayNationId = flip ? tA : tB,
                        arenaId = roundArena,
                        isPlayed = false
                    });
                }

                // Quay vòng Berger (giữ cố định teams[0], xoay phần còn lại)
                string last = rotating[n - 1];
                rotating.RemoveAt(n - 1);
                rotating.Insert(1, last);
            }

            _fixtures.AddRange(firstHalf);

            // Lượt về: Round 8..14 (đảo sân nhà / sân khách & chọn sân ngẫu nhiên mới mỗi vòng)
            for (int r = 0; r < halfRounds; r++)
            {
                int targetRound = halfRounds + r + 1;
                string roundArena = arenas[Math.Clamp((int)(_rng.NextFloat() * arenas.Count), 0, arenas.Count - 1)];
                int srcRound = r + 1;

                for (int i = 0; i < firstHalf.Count; i++)
                {
                    if (firstHalf[i].roundNumber != srcRound) continue;
                    _fixtures.Add(new LeagueFixture
                    {
                        roundNumber = targetRound,
                        homeNationId = firstHalf[i].awayNationId,
                        awayNationId = firstHalf[i].homeNationId,
                        arenaId = roundArena,
                        isPlayed = false
                    });
                }
            }
        }

        public LeagueFixture GetCurrentPlayerFixture()
        {
            if (IsSeasonFinished || CurrentRound > TotalRounds) return null;
            for (int i = 0; i < _fixtures.Count; i++)
            {
                if (_fixtures[i].roundNumber == CurrentRound && _fixtures[i].Involves(PlayerNationId))
                    return _fixtures[i];
            }
            return null;
        }

        public List<LeagueFixture> GetRoundFixtures(int roundNumber)
            => _fixtures.Where(f => f.roundNumber == roundNumber).ToList();

        /// <summary>
        /// Ghi nhận kết quả trận đấu của người chơi ở vòng hiện tại, tự động giả lập 3 trận AI khác cùng vòng
        /// bằng IRng tất định, cập nhật danh sách Top Scorers và tiến sang vòng tiếp theo.
        /// </summary>
        public void RecordPlayerRoundResult(int playerGoals, int opponentGoals)
        {
            if (IsSeasonFinished) return;
            if (playerGoals < 0 || opponentGoals < 0)
                throw new OutOfDomainParameterException("goals", Math.Min(playerGoals, opponentGoals), ">= 0");

            List<LeagueFixture> roundMatches = GetRoundFixtures(CurrentRound);
            for (int i = 0; i < roundMatches.Count; i++)
            {
                LeagueFixture f = roundMatches[i];
                if (f.isPlayed) continue;

                if (f.Involves(PlayerNationId))
                {
                    bool playerIsHome = string.Equals(f.homeNationId, PlayerNationId, StringComparison.OrdinalIgnoreCase);
                    f.homeGoals = playerIsHome ? playerGoals : opponentGoals;
                    f.awayGoals = playerIsHome ? opponentGoals : playerGoals;
                    f.isPlayed = true;
                }
                else
                {
                    SimulateAiFixture(f);
                }

                AttributeFixtureGoalsToScorers(f);
            }

            if (CurrentRound >= TotalRounds)
            {
                IsSeasonFinished = true;
            }
            else
            {
                CurrentRound++;
            }
        }

        private void SimulateAiFixture(LeagueFixture f)
        {
            NationInfo home = NationCatalog.GetById(f.homeNationId);
            NationInfo away = NationCatalog.GetById(f.awayNationId);

            float homeExpected = 1.6f * (home.AttackRating / away.DefenseRating) + 0.15f;
            float awayExpected = 1.5f * (away.AttackRating / home.DefenseRating);

            f.homeGoals = SampleDiscreteGoals(homeExpected);
            f.awayGoals = SampleDiscreteGoals(awayExpected);
            f.isPlayed = true;
        }

        private int SampleDiscreteGoals(float expected)
        {
            int goals = 0;
            float prob = Math.Clamp(expected / 5f, 0.08f, 0.65f);
            for (int chance = 0; chance < 5; chance++)
            {
                if (_rng.NextFloat() < prob) goals++;
            }
            return goals;
        }

        private void AttributeFixtureGoalsToScorers(LeagueFixture f)
        {
            DistributeGoals(f.homeNationId, f.homeGoals);
            DistributeGoals(f.awayNationId, f.awayGoals);
        }

        private void DistributeGoals(string nationId, int goalCount)
        {
            if (goalCount <= 0) return;
            NationInfo nation = NationCatalog.GetById(nationId);
            int[] jerseys = { 7, 10, 9, 2 };

            for (int g = 0; g < goalCount; g++)
            {
                float r = _rng.NextFloat();
                int idx = r < 0.45f ? 0 : (r < 0.75f ? 1 : (r < 0.92f ? 2 : 3));
                idx = Math.Clamp(idx, 0, nation.ScorerNames.Count - 1);
                string name = nation.ScorerNames[idx];
                int jersey = jerseys[Math.Clamp(idx, 0, jerseys.Length - 1)];

                TopScorerEntry existing = _scorers.FirstOrDefault(s =>
                    string.Equals(s.nationId, nationId, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(s.playerName, name, StringComparison.OrdinalIgnoreCase));

                if (existing != null)
                {
                    existing.goals++;
                }
                else
                {
                    _scorers.Add(new TopScorerEntry
                    {
                        playerName = name,
                        nationId = nationId,
                        jerseyNumber = jersey,
                        goals = 1
                    });
                }
            }
        }

        /// <summary>
        /// Tính bảng xếp hạng 8 đội theo đúng đủ 6 bậc tiêu chí phụ (3-1-0 Points and Tie-Breakers):
        /// 1. Points -> 2. Wins -> 3. Goal Difference -> 4. Goals Scored -> 5. Head-to-Head points -> 6. Draw of lots.
        /// </summary>
        public List<LeagueStandingRow> ComputeStandings()
        {
            var rows = new List<LeagueStandingRow>(NationCatalog.All.Count);
            for (int i = 0; i < NationCatalog.All.Count; i++)
            {
                NationInfo nation = NationCatalog.All[i];
                int p = 0, w = 0, d = 0, l = 0, gf = 0, ga = 0;

                for (int k = 0; k < _fixtures.Count; k++)
                {
                    LeagueFixture f = _fixtures[k];
                    if (!f.isPlayed || !f.Involves(nation.Id)) continue;

                    bool isHome = string.Equals(f.homeNationId, nation.Id, StringComparison.OrdinalIgnoreCase);
                    int scored = isHome ? f.homeGoals : f.awayGoals;
                    int conceded = isHome ? f.awayGoals : f.homeGoals;

                    p++;
                    gf += scored;
                    ga += conceded;
                    if (scored > conceded) w++;
                    else if (scored == conceded) d++;
                    else l++;
                }

                rows.Add(new LeagueStandingRow(
                    nation.Id,
                    nation.DisplayName,
                    p, w, d, l, gf, ga,
                    string.Equals(nation.Id, PlayerNationId, StringComparison.OrdinalIgnoreCase)));
            }

            rows.Sort(CompareStandingRows);
            return rows;
        }

        private int CompareStandingRows(LeagueStandingRow a, LeagueStandingRow b)
        {
            // 1. Points (cao hơn xếp trên)
            int cmp = b.Points.CompareTo(a.Points);
            if (cmp != 0) return cmp;

            // 2. Wins
            cmp = b.Wins.CompareTo(a.Wins);
            if (cmp != 0) return cmp;

            // 3. Goal Difference (GD)
            cmp = b.GoalDifference.CompareTo(a.GoalDifference);
            if (cmp != 0) return cmp;

            // 4. Goals Scored (GF)
            cmp = b.GoalsFor.CompareTo(a.GoalsFor);
            if (cmp != 0) return cmp;

            // 5. Head-to-head points between the tied teams
            int h2hA = ComputeHeadToHeadPoints(a.NationId, b.NationId);
            int h2hB = ComputeHeadToHeadPoints(b.NationId, a.NationId);
            cmp = h2hB.CompareTo(h2hA);
            if (cmp != 0) return cmp;

            // 6. Draw of lots (thứ tự bốc thăm cố định từ đầu mùa giải)
            int lotA = _lotOrder.IndexOf(a.NationId);
            int lotB = _lotOrder.IndexOf(b.NationId);
            return lotA.CompareTo(lotB);
        }

        private int ComputeHeadToHeadPoints(string teamId, string opponentId)
        {
            int pts = 0;
            for (int i = 0; i < _fixtures.Count; i++)
            {
                LeagueFixture f = _fixtures[i];
                if (!f.isPlayed) continue;
                if (string.Equals(f.homeNationId, teamId, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(f.awayNationId, opponentId, StringComparison.OrdinalIgnoreCase))
                {
                    if (f.homeGoals > f.awayGoals) pts += 3;
                    else if (f.homeGoals == f.awayGoals) pts += 1;
                }
                else if (string.Equals(f.awayNationId, teamId, StringComparison.OrdinalIgnoreCase) &&
                         string.Equals(f.homeNationId, opponentId, StringComparison.OrdinalIgnoreCase))
                {
                    if (f.awayGoals > f.homeGoals) pts += 3;
                    else if (f.awayGoals == f.homeGoals) pts += 1;
                }
            }
            return pts;
        }

        public List<TopScorerEntry> GetTopScorers(int limit = 10)
        {
            return _scorers
                .OrderByDescending(s => s.goals)
                .ThenBy(s => s.playerName, StringComparer.Ordinal)
                .Take(Math.Max(1, limit))
                .ToList();
        }

        public LeagueSaveData ExportSaveData()
        {
            return new LeagueSaveData
            {
                formatVersion = 1,
                seasonSeed = SeasonSeed,
                playerNationId = PlayerNationId,
                teamSize = TeamSize,
                difficulty = Difficulty.ToString(),
                selectedSkillId = SelectedSkillId,
                matchDurationSeconds = MatchDurationSeconds,
                currentRound = CurrentRound,
                isSeasonFinished = IsSeasonFinished,
                lotTieBreakOrder = new List<string>(_lotOrder),
                fixtures = _fixtures.Select(f => new LeagueFixture
                {
                    roundNumber = f.roundNumber,
                    homeNationId = f.homeNationId,
                    awayNationId = f.awayNationId,
                    arenaId = f.arenaId,
                    isPlayed = f.isPlayed,
                    homeGoals = f.homeGoals,
                    awayGoals = f.awayGoals
                }).ToList(),
                topScorers = _scorers.Select(s => new TopScorerEntry
                {
                    playerName = s.playerName,
                    nationId = s.nationId,
                    jerseyNumber = s.jerseyNumber,
                    goals = s.goals
                }).ToList()
            };
        }

        public void RestoreFromSaveData(LeagueSaveData data)
        {
            if (data == null || data.fixtures == null || data.fixtures.Count == 0)
                throw new SaveCorruptedException("LeagueSaveData is null or missing fixtures.");

            SeasonSeed = data.seasonSeed;
            PlayerNationId = NationCatalog.GetById(data.playerNationId).Id;
            TeamSize = Math.Clamp(data.teamSize, 3, 4);
            Difficulty = Enum.TryParse(data.difficulty, true, out AIDifficulty parsed) ? parsed : AIDifficulty.Easy;
            SelectedSkillId = string.IsNullOrWhiteSpace(data.selectedSkillId) ? "Screamer" : data.selectedSkillId;
            MatchDurationSeconds = Math.Max(60, data.matchDurationSeconds);
            CurrentRound = Math.Clamp(data.currentRound, 1, TotalRounds);
            IsSeasonFinished = data.isSeasonFinished;

            _lotOrder.Clear();
            if (data.lotTieBreakOrder != null && data.lotTieBreakOrder.Count > 0)
                _lotOrder.AddRange(data.lotTieBreakOrder);
            else
                _lotOrder.AddRange(NationCatalog.All.Select(n => n.Id));

            _fixtures.Clear();
            _fixtures.AddRange(data.fixtures);

            _scorers.Clear();
            if (data.topScorers != null) _scorers.AddRange(data.topScorers);
        }
    }
}
