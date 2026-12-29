using System;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    public class MatchEventBus : IMatchEventBus
    {
        public event Action<Team, int, int> OnGoalScored;
        public event Action<int, int> OnScoreRestored;
        public event Action<MatchState> OnStateChanged;
        public event Action OnMatchReset;
        public event Action<SimulationTelemetryStep> OnTelemetryRecorded;
        public event Action<string, Vector2D> OnCollisionOccurred;
        public event Action<PlayerDisc, string> OnSkillActivated;
        public event Action<PlayerDisc, string> OnEmojiSent;
        public event Action OnGoldenGoalStarted;

        public void PublishGoalScored(Team scoringTeam, int blueScore, int redScore)
            => OnGoalScored?.Invoke(scoringTeam, blueScore, redScore);

        public void PublishScoreRestored(int blueScore, int redScore)
            => OnScoreRestored?.Invoke(blueScore, redScore);

        public void PublishStateChanged(MatchState newState)
            => OnStateChanged?.Invoke(newState);

        public void PublishMatchReset()
            => OnMatchReset?.Invoke();

        public void PublishTelemetry(SimulationTelemetryStep step)
        {
            if (step != null) OnTelemetryRecorded?.Invoke(step);
        }

        public void PublishCollision(string collisionType, Vector2D worldPos)
            => OnCollisionOccurred?.Invoke(collisionType, worldPos);

        public void PublishSkillActivated(PlayerDisc owner, string skillName)
        {
            if (owner != null) OnSkillActivated?.Invoke(owner, skillName ?? string.Empty);
        }

        public void PublishEmojiSent(PlayerDisc sender, string emoteText)
        {
            if (sender != null && !string.IsNullOrWhiteSpace(emoteText))
                OnEmojiSent?.Invoke(sender, emoteText);
        }

        public void PublishGoldenGoalStarted() => OnGoldenGoalStarted?.Invoke();
    }
}
