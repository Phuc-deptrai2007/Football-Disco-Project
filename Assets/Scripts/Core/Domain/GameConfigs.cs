using System;
using System.Collections.Generic;

namespace DiscoFootball.Core.Domain
{
    [Serializable]
    public class ObstacleConfig
    {
        public string type;
        public float x;
        public float y;
        public float radius;
        public float power;
    }

    [Serializable]
    public class ArenaConfig
    {
        public string id;
        public string displayName;
        public float friction;
        public float wallBounciness;
        public float goalWidth;
        public bool hasMovingGoal;
        public List<ObstacleConfig> obstacles = new List<ObstacleConfig>();
    }

    [Serializable]
    public class ArenaDatabase
    {
        public List<ArenaConfig> arenas = new List<ArenaConfig>();
    }

    [Serializable]
    public class SkillConfig
    {
        public string id;
        public float staminaCost;
        public float cooldown;
        public float powerMultiplier;
        public float buffDuration;
        public float speedMultiplier;
        public float shieldBonus;
    }

    [Serializable]
    public class AIRoleConfig
    {
        public string role;
        public float moveSpeed;
        public float reactionTime;
        public float aggression;
        public float kickPower;
    }

    [Serializable]
    public class BalancingDatabase
    {
        public List<SkillConfig> skills = new List<SkillConfig>();
        public List<AIRoleConfig> aiRoles = new List<AIRoleConfig>();
    }

    /// <summary>
    /// [Config Schema chung TV1 <-> TV2] Đọc từ StreamingAssets/Data/config.json (không hard-code).
    /// </summary>
    [Serializable]
    public class AppConfigData
    {
        public ulong defaultSeed = 202604090UL;
        public float fixedTimeStep = 0.0166667f;
        public float matchDurationSeconds = 180f;
        public string defaultArena = "Classic";
        public string defaultMode = "Campaign";
        public string defaultControlScheme = "Hybrid"; // DragFlick | WasdRealTime | Hybrid
        public string defaultSolver = "RK4";           // Euler | Verlet | RK4
        public string defaultPlanner = "PotentialField"; // NewtonIntercept | PotentialField
        public int teamSize = 3;                       // 1v1, 2v2, 3v3 (mặc định 3v3 phân vai động)
        public string dataFolder = "Data";
        public string presetsFolder = "Presets";
        public string exportFolder = "Exports";
        public int[] benchmarkSizesN = new int[] { 4, 16, 64, 256 };
    }

    /// <summary>
    /// [Preset Kịch bản thực nghiệm] Nạp 1-click phủ cả 2 phân hệ TV1 & TV2 kèm Ground Truth.
    /// </summary>
    [Serializable]
    public class SimulationPreset
    {
        public string presetId;
        public string title;
        public string category; // GroundTruth | TypicalMatch | LargeScaleStress | BoundaryEdgeCase
        public string description;
        public ulong seed = 202604090UL;
        public string arenaId = "Classic";
        public string gameMode = "Campaign";
        public string solverName = "RK4";
        public string plannerName = "PotentialField";
        public float stepSizeH = 0.01f;
        public int teamSize = 2;
        public int extraDummyDiscs = 0;

        // Trạng thái đầu (Initial Conditions - IC)
        public float ballStartX = 0f;
        public float ballStartY = 0f;
        public float ballVelX = 12f;
        public float ballVelY = 0f;
        public float ballSpin = 4.0f;

        // Ground Truth đối chứng giải tích / chuẩn
        public string groundTruthSource = "Analytical ODE Solution";
        public float expectedBallXAt1Sec = 0f;
        public float expectedBallYAt1Sec = 0f;
        public float expectedSpeedAt1Sec = 0f;
        public float toleranceEpsilon = 0.05f;
    }
}
