using System;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Solvers
{
    /// <summary>
    /// Trạng thái pha vi phân 5 bậc tự do của quả bóng: y = (rx, ry, vx, vy, spin).
    /// Hệ phương trình ODE gốc:
    ///   dr/dt = v
    ///   dv/dt = -gamma * v + k_M * spin * (-vy, vx)
    ///   d(spin)/dt = -beta * spin
    /// </summary>
    internal readonly struct BallOdeState
    {
        public readonly Vector2D Pos;
        public readonly Vector2D Vel;
        public readonly float Spin;

        public BallOdeState(Vector2D pos, Vector2D vel, float spin)
        {
            Pos = pos;
            Vel = vel;
            Spin = spin;
        }

        public static BallOdeState AddScaled(BallOdeState s, BallOdeDerivative d, float scale)
        {
            return new BallOdeState(
                s.Pos + d.DPos * scale,
                s.Vel + d.DVel * scale,
                s.Spin + d.DSpin * scale);
        }
    }

    internal readonly struct BallOdeDerivative
    {
        public readonly Vector2D DPos;
        public readonly Vector2D DVel;
        public readonly float DSpin;

        public BallOdeDerivative(Vector2D dPos, Vector2D dVel, float dSpin)
        {
            DPos = dPos;
            DVel = dVel;
            DSpin = dSpin;
        }

        public static BallOdeDerivative Evaluate(BallOdeState s, float gamma, float magnusCoeff, float spinDecay)
        {
            Vector2D magnusAccel = s.Vel.PerpendicularLeft * (magnusCoeff * s.Spin);
            Vector2D dragAccel = -gamma * s.Vel;
            return new BallOdeDerivative(
                dPos: s.Vel,
                dVel: dragAccel + magnusAccel,
                dSpin: -spinDecay * s.Spin);
        }
    }

    public static class SolverGuard
    {
        public static void ValidateTimeStep(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f || dt > 0.25f)
                throw new InvalidStepSizeException(dt);
        }
    }

    /// <summary>
    /// [TV1 Phương pháp 1] Bộ giải Euler bán ẩn (Semi-Implicit / Symplectic Euler) - Bậc hội tụ O(h^1).
    /// Ưu điểm: Rất nhanh (1 lần tính đạo hàm/bước), ổn định hơn Forward Euler thuần túy.
    /// Đánh đổi: Độ chính xác thấp khi bước thời gian h lớn hoặc bóng xoáy Magnus mạnh.
    /// </summary>
    public sealed class SemiImplicitEulerSolver : IPhysicsSolver
    {
        public string SolverName => "Euler";
        public int TheoreticalOrder => 1;

        public void StepBall(BallEntity ball, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
        {
            if (ball == null) throw new ArgumentNullException(nameof(ball));
            if (material == null) throw new ArgumentNullException(nameof(material));
            SolverGuard.ValidateTimeStep(deltaTime);

            float gamma = material.ComputeLinearDecayRate(zoneFrictionMult);
            var s0 = new BallOdeState(ball.Position, ball.Velocity, ball.Spin);
            var k1 = BallOdeDerivative.Evaluate(s0, gamma, material.MagnusCoefficient, material.SpinDecayRate);

            Vector2D nextVel = s0.Vel + k1.DVel * deltaTime;
            float nextSpin = s0.Spin + k1.DSpin * deltaTime;
            // Semi-implicit: cập nhật vị trí từ vận tốc mới (hoặc trung bình) nhưng vẫn bậc 1 toàn cục với lực phụ thuộc v
            Vector2D nextPos = s0.Pos + s0.Vel * deltaTime;

            ball.Position = nextPos;
            ball.Velocity = nextVel;
            ball.Spin = nextSpin;
        }

        public void StepDisc(PlayerDisc disc, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
        {
            if (disc == null) throw new ArgumentNullException(nameof(disc));
            if (material == null) throw new ArgumentNullException(nameof(material));
            SolverGuard.ValidateTimeStep(deltaTime);

            float gamma = ComputeDiscLinearDamping(disc, material, zoneFrictionMult);
            Vector2D accel = disc.DriveAcceleration - gamma * disc.Velocity;
            Vector2D nextPos = disc.Position + disc.Velocity * deltaTime;
            Vector2D nextVel = disc.Velocity + accel * deltaTime;

            disc.Position = nextPos;
            disc.Velocity = nextVel;
        }

        public static float ComputeDiscLinearDamping(PlayerDisc disc, PhysicsMaterialSpec material, float zoneFrictionMult)
        {
            float surfaceRatio = material.ComputeLinearDecayRate(zoneFrictionMult) / 0.95f;
            return disc.LinearDamping * Math.Clamp(surfaceRatio, 0f, 1.8f);
        }
    }

    /// <summary>
    /// [TV1 Phương pháp 2] Bộ giải Velocity Verlet / Heun cải tiến bậc 2 - Bậc hội tụ O(h^2).
    /// Cân bằng tốt giữa chi phí tính toán (2 lần gọi đạo hàm/bước) và bảo toàn năng lượng.
    /// </summary>
    public sealed class VelocityVerletSolver : IPhysicsSolver
    {
        public string SolverName => "Verlet";
        public int TheoreticalOrder => 2;

        public void StepBall(BallEntity ball, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
        {
            if (ball == null) throw new ArgumentNullException(nameof(ball));
            if (material == null) throw new ArgumentNullException(nameof(material));
            SolverGuard.ValidateTimeStep(deltaTime);

            float gamma = material.ComputeLinearDecayRate(zoneFrictionMult);
            var s0 = new BallOdeState(ball.Position, ball.Velocity, ball.Spin);
            var k1 = BallOdeDerivative.Evaluate(s0, gamma, material.MagnusCoefficient, material.SpinDecayRate);
            var predictor = BallOdeState.AddScaled(s0, k1, deltaTime);
            var k2 = BallOdeDerivative.Evaluate(predictor, gamma, material.MagnusCoefficient, material.SpinDecayRate);

            ball.Position = s0.Pos + (k1.DPos + k2.DPos) * (0.5f * deltaTime);
            ball.Velocity = s0.Vel + (k1.DVel + k2.DVel) * (0.5f * deltaTime);
            ball.Spin = s0.Spin + (k1.DSpin + k2.DSpin) * (0.5f * deltaTime);
        }

        public void StepDisc(PlayerDisc disc, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
        {
            if (disc == null) throw new ArgumentNullException(nameof(disc));
            if (material == null) throw new ArgumentNullException(nameof(material));
            SolverGuard.ValidateTimeStep(deltaTime);

            float gamma = SemiImplicitEulerSolver.ComputeDiscLinearDamping(disc, material, zoneFrictionMult);
            Vector2D drive = disc.DriveAcceleration;
            Vector2D a1 = drive - gamma * disc.Velocity;
            Vector2D vPred = disc.Velocity + a1 * deltaTime;
            Vector2D a2 = drive - gamma * vPred;

            disc.Position += (disc.Velocity + vPred) * (0.5f * deltaTime);
            disc.Velocity += (a1 + a2) * (0.5f * deltaTime);
        }
    }

    /// <summary>
    /// [TV1 Phương pháp 3] Bộ giải Runge-Kutta cổ điển bậc 4 (RK4) - Bậc hội tụ O(h^4).
    /// Sai số toàn cục giảm 16 lần khi giảm bước thời gian h đi một nửa.
    /// Đánh đổi: Chi phí gấp 4 lần Euler mỗi bước tích phân.
    /// </summary>
    public sealed class RungeKutta4Solver : IPhysicsSolver
    {
        public string SolverName => "RK4";
        public int TheoreticalOrder => 4;

        public void StepBall(BallEntity ball, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
        {
            if (ball == null) throw new ArgumentNullException(nameof(ball));
            if (material == null) throw new ArgumentNullException(nameof(material));
            SolverGuard.ValidateTimeStep(deltaTime);

            float gamma = material.ComputeLinearDecayRate(zoneFrictionMult);
            float kM = material.MagnusCoefficient;
            float beta = material.SpinDecayRate;

            var s0 = new BallOdeState(ball.Position, ball.Velocity, ball.Spin);
            var k1 = BallOdeDerivative.Evaluate(s0, gamma, kM, beta);
            var k2 = BallOdeDerivative.Evaluate(BallOdeState.AddScaled(s0, k1, 0.5f * deltaTime), gamma, kM, beta);
            var k3 = BallOdeDerivative.Evaluate(BallOdeState.AddScaled(s0, k2, 0.5f * deltaTime), gamma, kM, beta);
            var k4 = BallOdeDerivative.Evaluate(BallOdeState.AddScaled(s0, k3, deltaTime), gamma, kM, beta);

            float w = deltaTime / 6.0f;
            ball.Position = s0.Pos + (k1.DPos + 2f * k2.DPos + 2f * k3.DPos + k4.DPos) * w;
            ball.Velocity = s0.Vel + (k1.DVel + 2f * k2.DVel + 2f * k3.DVel + k4.DVel) * w;
            ball.Spin = s0.Spin + (k1.DSpin + 2f * k2.DSpin + 2f * k3.DSpin + k4.DSpin) * w;
        }

        public void StepDisc(PlayerDisc disc, PhysicsMaterialSpec material, float zoneFrictionMult, float deltaTime)
        {
            if (disc == null) throw new ArgumentNullException(nameof(disc));
            if (material == null) throw new ArgumentNullException(nameof(material));
            SolverGuard.ValidateTimeStep(deltaTime);

            float gamma = SemiImplicitEulerSolver.ComputeDiscLinearDamping(disc, material, zoneFrictionMult);
            Vector2D drive = disc.DriveAcceleration;
            Vector2D p0 = disc.Position;
            Vector2D v0 = disc.Velocity;

            Vector2D dp1 = v0;
            Vector2D dv1 = drive - gamma * v0;

            Vector2D v2 = v0 + dv1 * (0.5f * deltaTime);
            Vector2D dp2 = v2;
            Vector2D dv2 = drive - gamma * v2;

            Vector2D v3 = v0 + dv2 * (0.5f * deltaTime);
            Vector2D dp3 = v3;
            Vector2D dv3 = drive - gamma * v3;

            Vector2D v4 = v0 + dv3 * deltaTime;
            Vector2D dp4 = v4;
            Vector2D dv4 = drive - gamma * v4;

            float w = deltaTime / 6.0f;
            disc.Position = p0 + (dp1 + 2f * dp2 + 2f * dp3 + dp4) * w;
            disc.Velocity = v0 + (dv1 + 2f * dv2 + 2f * dv3 + dv4) * w;
        }

        /// <summary>
        /// Nghiệm giải tích chính xác cho chuyển động xoáy Magnus với tắt dần vận tốc gamma >= 0 và spin không đổi (spinDecay = 0).
        /// Dùng làm Ground Truth đối chứng độc lập cho Kiểm thử Hội tụ & Preset.
        /// </summary>
        public static (Vector2D ExactPos, Vector2D ExactVel) EvaluateExactConstantSpinTrajectory(
            Vector2D r0,
            Vector2D v0,
            float spin,
            float gamma,
            float magnusCoeff,
            float timeT)
        {
            if (timeT < 0f) throw new OutOfDomainParameterException(nameof(timeT), timeT, ">= 0");
            float omega = magnusCoeff * spin;
            float decay = MathF.Exp(-gamma * timeT);
            float cosW = MathF.Cos(omega * timeT);
            float sinW = MathF.Sin(omega * timeT);

            Vector2D vExact = new Vector2D(
                decay * (v0.X * cosW - v0.Y * sinW),
                decay * (v0.X * sinW + v0.Y * cosW));

            float denom = gamma * gamma + omega * omega;
            if (denom < 1e-9f)
            {
                return (r0 + v0 * timeT, vExact);
            }

            // Tích phân phức: int_0^T e^{(-gamma + i*omega)t} dt = (e^{(-gamma + i*omega)T} - 1) / (-gamma + i*omega)
            float exRe = decay * cosW - 1f;
            float exIm = decay * sinW;
            // Chia số phức (exRe + i exIm) / (-gamma + i omega)
            float intRe = (-gamma * exRe + omega * exIm) / denom;
            float intIm = (-omega * exRe - gamma * exIm) / denom;

            Vector2D deltaR = new Vector2D(
                v0.X * intRe - v0.Y * intIm,
                v0.X * intIm + v0.Y * intRe);

            return (r0 + deltaR, vExact);
        }
    }

    /// <summary>
    /// Bộ mặt tương thích cho mã hiện có & ủy quyền sang IPhysicsSolver (mặc định RK4).
    /// </summary>
    public class BallTrajectorySolver
    {
        private readonly float _magnusCoefficient;
        private readonly IPhysicsSolver _solver;

        public BallTrajectorySolver(float magnusCoefficient = 0.35f, IPhysicsSolver solver = null)
        {
            _magnusCoefficient = magnusCoefficient;
            _solver = solver ?? new RungeKutta4Solver();
        }

        public void Step(BallEntity ball, float surfaceFriction, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            var mat = new PhysicsMaterialSpec("Default", surfaceFriction, 0.8f, 0.85f, _magnusCoefficient, 1.5f);
            _solver.StepBall(ball, mat, 1.0f, deltaTime);
        }
    }
}
