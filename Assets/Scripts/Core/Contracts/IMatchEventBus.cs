using System;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [ISP - Giao diện phát sự kiện] Dành riêng cho các lớp phát thông điệp trong tầng Core.
    /// </summary>
    public interface IMatchEventPublisher
    {
        void PublishGoalScored(Team scoringTeam, int blueScore, int redScore);
        void PublishScoreRestored(int blueScore, int redScore);
        void PublishStateChanged(MatchState newState);
        void PublishMatchReset();
        void PublishTelemetry(SimulationTelemetryStep step);
        void PublishCollision(string collisionType, Vector2D worldPos);
        void PublishSkillActivated(PlayerDisc owner, string skillName);
        void PublishEmojiSent(PlayerDisc sender, string emoteText);
        void PublishGoldenGoalStarted();
    }

    /// <summary>
    /// [ISP - Giao diện đăng ký lắng nghe] Dành riêng cho HUD / Audio / VFX ở tầng Presentation.
    /// </summary>
    public interface IMatchEventSubscriber
    {
        event Action<Team, int, int> OnGoalScored;
        event Action<int, int> OnScoreRestored;
        event Action<MatchState> OnStateChanged;
        event Action OnMatchReset;
        event Action<SimulationTelemetryStep> OnTelemetryRecorded;
        event Action<string, Vector2D> OnCollisionOccurred;
        event Action<PlayerDisc, string> OnSkillActivated;
        event Action<PlayerDisc, string> OnEmojiSent;
        event Action OnGoldenGoalStarted;
    }

    /// <summary>
    /// Hợp đồng tổng hợp cầu nối Observer giữa Core (TV1 & TV2) và Presentation.
    /// </summary>
    public interface IMatchEventBus : IMatchEventPublisher, IMatchEventSubscriber
    {
    }
}
