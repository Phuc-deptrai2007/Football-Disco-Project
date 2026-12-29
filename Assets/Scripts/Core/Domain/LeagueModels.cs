using System;
using System.Collections.Generic;

namespace DiscoFootball.Core.Domain
{
    public enum AIDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    /// <summary>
    /// [Value Object bất biến] Hồ sơ đội tuyển quốc gia cho chế độ Friendly Match & League 8 đội (14 vòng).
    /// </summary>
    public sealed class NationInfo
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string ShortCode { get; }
        public string FlagSpriteKey { get; }
        public float AttackRating { get; }
        public float DefenseRating { get; }
        public IReadOnlyList<string> ScorerNames { get; }

        public NationInfo(
            string id,
            string displayName,
            string shortCode,
            string flagSpriteKey,
            float attackRating,
            float defenseRating,
            IReadOnlyList<string> scorerNames)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Nation Id must not be empty.", nameof(id));
            if (attackRating <= 0f || float.IsNaN(attackRating))
                throw new OutOfDomainParameterException(nameof(attackRating), attackRating, "> 0");
            if (defenseRating <= 0f || float.IsNaN(defenseRating))
                throw new OutOfDomainParameterException(nameof(defenseRating), defenseRating, "> 0");

            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName;
            ShortCode = string.IsNullOrWhiteSpace(shortCode) ? id.Substring(0, Math.Min(3, id.Length)).ToUpperInvariant() : shortCode;
            FlagSpriteKey = string.IsNullOrWhiteSpace(flagSpriteKey) ? $"Flag_{id}" : flagSpriteKey;
            AttackRating = attackRating;
            DefenseRating = defenseRating;
            ScorerNames = scorerNames ?? new[] { $"{DisplayName} #7", $"{DisplayName} #10", $"{DisplayName} #9", $"{DisplayName} #2" };
        }
    }

    /// <summary>
    /// Danh mục bất biến 8 đội tuyển chuẩn của Disco Soccer (Brazil, Argentina, Mexico, Spain, France, England, United States, Portugal).
    /// </summary>
    public static class NationCatalog
    {
        public static readonly IReadOnlyList<NationInfo> All = new[]
        {
            new NationInfo("Brazil", "Brazil", "BRA", "Flag_Brazil", 1.12f, 1.04f, new[] { "Vini Jr", "Raphinha", "Rodrygo", "Bruno G." }),
            new NationInfo("Argentina", "Argentina", "ARG", "Flag_Argentina", 1.14f, 1.08f, new[] { "L. Messi", "J. Alvarez", "L. Martinez", "Mac Allister" }),
            new NationInfo("Mexico", "Mexico", "MEX", "Flag_Mexico", 0.98f, 1.00f, new[] { "S. Gimenez", "H. Lozano", "R. Jimenez", "E. Alvarez" }),
            new NationInfo("Spain", "Spain", "ESP", "Flag_Spain", 1.10f, 1.07f, new[] { "L. Yamal", "N. Williams", "Pedri", "D. Olmo" }),
            new NationInfo("France", "France", "FRA", "Flag_France", 1.15f, 1.06f, new[] { "K. Mbappe", "A. Griezmann", "O. Dembele", "B. Barcola" }),
            new NationInfo("England", "England", "ENG", "Flag_England", 1.08f, 1.06f, new[] { "H. Kane", "J. Bellingham", "B. Saka", "P. Foden" }),
            new NationInfo("UnitedStates", "United States", "USA", "Flag_UnitedStates", 0.99f, 0.98f, new[] { "C. Pulisic", "F. Balogun", "T. Weah", "W. McKennie" }),
            new NationInfo("Portugal", "Portugal", "POR", "Flag_Portugal", 1.09f, 1.05f, new[] { "C. Ronaldo", "B. Fernandes", "R. Leao", "B. Silva" })
        };

        public static NationInfo GetById(string nationId)
        {
            if (!string.IsNullOrWhiteSpace(nationId))
            {
                for (int i = 0; i < All.Count; i++)
                {
                    if (string.Equals(All[i].Id, nationId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(All[i].DisplayName, nationId, StringComparison.OrdinalIgnoreCase))
                        return All[i];
                }
            }
            return All[0];
        }
    }

    [Serializable]
    public sealed class LeagueFixture
    {
        public int roundNumber;
        public string homeNationId;
        public string awayNationId;
        public string arenaId;
        public bool isPlayed;
        public int homeGoals;
        public int awayGoals;

        public bool Involves(string nationId)
            => string.Equals(homeNationId, nationId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(awayNationId, nationId, StringComparison.OrdinalIgnoreCase);

        public string GetOpponentOf(string nationId)
            => string.Equals(homeNationId, nationId, StringComparison.OrdinalIgnoreCase)
                ? awayNationId
                : homeNationId;
    }

    public sealed class LeagueStandingRow
    {
        public string NationId { get; }
        public string DisplayName { get; }
        public int Played { get; }
        public int Wins { get; }
        public int Draws { get; }
        public int Losses { get; }
        public int GoalsFor { get; }
        public int GoalsAgainst { get; }
        public int GoalDifference => GoalsFor - GoalsAgainst;
        public int Points => Wins * 3 + Draws;
        public bool IsPlayer { get; }

        public LeagueStandingRow(
            string nationId,
            string displayName,
            int played,
            int wins,
            int draws,
            int losses,
            int goalsFor,
            int goalsAgainst,
            bool isPlayer)
        {
            NationId = nationId;
            DisplayName = displayName;
            Played = played;
            Wins = wins;
            Draws = draws;
            Losses = losses;
            GoalsFor = goalsFor;
            GoalsAgainst = goalsAgainst;
            IsPlayer = isPlayer;
        }
    }

    [Serializable]
    public sealed class TopScorerEntry
    {
        public string playerName;
        public string nationId;
        public int jerseyNumber;
        public int goals;
    }

    [Serializable]
    public sealed class LeagueSaveData
    {
        public int formatVersion = 1;
        public ulong seasonSeed = 202604090UL;
        public string playerNationId = "Brazil";
        public int teamSize = 3;
        public string difficulty = "Easy";
        public string selectedSkillId = "Screamer";
        public int matchDurationSeconds = 300;
        public int currentRound = 1;
        public bool isSeasonFinished;
        public List<string> lotTieBreakOrder = new List<string>();
        public List<LeagueFixture> fixtures = new List<LeagueFixture>();
        public List<TopScorerEntry> topScorers = new List<TopScorerEntry>();
    }
}
