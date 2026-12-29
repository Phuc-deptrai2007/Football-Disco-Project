using System;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    public enum MatchOutcome
    {
        BlueVictory = 0,
        Draw = 1,
        RedVictory = 2
    }

    /// <summary>
    /// [Luật Trận Đấu Thuần Core - Tách 100% khỏi Presentation]
    /// Đảm bảo mọi luật phân định Thắng / Hòa / Thua, Bàn Thắng Vàng (SuddenDeath) và Giao bóng lại theo SpawnPosition
    /// đều nằm trong Core để kiểm thử tự động Headless 100%.
    /// </summary>
    public static class MatchRulesEngine
    {
        public static MatchOutcome EvaluateOutcome(int blueScore, int redScore)
        {
            if (blueScore < 0 || redScore < 0)
                throw new OutOfDomainParameterException("score", Math.Min(blueScore, redScore), ">= 0");

            if (blueScore > redScore) return MatchOutcome.BlueVictory;
            if (blueScore < redScore) return MatchOutcome.RedVictory;
            return MatchOutcome.Draw;
        }

        public static bool ShouldEndOnFirstGoal(GameMode mode)
            => mode == GameMode.SuddenDeath;

        public static HighScoreEntry CreateMatchRecord(
            string formattedDate,
            GameMode mode,
            string arenaId,
            int blueScore,
            int redScore)
        {
            MatchOutcome outcome = EvaluateOutcome(blueScore, redScore);
            return new HighScoreEntry
            {
                date = string.IsNullOrWhiteSpace(formattedDate) ? "00/00 00:00" : formattedDate,
                mode = mode.ToString(),
                arena = string.IsNullOrWhiteSpace(arenaId) ? "Classic" : arenaId,
                blueScore = blueScore,
                redScore = redScore,
                isVictory = outcome == MatchOutcome.BlueVictory,
                isDraw = outcome == MatchOutcome.Draw
            };
        }

        /// <summary>
        /// Đưa bóng và toàn bộ cầu thủ về đúng SpawnPosition đã khởi tạo của sơ đồ hiện tại (1v1, 2v2 hoặc 3v3).
        /// Khắc phục triệt để lỗi vị trí giao bóng bị lệch ở sơ đồ 2v2.
        /// </summary>
        public static void ResetEntitiesToKickoff(MatchSimulationRunner runner, Vector2D ballStartPos = default)
        {
            if (runner == null) throw new ArgumentNullException(nameof(runner));

            runner.Ball.Position = ballStartPos;
            runner.Ball.Velocity = Vector2D.Zero;
            runner.Ball.Spin = 0f;

            for (int i = 0; i < runner.AllDiscs.Count; i++)
            {
                runner.AllDiscs[i].ResetToKickoff();
            }

            runner.RefreshDynamicRolesAndShadowBall();
        }
    }
}
