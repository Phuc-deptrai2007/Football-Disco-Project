using System;

namespace DiscoFootball.Core.Domain
{
    /// <summary>
    /// [Phân vai Chiến thuật Động 3v3] Tự động luân chuyển theo vị trí bóng mỗi bước thời gian (không có thủ môn chết 1 chỗ):
    /// - None: Cầu thủ đang do người chơi trực tiếp điều khiển (#7).
    /// - Chaser: Con gần bóng nhất lao vào tranh bóng (hiện chữ "Mine!" trên đầu, tốc độ ~82% người chơi).
    /// - Support: Con gần bóng thứ hai chạy chỗ cánh trống đón bóng bật ra (tốc độ ~62% người chơi).
    /// - Sweeper: Con xa bóng nhất lùi về đứng trên đường nối Bóng - Khung thành nhà để chặn góc sút (tốc độ ~58% người chơi).
    /// </summary>
    public enum DynamicTacticalRole
    {
        None = 0,
        Chaser = 1,
        Support = 2,
        Sweeper = 3
    }

    /// <summary>
    /// [Value Object bất biến] Ràng buộc hình học mặt sân thi đấu (đơn vị SI: mét).
    /// </summary>
    public sealed class ArenaBounds
    {
        public float HalfWidth { get; }
        public float HalfHeight { get; }
        public float GoalHalfWidth { get; }
        public float GoalDepth { get; }

        public ArenaBounds(float halfWidth = 8.0f, float halfHeight = 4.6f, float goalHalfWidth = 1.2f, float goalDepth = 0.7f)
        {
            if (float.IsNaN(halfWidth) || halfWidth <= 1.0f)
                throw new OutOfDomainParameterException(nameof(halfWidth), halfWidth, "> 1.0 m");
            if (float.IsNaN(halfHeight) || halfHeight <= 1.0f)
                throw new OutOfDomainParameterException(nameof(halfHeight), halfHeight, "> 1.0 m");
            if (float.IsNaN(goalHalfWidth) || goalHalfWidth <= 0.2f || goalHalfWidth >= halfHeight)
                throw new OutOfDomainParameterException(nameof(goalHalfWidth), goalHalfWidth, $"(0.2, {halfHeight:F2}) m");
            if (float.IsNaN(goalDepth) || goalDepth <= 0.1f)
                throw new OutOfDomainParameterException(nameof(goalDepth), goalDepth, "> 0.1 m");

            HalfWidth = halfWidth;
            HalfHeight = halfHeight;
            GoalHalfWidth = goalHalfWidth;
            GoalDepth = goalDepth;
        }

        public bool ContainsPoint(Vector2D p)
            => MathF.Abs(p.X) <= HalfWidth && MathF.Abs(p.Y) <= HalfHeight;

        public Vector2D ClampDiscPosition(Vector2D pos, float radius)
        {
            float maxX = MathF.Max(0.1f, HalfWidth - radius);
            float maxY = MathF.Max(0.1f, HalfHeight - radius);
            return new Vector2D(
                Math.Clamp(pos.X, -maxX, maxX),
                Math.Clamp(pos.Y, -maxY, maxY));
        }
    }

    /// <summary>
    /// [Value Object bất biến] Thông số vật lý bề mặt sân & khí động lực học Magnus.
    /// </summary>
    public sealed class PhysicsMaterialSpec
    {
        public string ArenaId { get; }
        public float SurfaceFriction { get; }
        public float WallRestitution { get; }
        public float DiscBallRestitution { get; }
        public float MagnusCoefficient { get; }
        public float SpinDecayRate { get; }

        public PhysicsMaterialSpec(
            string arenaId,
            float surfaceFriction = 0.85f,
            float wallRestitution = 0.80f,
            float discBallRestitution = 0.88f,
            float magnusCoefficient = 0.35f,
            float spinDecayRate = 1.2f)
        {
            if (float.IsNaN(surfaceFriction) || float.IsInfinity(surfaceFriction) || surfaceFriction < 0f)
                throw new OutOfDomainParameterException(nameof(surfaceFriction), surfaceFriction, ">= 0");
            if (float.IsNaN(wallRestitution) || wallRestitution < 0f || wallRestitution > 1.3f)
                throw new OutOfDomainParameterException(nameof(wallRestitution), wallRestitution, "[0, 1.3]");
            if (float.IsNaN(discBallRestitution) || discBallRestitution < 0f || discBallRestitution > 1.3f)
                throw new OutOfDomainParameterException(nameof(discBallRestitution), discBallRestitution, "[0, 1.3]");
            if (float.IsNaN(magnusCoefficient) || float.IsInfinity(magnusCoefficient))
                throw new NumericalInstabilityException("MagnusCoefficient nhận NaN/Infinity.");

            ArenaId = string.IsNullOrWhiteSpace(arenaId) ? "Classic" : arenaId;
            SurfaceFriction = surfaceFriction;
            WallRestitution = wallRestitution;
            DiscBallRestitution = discBallRestitution;
            MagnusCoefficient = magnusCoefficient;
            SpinDecayRate = MathF.Max(0f, spinDecayRate);
        }

