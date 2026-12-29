using System;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Dịch vụ Sao lưu & Phục hồi Trạng thái Trận đấu trong Core]
    /// Đảm bảo Save -> Load khôi phục chính xác 100% vị trí, vận tốc khác 0, Stamina, Cooldown,
    /// pha dao động khung thành động, trạng thái nội bộ RNG và tỉ số mà không phụ thuộc UnityEngine.
    /// </summary>
    public static class MatchSnapshotService
    {
        public static SaveGameData CaptureSnapshot(
            MatchSimulationRunner runner,
            GameMode mode,
            string arenaId,
            ControlScheme controlScheme,
            int teamSize,
            string selectedSkillId,
            PlayerDisc primaryBlue = null,
            PlayerDisc primaryRed = null,
            float simAccumulator = 0f,
            string blueNationId = "Brazil",
            string redNationId = "France")
        {
            if (runner == null) throw new ArgumentNullException(nameof(runner));

            PlayerDisc b = primaryBlue;
            PlayerDisc r = primaryRed;
            for (int i = 0; i < runner.AllDiscs.Count; i++)
            {
                if (b == null && runner.AllDiscs[i].Team == Team.Blue) b = runner.AllDiscs[i];
                if (r == null && runner.AllDiscs[i].Team == Team.Red) r = runner.AllDiscs[i];
            }

            // đang ăn mừng / đã kết thúc thì bóng còn nằm trong gôn, load lại sẽ bị tính thêm bàn
            MatchState state = runner.StateMachine.CurrentState;
            bool ballDead = state == MatchState.GoalCelebration || state == MatchState.Ended;

            var data = new SaveGameData
            {
                formatVersion = 3,
                randomSeed = runner.Rng.Seed,
                rngInternalState = runner.Rng.State,
                bluePosX = b != null ? b.Position.X : 0f,
                bluePosY = b != null ? b.Position.Y : 0f,
                blueVelX = b != null ? b.Velocity.X : 0f,
                blueVelY = b != null ? b.Velocity.Y : 0f,
                redPosX = r != null ? r.Position.X : 0f,
                redPosY = r != null ? r.Position.Y : 0f,
                redVelX = r != null ? r.Velocity.X : 0f,
                redVelY = r != null ? r.Velocity.Y : 0f,
                ballPosX = ballDead ? 0f : runner.Ball.Position.X,
                ballPosY = ballDead ? 0f : runner.Ball.Position.Y,
                ballVelX = ballDead ? 0f : runner.Ball.Velocity.X,
                ballVelY = ballDead ? 0f : runner.Ball.Velocity.Y,
                ballSpin = runner.Ball.Spin,
                blueStamina = b != null ? b.Stamina : 100f,
                blueCooldownRemaining = b != null ? b.Cooldown.Remaining : 0f,
                selectedSkillId = string.IsNullOrWhiteSpace(selectedSkillId) ? "Screamer" : selectedSkillId,
                activeSolverName = runner.ActiveSolver.SolverName,
                blueScore = runner.StateMachine.BlueScore,
                redScore = runner.StateMachine.RedScore,
                timeRemaining = runner.StateMachine.TimeRemaining,
                savedMatchState = runner.StateMachine.CurrentState == MatchState.Paused ? "Paused" : "Playing",
                gameMode = mode.ToString(),
                arenaId = string.IsNullOrWhiteSpace(arenaId) ? "Classic" : arenaId,
                blueNationId = string.IsNullOrWhiteSpace(blueNationId) ? "Brazil" : blueNationId,
                redNationId = string.IsNullOrWhiteSpace(redNationId) ? "France" : redNationId,
                difficulty = runner.Difficulty.ToString(),
                enableGoldenGoalOvertime = runner.StateMachine.EnableGoldenGoalOvertime,
                controlScheme = controlScheme.ToString(),
                isLocalPvP = mode == GameMode.LocalPvP,
                teamSize = teamSize,
                activePlannerName = runner.ActivePlanner.PlannerName,
                aiState = runner.ActivePlanner.PlannerName,
                leftGoalElapsedTime = runner.LeftGoal != null ? runner.LeftGoal.ElapsedTime : 0f,
                rightGoalElapsedTime = runner.RightGoal != null ? runner.RightGoal.ElapsedTime : 0f,
                stepCounter = runner.StepCount,
                elapsedSimTime = runner.ElapsedTime,
                simAccumulator = simAccumulator
            };

            for (int i = 0; i < runner.AllDiscs.Count; i++)
            {
                PlayerDisc d = runner.AllDiscs[i];
                data.allDiscs.Add(new DiscSnapshotData
                {
                    discId = d.DiscId,
                    roleTag = d.RoleTag,
                    jerseyNumber = d.JerseyNumber,
                    team = (int)d.Team,
                    dynamicRole = (int)d.AssignedDynamicRole,
                    posX = d.Position.X,
                    posY = d.Position.Y,
                    velX = d.Velocity.X,
                    velY = d.Velocity.Y,
                    stamina = d.Stamina,
                    cooldownRemaining = d.Cooldown.Remaining,
                    skillId = d.ActiveSkill != null ? d.ActiveSkill.Name : "Screamer"
                });
            }

            return data;
        }

        public static void RestoreSnapshotIntoRunner(
            MatchSimulationRunner runner,
            EntityFactory factory,
            SaveGameData data,
            bool resumePlayingOnLoad = true)
        {
            if (runner == null) throw new ArgumentNullException(nameof(runner));
            if (data == null) throw new SaveCorruptedException("SaveGameData is null.");

            if (data.formatVersion <= 0 || data.blueScore < 0 || data.redScore < 0 ||
                data.timeRemaining < 0f || float.IsNaN(data.timeRemaining) ||
                float.IsNaN(data.ballPosX) || float.IsNaN(data.ballPosY) ||
                float.IsNaN(data.ballVelX) || float.IsNaN(data.ballVelY))
            {
                throw new SaveCorruptedException("SaveGameData contains invalid or NaN fields.");
            }

            runner.Ball.Position = new Vector2D(data.ballPosX, data.ballPosY);
            runner.Ball.Velocity = new Vector2D(data.ballVelX, data.ballVelY);
            runner.Ball.Spin = data.ballSpin;

            if (data.allDiscs != null && data.allDiscs.Count == runner.AllDiscs.Count)
            {
                for (int i = 0; i < data.allDiscs.Count; i++)
                {
                    DiscSnapshotData snap = data.allDiscs[i];
                    PlayerDisc d = runner.AllDiscs[i];

                    if (factory != null && !string.IsNullOrWhiteSpace(snap.skillId) && d.ActiveSkill.Name != snap.skillId)
                    {
                        d.SetSkill(factory.CreateSkill(snap.skillId));
                    }

                    // QUAN TRỌNG (Fix Bug #3): Phải gọi RestoreState TRƯỚC để đặt lại Stamina/Cooldown,
                    // sau đó mới gán Position & Velocity để không bị ResetState() xóa vận tốc về 0!
                    d.RestoreState(snap.stamina, snap.cooldownRemaining);
                    d.Position = new Vector2D(snap.posX, snap.posY);
                    d.Velocity = new Vector2D(snap.velX, snap.velY);
                    if (snap.jerseyNumber > 0) d.JerseyNumber = snap.jerseyNumber;
                    if (Enum.IsDefined(typeof(DynamicTacticalRole), snap.dynamicRole))
                    {
                        d.AssignedDynamicRole = (DynamicTacticalRole)snap.dynamicRole;
                    }
                }
            }
            else if (runner.AllDiscs.Count > 0)
            {
                PlayerDisc firstBlue = null;
                PlayerDisc firstRed = null;
                for (int i = 0; i < runner.AllDiscs.Count; i++)
                {
                    if (firstBlue == null && runner.AllDiscs[i].Team == Team.Blue) firstBlue = runner.AllDiscs[i];
                    if (firstRed == null && runner.AllDiscs[i].Team == Team.Red) firstRed = runner.AllDiscs[i];
                }

                if (firstBlue != null)
                {
                    firstBlue.RestoreState(data.blueStamina, data.blueCooldownRemaining);
                    firstBlue.Position = new Vector2D(data.bluePosX, data.bluePosY);
                    firstBlue.Velocity = new Vector2D(data.blueVelX, data.blueVelY);
                }
                if (firstRed != null)
                {
                    firstRed.RestoreState(firstRed.MaxStamina, 0f);
                    firstRed.Position = new Vector2D(data.redPosX, data.redPosY);
                    firstRed.Velocity = new Vector2D(data.redVelX, data.redVelY);
                }
            }

            runner.LeftGoal?.RestoreMotion(data.leftGoalElapsedTime);
            runner.RightGoal?.RestoreMotion(data.rightGoalElapsedTime);
            runner.Rng.RestoreState(data.randomSeed, data.rngInternalState > 0UL ? data.rngInternalState : data.randomSeed);
            runner.SynchronizeRestoredClockAndShadowBall(data.stepCounter, data.elapsedSimTime);

            MatchState restoredState = (!resumePlayingOnLoad && data.savedMatchState == "Paused")
                ? MatchState.Paused
                : MatchState.Playing;
            runner.StateMachine.RestoreState(data.blueScore, data.redScore, data.timeRemaining, restoredState);
        }
    }
}