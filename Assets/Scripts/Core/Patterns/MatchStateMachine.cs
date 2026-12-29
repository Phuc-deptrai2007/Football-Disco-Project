using System;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    public class MatchStateMachine
    {
        private readonly IMatchEventPublisher _eventBus;
        private float _matchDurationSeconds;

        public MatchState CurrentState { get; private set; }
        public int BlueScore { get; private set; }
        public int RedScore { get; private set; }
        public float TimeRemaining { get; private set; }
        public bool EnableGoldenGoalOvertime { get; set; }
        public bool IsGoldenGoalOvertime { get; private set; }

        public MatchStateMachine(IMatchEventPublisher eventBus, float matchDurationSeconds = 180f)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            if (float.IsNaN(matchDurationSeconds) || float.IsInfinity(matchDurationSeconds) || matchDurationSeconds <= 0f)
                throw new OutOfDomainParameterException(nameof(matchDurationSeconds), matchDurationSeconds, "> 0 s");

            _matchDurationSeconds = Math.Max(10f, matchDurationSeconds);
            ResetMatch();
        }

        public void SetMatchDuration(float matchDurationSeconds)
        {
            if (float.IsNaN(matchDurationSeconds) || float.IsInfinity(matchDurationSeconds) || matchDurationSeconds <= 0f)
                throw new OutOfDomainParameterException(nameof(matchDurationSeconds), matchDurationSeconds, "> 0 s");
            _matchDurationSeconds = Math.Max(10f, matchDurationSeconds);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                throw new InvalidStepSizeException(deltaTime);
            if (CurrentState != MatchState.Playing || deltaTime == 0f) return;
            if (IsGoldenGoalOvertime) return; // Hiệp phụ Bàn Thắng Vàng chờ bàn thắng kế tiếp

            TimeRemaining = Math.Max(0f, TimeRemaining - deltaTime);
            if (TimeRemaining <= 0f)
            {
                if (EnableGoldenGoalOvertime && BlueScore == RedScore)
                {
                    IsGoldenGoalOvertime = true;
                    _eventBus.PublishGoldenGoalStarted();
                }
                else
                {
                    TransitionTo(MatchState.Ended);
                }
            }
        }

        /// <summary>
        /// Trừ thời gian khi chạy từng bước đơn (Step-by-step) trong lúc Pause mà không phát sự kiện bàn thắng/trạng thái giả.
        /// </summary>
        public void ConsumeTimeWhilePaused(float deltaTime)
        {
            if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                throw new InvalidStepSizeException(deltaTime);
            if (CurrentState != MatchState.Paused || deltaTime == 0f) return;

            TimeRemaining = Math.Max(0f, TimeRemaining - deltaTime);
            if (TimeRemaining <= 0f)
            {
                TransitionTo(MatchState.Ended);
            }
        }

        public void RegisterGoal(Team scoringTeam)
        {
            if (CurrentState == MatchState.GoalCelebration) return;
            if (CurrentState != MatchState.Playing)
                throw new InvalidMatchStateException($"Không thể ghi nhận bàn thắng khi trạng thái là {CurrentState}.");

            if (scoringTeam == Team.Blue) BlueScore++;
            else RedScore++;

            TransitionTo(MatchState.GoalCelebration);
            _eventBus.PublishGoalScored(scoringTeam, BlueScore, RedScore);
        }

        public void ResumeAfterGoal()
        {
            if (CurrentState != MatchState.GoalCelebration)
                throw new InvalidMatchStateException($"Không thể ResumeAfterGoal khi đang ở trạng thái {CurrentState}.");
            TransitionTo(MatchState.Playing);
        }

        public void TogglePause()
        {
            if (CurrentState == MatchState.Playing)
            {
                TransitionTo(MatchState.Paused);
                return;
            }
            if (CurrentState == MatchState.Paused)
            {
                TransitionTo(MatchState.Playing);
                return;
            }
            throw new InvalidMatchStateException($"Không thể TogglePause từ trạng thái {CurrentState}.");
        }

        public void SetPaused(bool paused)
        {
            if (CurrentState == MatchState.Ended)
            {
                if (paused)
                    throw new InvalidMatchStateException("Trận đấu đã kết thúc (Ended), Guard chặn chuyển sang Paused.");
                return;
            }
            if (paused && CurrentState == MatchState.Playing) TransitionTo(MatchState.Paused);
            else if (!paused && CurrentState == MatchState.Paused) TransitionTo(MatchState.Playing);
        }

        public void ForceEndMatch()
        {
            if (CurrentState == MatchState.Ended) return;
            TransitionTo(MatchState.Ended);
        }

        public void ResetMatch()
        {
            BlueScore = 0;
            RedScore = 0;
            TimeRemaining = _matchDurationSeconds;
            IsGoldenGoalOvertime = false;
            CurrentState = MatchState.Playing;
            _eventBus.PublishMatchReset();
            _eventBus.PublishStateChanged(CurrentState);
        }

        /// <summary>
        /// Kiểm tra bảng chuyển trạng thái hợp lệ (State Transition Table Guard) — đóng gói private nghiêm ngặt.
        /// </summary>
        private void TransitionTo(MatchState next)
        {
            if (CurrentState == next) return;

            if (!IsValidTransition(CurrentState, next))
            {
                throw new InvalidMatchStateException($"Chuyển trạng thái bị cấm bởi Guard: {CurrentState} -> {next}.");
            }

            CurrentState = next;
            _eventBus.PublishStateChanged(CurrentState);
        }

        private static bool IsValidTransition(MatchState from, MatchState to) => (from, to) switch
        {
            (MatchState.Playing, MatchState.Paused) => true,
            (MatchState.Playing, MatchState.GoalCelebration) => true,
            (MatchState.Playing, MatchState.Ended) => true,
            (MatchState.Paused, MatchState.Playing) => true,
            (MatchState.Paused, MatchState.Ended) => true,
            (MatchState.GoalCelebration, MatchState.Playing) => true,
            (MatchState.GoalCelebration, MatchState.Ended) => true,
            _ => false
        };

        public void RestoreState(int blueScore, int redScore, float timeRemaining, MatchState state, bool isGoldenGoalOvertime = false)
        {
            if (blueScore < 0 || redScore < 0 || timeRemaining < 0f || float.IsNaN(timeRemaining) || float.IsInfinity(timeRemaining))
                throw new InvalidMatchStateException($"Invalid restored values: {blueScore}-{redScore}, time={timeRemaining}");

            BlueScore = blueScore;
            RedScore = redScore;
            TimeRemaining = timeRemaining;
            IsGoldenGoalOvertime = isGoldenGoalOvertime;
            CurrentState = state;
            _eventBus.PublishStateChanged(CurrentState);
            _eventBus.PublishScoreRestored(BlueScore, RedScore);
        }
    }
}