        public float ComputeLinearDecayRate(float zoneMultiplier = 1f)
            => MathF.Max(0f, SurfaceFriction * MathF.Max(0.05f, zoneMultiplier));
    }

    /// <summary>
    /// [Domain Entity] Khung thành tĩnh hoặc dao động điều hòa y(t) = A * sin(omega * t) trên sân Street/NarrowTurbo.
    /// </summary>
    public sealed class GoalFrame
    {
        public Team DefendingTeam { get; }
        public float GoalLineX { get; }
        public float HalfWidth { get; }
        public bool IsMoving { get; }
        public float Amplitude { get; }
        public float AngularFrequency { get; }
        public float CenterY { get; private set; }
        public float PostRadius => 0.16f;
        public float ElapsedTime => _elapsedTime;

        private float _elapsedTime;

        public GoalFrame(Team defendingTeam, float goalLineX, float halfWidth, bool isMoving = false, float amplitude = 1.1f, float angularFrequency = 1.6f)
        {
            if (halfWidth <= 0.2f)
                throw new OutOfDomainParameterException(nameof(halfWidth), halfWidth, "> 0.2 m");

            DefendingTeam = defendingTeam;
            GoalLineX = goalLineX;
            HalfWidth = halfWidth;
            IsMoving = isMoving;
            Amplitude = MathF.Max(0f, amplitude);
            AngularFrequency = MathF.Max(0f, angularFrequency);
            CenterY = 0f;
        }

        public Vector2D Center => new Vector2D(GoalLineX, CenterY);
        public Vector2D TopPost => new Vector2D(GoalLineX, CenterY + HalfWidth);
        public Vector2D BottomPost => new Vector2D(GoalLineX, CenterY - HalfWidth);

        public void StepMotion(float deltaTime)
        {
            if (deltaTime < 0f || float.IsNaN(deltaTime))
                throw new InvalidStepSizeException(deltaTime);
            if (!IsMoving) return;

            _elapsedTime += deltaTime;
            CenterY = Amplitude * MathF.Sin(AngularFrequency * _elapsedTime);
        }

        public void ResetMotion()
        {
            _elapsedTime = 0f;
            CenterY = 0f;
        }

        public void RestoreMotion(float elapsedTime)
        {
            if (float.IsNaN(elapsedTime) || float.IsInfinity(elapsedTime) || elapsedTime < 0f)
                throw new OutOfDomainParameterException(nameof(elapsedTime), elapsedTime, ">= 0 s");
            _elapsedTime = elapsedTime;
            CenterY = IsMoving ? Amplitude * MathF.Sin(AngularFrequency * _elapsedTime) : 0f;
        }

        public bool IsGoalScored(BallEntity ball)
        {
            bool withinMouth = MathF.Abs(ball.Position.Y - CenterY) <= MathF.Max(0.1f, HalfWidth - ball.Radius * 0.35f);
            if (!withinMouth) return false;

            return DefendingTeam == Team.Blue
                ? ball.Position.X - ball.Radius <= GoalLineX - 0.15f
                : ball.Position.X + ball.Radius >= GoalLineX + 0.15f;
        }
    }

    /// <summary>
    /// [Value Object bất biến] Bản ghi số liệu khoa học tức thời mỗi bước mô phỏng (chặn tuyệt đối NaN/Infinity).
    /// </summary>
    public sealed class SimulationTelemetryStep
    {
        public int StepIndex { get; }
        public float TimeSeconds { get; }
        public float TotalKineticEnergyJ { get; }
        public float TotalMomentumNs { get; }
        public float BallSpeedMps { get; }
        public float BallSpinRadPerSec { get; }
        public float TrajectoryErrorM { get; }
        public string ActiveSolver { get; }
        public string ActivePlanner { get; }

