using System;
using System.Collections.Generic;
using System.Linq;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Core.Patterns
{
    public enum GameMode { Campaign, SuddenDeath, SkillChallenge, LocalPvP }
    public enum ControlScheme { Hybrid, DragFlick, WasdRealTime }

    public class MatchSetupBundle
    {
        public GameMode Mode;
        public AIDifficulty Difficulty = AIDifficulty.Easy;
        public bool EnableGoldenGoalOvertime;
        public float MatchDurationSeconds = 180f;
        public ArenaConfig Arena;
        public MatchTuningConfig Tuning = new MatchTuningConfig();
        public ArenaBounds Bounds;
        public PhysicsMaterialSpec Material;
        public GoalFrame LeftGoal;
        public GoalFrame RightGoal;
        public List<ObstacleEntity> Obstacles = new List<ObstacleEntity>();
        public List<(PlayerDisc Disc, IAIBehavior AI)> BlueTeam = new List<(PlayerDisc, IAIBehavior)>();
        public List<(PlayerDisc Disc, IAIBehavior AI)> EnemyTeam = new List<(PlayerDisc, IAIBehavior)>();
    }

    public class EntityFactory
    {
        private readonly ArenaDatabase _arenas;
        private readonly BalancingDatabase _balancing;

        public MatchTuningConfig Tuning => _balancing.tuning ?? new MatchTuningConfig();

        public EntityFactory(ArenaDatabase arenas, BalancingDatabase balancing)
        {
            _arenas = arenas ?? throw new ArgumentNullException(nameof(arenas));
            _balancing = balancing ?? throw new ArgumentNullException(nameof(balancing));
            if (_balancing.tuning == null) _balancing.tuning = new MatchTuningConfig();
        }

        public ISkillStrategy CreateSkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                throw new ConfigLoadException("balancing.json", "Skill ID must not be empty.");

            SkillConfig cfg = _balancing.skills?.FirstOrDefault(s => s.id == skillId);
            return skillId switch
            {
                "Screamer" => cfg != null ? new ScreamerSkill(cfg) : new ScreamerSkill(1.65f),
                "AccelerationBurst" => new AccelerationBurstSkill(cfg),
                "PhenomenalPass" => new PhenomenalPassSkill(cfg),
                "MagneticShield" => new MagneticShieldSkill(cfg),
                _ => throw new ConfigLoadException("balancing.json", $"Unknown Skill ID '{skillId}'.")
            };
        }

        public IAIBehavior CreateAI(string role)
        {
            if (string.IsNullOrWhiteSpace(role))
                throw new ConfigLoadException("balancing.json", "AI Role must not be empty.");

            AIRoleConfig cfg = _balancing.aiRoles?.FirstOrDefault(r => r.role == role);
            return role switch
            {
                "Goalkeeper" => new CoreGoalkeeperAI(cfg ?? new AIRoleConfig { role = "Goalkeeper", moveSpeed = Tuning.sweeperSpeed, aggression = 0.22f, kickPower = 8.4f }),
                "Interceptor" => new InterceptorAI(cfg ?? new AIRoleConfig { role = "Interceptor", moveSpeed = Tuning.chaserSpeed, aggression = 0.62f, kickPower = 8.6f }),
                "Playmaker" => new PlaymakerAI(cfg ?? new AIRoleConfig { role = "Playmaker", moveSpeed = Tuning.chaserSpeed, aggression = 0.68f, kickPower = 8.8f }),
                "Striker" => new StrikerAI(cfg ?? new AIRoleConfig { role = "Striker", moveSpeed = Tuning.chaserSpeed, aggression = 0.85f, kickPower = 9.2f }),
                _ => throw new ConfigLoadException("balancing.json", $"Unknown AI Role '{role}'.")
            };
        }

        public IPhysicsSolver CreatePhysicsSolver(string solverName)
        {
            if (string.IsNullOrWhiteSpace(solverName))
                throw new ConfigLoadException("config.json", "Physics Solver name must not be empty.");

            return solverName switch
            {
                "Euler" => new SemiImplicitEulerSolver(),
                "Verlet" => new VelocityVerletSolver(),
                "RK4" => new RungeKutta4Solver(),
                _ => throw new ConfigLoadException("config.json", $"Unknown Physics Solver '{solverName}'.")
            };
        }

        public ITacticalPlanner CreateTacticalPlanner(string plannerName)
        {
            if (string.IsNullOrWhiteSpace(plannerName))
                throw new ConfigLoadException("config.json", "Tactical Planner name must not be empty.");

            return plannerName switch
            {
                "NewtonIntercept" => new NewtonInterceptSolver(),
                "PotentialField" => new PotentialFieldPlanner(),
                _ => throw new ConfigLoadException("config.json", $"Unknown Tactical Planner '{plannerName}'.")
            };
        }

        public MatchSetupBundle CreateMatchSetup(
            GameMode mode,
            string arenaId,
            int teamSize = 3,
            string playerPrimarySkill = "Screamer",
            AIDifficulty difficulty = AIDifficulty.Easy,
            float matchDurationSeconds = 180f,
            bool enableGoldenGoalOvertime = false)
        {
            if (string.IsNullOrWhiteSpace(arenaId))
                throw new ConfigLoadException("arenas.json", "Arena ID must not be empty.");

            ArenaConfig arena = ResolveArenaConfig(arenaId);
            MatchTuningConfig tuning = Tuning;

            float goalHalf = Math.Clamp((arena.goalWidth > 0.4f ? arena.goalWidth : 2.4f) * 0.5f, 0.7f, 2.2f);
            var bounds = new ArenaBounds(tuning.arenaHalfWidth, tuning.arenaHalfHeight, goalHalf, tuning.goalDepth);
            var material = new PhysicsMaterialSpec(
                arena.id,
                surfaceFriction: Math.Max(0.05f, arena.friction),
                wallRestitution: Math.Clamp(arena.wallBounciness, 0.2f, 1.15f),
                discBallRestitution: tuning.discBallRestitution,
                magnusCoefficient: tuning.magnusCoefficient,
                spinDecayRate: tuning.spinDecayRate);

            var bundle = new MatchSetupBundle
            {
                Mode = mode,
                Difficulty = difficulty,
                EnableGoldenGoalOvertime = enableGoldenGoalOvertime,
                MatchDurationSeconds = Math.Max(10f, matchDurationSeconds),
                Arena = arena,
                Tuning = tuning,
                Bounds = bounds,
                Material = material,
                LeftGoal = new GoalFrame(Team.Blue, -bounds.HalfWidth, goalHalf, arena.hasMovingGoal, arena.goalAmplitude, arena.goalFrequency),
                RightGoal = new GoalFrame(Team.Red, bounds.HalfWidth, goalHalf, arena.hasMovingGoal, arena.goalAmplitude, arena.goalFrequency)
            };

            if (arena.obstacles != null)
            {
                foreach (var obs in arena.obstacles)
                {
                    bundle.Obstacles.Add(new ObstacleEntity(obs.type, new Vector2D(obs.x, obs.y), obs.radius, obs.power));
                }
            }

            int clampedTeamSize = Math.Clamp(teamSize, 1, 4);
            float botDifficultyMult = difficulty switch
            {
                AIDifficulty.Normal => 1.10f,
                AIDifficulty.Hard => 1.19f,
                _ => 1.00f
            };
            PopulateBlueFormation(bundle, mode, clampedTeamSize, playerPrimarySkill, botDifficultyMult);
            PopulateRedFormation(bundle, mode, clampedTeamSize, botDifficultyMult);

            return bundle;
        }

        private ArenaConfig ResolveArenaConfig(string arenaId)
        {
            if (_arenas.arenas != null && _arenas.arenas.Count > 0)
            {
                ArenaConfig found = _arenas.arenas.FirstOrDefault(a => a.id == arenaId);
                if (found == null)
                    throw new ConfigLoadException("arenas.json", $"Unknown Arena ID '{arenaId}'.");
                return found;
            }

            if (arenaId == "Classic")
            {
                return new ArenaConfig { id = "Classic", friction = 0.95f, wallBounciness = 0.72f, goalWidth = 2.4f };
            }

            throw new ConfigLoadException("arenas.json", $"Arena '{arenaId}' not found in empty ArenaDatabase.");
        }

        private void PopulateBlueFormation(MatchSetupBundle bundle, GameMode mode, int teamSize, string primarySkill, float botMult)
        {
            MatchTuningConfig t = bundle.Tuning;

            var lead = new PlayerDisc(CreateSkill(primarySkill), maxStamina: 100f, regenPerSec: 18f, team: Team.Blue)
            {
                DiscId = "Blue_7",
                JerseyNumber = 7,
                RoleTag = "Normal",
                BaseMoveSpeed = t.playerReferenceSpeed
            };
            lead.SetInitialSpawn(new Vector2D(-2.3f, 0f));
            bundle.BlueTeam.Add((lead, CreateAI("Striker")));

            if (mode == GameMode.SkillChallenge || teamSize == 1) return;

            var second = new PlayerDisc(CreateSkill("MagneticShield"), maxStamina: 100f, regenPerSec: 18f, team: Team.Blue)
            {
                DiscId = "Blue_10",
                JerseyNumber = 10,
                RoleTag = "Normal",
                BaseMoveSpeed = t.chaserSpeed * botMult
            };
            second.SetInitialSpawn(teamSize == 2 ? new Vector2D(-5.5f, 0f) : new Vector2D(-4.2f, 1.65f));
            bundle.BlueTeam.Add((second, CreateAI("Playmaker")));

            if (teamSize >= 3)
            {
                var third = new SpeedsterDisc(CreateSkill("AccelerationBurst"), Team.Blue)
                {
                    DiscId = "Blue_2",
                    JerseyNumber = 2,
                    RoleTag = "Normal",
                    BaseMoveSpeed = t.chaserSpeed * botMult
                };
                third.SetInitialSpawn(teamSize == 4 ? new Vector2D(-6.0f, 0.0f) : new Vector2D(-5.8f, -0.75f));
                bundle.BlueTeam.Add((third, CreateAI("Interceptor")));
            }

            if (teamSize >= 4)
            {
                var fourth = new PlayerDisc(CreateSkill("PhenomenalPass"), maxStamina: 100f, regenPerSec: 18f, team: Team.Blue)
                {
                    DiscId = "Blue_9",
                    JerseyNumber = 9,
                    RoleTag = "Normal",
                    BaseMoveSpeed = t.chaserSpeed * botMult
                };
                fourth.SetInitialSpawn(new Vector2D(-4.2f, -1.65f));
                bundle.BlueTeam.Add((fourth, CreateAI("Playmaker")));
            }
        }

        private void PopulateRedFormation(MatchSetupBundle bundle, GameMode mode, int teamSize, float botMult)
        {
            MatchTuningConfig t = bundle.Tuning;

            if (mode == GameMode.SkillChallenge)
            {
                var gkOnly = new PlayerDisc(CreateSkill("MagneticShield"), team: Team.Red)
                {
                    DiscId = "Red_1",
                    JerseyNumber = 1,
                    RoleTag = "Goalkeeper",
                    BaseMoveSpeed = t.sweeperSpeed * botMult
                };
                gkOnly.SetInitialSpawn(new Vector2D(6.4f, 0f));
                bundle.EnemyTeam.Add((gkOnly, CreateAI("Goalkeeper")));
                return;
            }

            PlayerDisc firstRed = mode == GameMode.Campaign
                ? new BossCaptainDisc(CreateSkill("Screamer"), Team.Red)
                : new SpeedsterDisc(CreateSkill("AccelerationBurst"), Team.Red);
            firstRed.DiscId = "Red_18";
            firstRed.JerseyNumber = 18;
            firstRed.RoleTag = "Normal";
            firstRed.BaseMoveSpeed = t.chaserSpeed * botMult;
            firstRed.SetInitialSpawn(new Vector2D(2.3f, mode == GameMode.SuddenDeath ? 0.5f : 0f));
            bundle.EnemyTeam.Add((firstRed, CreateAI("Striker")));

            if (teamSize >= 2)
            {
                var secondRed = new PlayerDisc(CreateSkill("MagneticShield"), team: Team.Red)
                {
                    DiscId = "Red_8",
                    JerseyNumber = 8,
                    RoleTag = "Normal",
                    BaseMoveSpeed = t.chaserSpeed * botMult
                };
                secondRed.SetInitialSpawn(teamSize == 2 ? new Vector2D(5.5f, 0f) : new Vector2D(4.2f, -1.65f));
                bundle.EnemyTeam.Add((secondRed, CreateAI("Playmaker")));
            }

            if (teamSize >= 3)
            {
                var thirdRed = new PlayerDisc(CreateSkill("PhenomenalPass"), team: Team.Red)
                {
                    DiscId = "Red_3",
                    JerseyNumber = 3,
                    RoleTag = "Normal",
                    BaseMoveSpeed = t.chaserSpeed * botMult
                };
                thirdRed.SetInitialSpawn(teamSize == 4 ? new Vector2D(6.0f, 0.0f) : new Vector2D(5.8f, 0.75f));
                bundle.EnemyTeam.Add((thirdRed, CreateAI("Interceptor")));
            }

            if (teamSize >= 4)
            {
                var fourthRed = new SpeedsterDisc(CreateSkill("AccelerationBurst"), Team.Red)
                {
                    DiscId = "Red_11",
                    JerseyNumber = 11,
                    RoleTag = "Normal",
                    BaseMoveSpeed = t.chaserSpeed * botMult
                };
                fourthRed.SetInitialSpawn(new Vector2D(4.2f, 1.65f));
                bundle.EnemyTeam.Add((fourthRed, CreateAI("Striker")));
            }
        }
    }
}
