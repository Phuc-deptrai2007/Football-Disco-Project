using System;

namespace DiscoFootball.Core.Domain
{
    public enum ObstacleKind
    {
        PinballBumper,
        SpeedPad,
        IcePatch
    }

    public class BallEntity
    {
        private Vector2D _position;
        private Vector2D _velocity;
        private float _spin;

        public Vector2D Position
        {
            get => _position;
            set
            {
                if (!value.IsFinite) throw new NumericalInstabilityException("BallEntity.Position nhận NaN/Infinity.");
                _position = value;
            }
        }

        public Vector2D Velocity
        {
            get => _velocity;
            set
            {
                if (!value.IsFinite) throw new NumericalInstabilityException("BallEntity.Velocity nhận NaN/Infinity.");
                _velocity = value;
            }
        }

        /// <summary>Vận tốc góc xoáy (rad/s): Dương xoáy ngược chiều kim đồng hồ, Âm xoáy thuận chiều.</summary>
        public float Spin
        {
            get => _spin;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value))
                    throw new NumericalInstabilityException("BallEntity.Spin nhận NaN/Infinity.");
                _spin = value;
            }
        }

        public float Radius { get; }
        public float Mass { get; }

        /// <summary>Mô-men quán tính đĩa cầu đặc: I = 0.4 * m * R^2 (kg·m²).</summary>
        public float MomentOfInertia => 0.4f * Mass * Radius * Radius;

        /// <summary>Tổng cơ năng của bóng: E = 1/2 m v^2 + 1/2 I omega^2 (Joules).</summary>
        public float KineticEnergy => 0.5f * Mass * _velocity.SqrMagnitude + 0.5f * MomentOfInertia * _spin * _spin;

        /// <summary>Động lượng tuyến tính p = m * v (N·s).</summary>
        public Vector2D LinearMomentum => _velocity * Mass;

        public BallEntity(Vector2D startPos, float radius = 0.21f, float mass = 0.32f)
        {
            if (radius <= 0.05f || float.IsNaN(radius))
                throw new OutOfDomainParameterException(nameof(radius), radius, "> 0.05 m");
            if (mass <= 0.05f || float.IsNaN(mass))
                throw new OutOfDomainParameterException(nameof(mass), mass, "> 0.05 kg");

            Position = startPos;
            Velocity = Vector2D.Zero;
            Spin = 0f;
            Radius = radius;
            Mass = mass;
        }

        public void ApplyImpulse(Vector2D impulse, float spinDelta = 0f)
        {
            Velocity += impulse * (1f / Mass);
            Spin += spinDelta;
        }

        public BallEntity Clone()
        {
            return new BallEntity(Position, Radius, Mass)
            {
                Velocity = Velocity,
                Spin = Spin
            };
        }
    }

    public class ObstacleEntity
    {
        public string Type { get; }
        public ObstacleKind Kind { get; }
        public Vector2D Position { get; set; }
        public float Radius { get; }
        public float Power { get; }

        public ObstacleEntity(string type, Vector2D pos, float radius, float power)
        {
            if (radius <= 0.05f || float.IsNaN(radius))
                throw new OutOfDomainParameterException(nameof(radius), radius, "> 0.05 m");
            if (float.IsNaN(power) || float.IsInfinity(power) || power < 0f)
                throw new OutOfDomainParameterException(nameof(power), power, ">= 0");

            Type = string.IsNullOrWhiteSpace(type) ? "PinballBumper" : type;
            Kind = ParseKind(Type);
            Position = pos;
            Radius = radius;
            Power = power;
        }

        public bool ContainsPoint(Vector2D p, float extraRadius = 0f)
            => Vector2D.Distance(Position, p) <= Radius + MathF.Max(0f, extraRadius);

        /// <summary>Hệ số điều chỉnh ma sát cục bộ khi vật thể đi qua vùng IcePatch.</summary>
        public float EvaluateZoneFrictionMultiplier(Vector2D entityPos)
        {
            if (Kind == ObstacleKind.IcePatch && ContainsPoint(entityPos))
                return Math.Clamp(Power, 0.05f, 1.0f);
            return 1.0f;
        }

        /// <summary>Gradien thế đẩy nhân tạo U_rep giúp AI né chướng ngại vật PinballBumper.</summary>
        public Vector2D ComputeRepulsiveForce(Vector2D agentPos, float influenceRange = 2.2f, float gain = 3.5f)
        {
            if (Kind != ObstacleKind.PinballBumper) return Vector2D.Zero;
            Vector2D diff = agentPos - Position;
            float d = MathF.Max(0.25f, diff.Magnitude - Radius);
            if (d >= influenceRange) return Vector2D.Zero;

            float factor = gain * (1f / d - 1f / influenceRange) / (d * d);
            return diff.Normalized * MathF.Min(factor, 12f);
        }

        private static ObstacleKind ParseKind(string raw)
        {
            // không phân biệt hoa thường, tránh gõ "icePatch" trong JSON thì bị thành bumper
            if (string.Equals(raw, "SpeedPad", StringComparison.OrdinalIgnoreCase)) return ObstacleKind.SpeedPad;
            if (string.Equals(raw, "IcePatch", StringComparison.OrdinalIgnoreCase)) return ObstacleKind.IcePatch;
            return ObstacleKind.PinballBumper;
        }
    }
}