        public SimulationTelemetryStep(
            int stepIndex,
            float timeSeconds,
            float totalKineticEnergyJ,
            float totalMomentumNs,
            float ballSpeedMps,
            float ballSpinRadPerSec,
            float trajectoryErrorM,
            string activeSolver,
            string activePlanner)
        {
            ValidateFinite(timeSeconds, nameof(timeSeconds));
            ValidateFinite(totalKineticEnergyJ, nameof(totalKineticEnergyJ));
            ValidateFinite(totalMomentumNs, nameof(totalMomentumNs));
            ValidateFinite(ballSpeedMps, nameof(ballSpeedMps));
            ValidateFinite(ballSpinRadPerSec, nameof(ballSpinRadPerSec));
            ValidateFinite(trajectoryErrorM, nameof(trajectoryErrorM));

            StepIndex = Math.Max(0, stepIndex);
            TimeSeconds = timeSeconds;
            TotalKineticEnergyJ = totalKineticEnergyJ;
            TotalMomentumNs = totalMomentumNs;
            BallSpeedMps = ballSpeedMps;
            BallSpinRadPerSec = ballSpinRadPerSec;
            TrajectoryErrorM = trajectoryErrorM;
            ActiveSolver = activeSolver ?? "RK4";
            ActivePlanner = activePlanner ?? "PotentialField";
        }

        private static void ValidateFinite(float v, string name)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                throw new NumericalInstabilityException($"Telemetry '{name}' chứa NaN/Infinity ({v}).");
        }
    }

    /// <summary>
    /// [Value Object bất biến] Kết quả thực nghiệm Benchmark quét theo cỡ bài toán N và phương pháp.
    /// </summary>
    public sealed class BenchmarkResultRow
    {
        public int BodyCountN { get; }
        public string SolverName { get; }
        public string PlannerName { get; }
        public int Steps { get; }
        public double ElapsedMs { get; }
        public float EnergyDriftPct { get; }
        public float TrajectoryRmsErrorM { get; }
        public float ConvergenceOrderP { get; }

        public BenchmarkResultRow(
            int bodyCountN,
            string solverName,
            string plannerName,
            int steps,
            double elapsedMs,
            float energyDriftPct,
            float trajectoryRmsErrorM,
            float convergenceOrderP)
        {
            if (double.IsNaN(elapsedMs) || double.IsInfinity(elapsedMs) ||
                float.IsNaN(energyDriftPct) || float.IsInfinity(energyDriftPct) ||
                float.IsNaN(trajectoryRmsErrorM) || float.IsInfinity(trajectoryRmsErrorM))
            {
                throw new NumericalInstabilityException("BenchmarkResultRow phát hiện giá trị NaN/Infinity.");
            }

            BodyCountN = Math.Max(1, bodyCountN);
            SolverName = solverName ?? "Unknown";
            PlannerName = plannerName ?? "Unknown";
            Steps = Math.Max(1, steps);
            ElapsedMs = Math.Max(0.0, elapsedMs);
            EnergyDriftPct = energyDriftPct;
            TrajectoryRmsErrorM = trajectoryRmsErrorM;
            ConvergenceOrderP = float.IsNaN(convergenceOrderP) ? 0f : convergenceOrderP;
        }
    }

    /// <summary>
    /// [Value Object bất biến] Hợp đồng kết quả hoạch định từ phân hệ chiến thuật TV2 sang phân hệ vật lý TV1.
    /// </summary>
    public readonly struct TacticalPlan
    {
        public readonly Vector2D TargetPosition;
        public readonly Vector2D DesiredVelocity;
        public readonly Vector2D KickDirection;
        public readonly bool ShouldKick;
        public readonly bool ShouldUseSkill;
        public readonly int IterationsUsed;
        public readonly float ResidualError;

        public TacticalPlan(
            Vector2D targetPosition,
            Vector2D desiredVelocity,
            Vector2D kickDirection,
            bool shouldKick,
            bool shouldUseSkill,
            int iterationsUsed = 1,
            float residualError = 0f)
        {
            TargetPosition = targetPosition;
            DesiredVelocity = desiredVelocity;
            KickDirection = kickDirection;
            ShouldKick = shouldKick;
            ShouldUseSkill = shouldUseSkill;
            IterationsUsed = iterationsUsed;
            ResidualError = residualError;
        }
    }
}
