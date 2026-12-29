using System;
using System.Collections.Generic;

namespace DiscoFootball.Core.Domain
{
    [Serializable]
    public class DiscSnapshotData
    {
        public string discId;
        public string roleTag;
        public int jerseyNumber;
        public int team;
        public int dynamicRole;
        public float posX, posY;
        public float velX, velY;
        public float stamina;
        public float cooldownRemaining;
        public string skillId;
    }

    [Serializable]
    public class SaveGameData
    {
        public int formatVersion = 3;
        public ulong randomSeed = 202604090UL;
        public ulong rngInternalState = 202604090UL;

        // Trạng thái TV1 (Vật lý đĩa chính, bóng, Stamina, Cooldown, Bộ giải)
        public float bluePosX, bluePosY, blueVelX, blueVelY;
        public float redPosX, redPosY, redVelX, redVelY;
        public float ballPosX, ballPosY, ballVelX, ballVelY;
        public float ballSpin;
        public float blueStamina;
        public float blueCooldownRemaining;
        public string selectedSkillId = "Screamer";
        public string activeSolverName = "RK4";

        // Trạng thái TV2 (Tỉ số, thời gian, chế độ, sân đấu, điều khiển, khung thành động, đội hình nhiều đĩa & AI)
        public int blueScore;
        public int redScore;
        public float timeRemaining;
        public string savedMatchState = "Playing";
        public string gameMode = "Campaign";
        public string arenaId = "Classic";
        public string blueNationId = "Brazil";
        public string redNationId = "France";
        public string difficulty = "Easy";
        public bool enableGoldenGoalOvertime = false;
        public string controlScheme = "Hybrid";
        public bool isLocalPvP = false;
        public int teamSize = 3;
        public string activePlannerName = "PotentialField";
        public string aiState = "DynamicRoleAssignment";
        public float leftGoalElapsedTime;
        public float rightGoalElapsedTime;
        public int stepCounter;
        public float elapsedSimTime;
        public float simAccumulator;
        public List<DiscSnapshotData> allDiscs = new List<DiscSnapshotData>();
    }

    [Serializable]
    public class HighScoreEntry
    {
        public string date;
        public string mode;
        public string arena;
        public int blueScore;
        public int redScore;
        public bool isVictory;
        public bool isDraw;
    }

    [Serializable]
    public class HighScoreDatabase
    {
        public int totalMatches;
        public int totalWins;
        public int totalDraws;
        public int totalGoalsScored;
        public List<HighScoreEntry> records = new List<HighScoreEntry>();
    }

    [Serializable]
    public class AudioConfigData
    {
        public float bgmVolume = 0.6f;
        public float sfxVolume = 0.8f;
        public bool isMuted = false;
        public bool wideCamera = false;
    }
}
