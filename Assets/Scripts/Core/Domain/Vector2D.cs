using System;

namespace DiscoFootball.Core.Domain
{
    public readonly struct Vector2D : IEquatable<Vector2D>
    {
        public readonly float X;
        public readonly float Y;

        public Vector2D(float x, float y)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
                throw new NumericalInstabilityException($"Vector2D nhận giá trị suy biến NaN/Infinity: ({x}, {y}).");
            X = x;
            Y = y;
        }

        public static Vector2D Zero => new Vector2D(0f, 0f);
        public static Vector2D Right => new Vector2D(1f, 0f);
        public static Vector2D Up => new Vector2D(0f, 1f);

        public float SqrMagnitude => X * X + Y * Y;
        public float Magnitude => MathF.Sqrt(SqrMagnitude);
        public bool IsFinite => !float.IsNaN(X) && !float.IsInfinity(X) && !float.IsNaN(Y) && !float.IsInfinity(Y);

        /// <summary>Vector vuông góc ngược chiều kim đồng hồ (-Y, X) dùng cho lực Magnus.</summary>
        public Vector2D PerpendicularLeft => new Vector2D(-Y, X);

        public Vector2D Normalized
        {
            get
            {
                float mag = Magnitude;
                return mag > 1e-5f ? new Vector2D(X / mag, Y / mag) : Zero;
            }
        }

        public Vector2D ClampMagnitude(float maxLength)
        {
            if (maxLength < 0f) throw new OutOfDomainParameterException(nameof(maxLength), maxLength, ">= 0");
            float sqr = SqrMagnitude;
            if (sqr > maxLength * maxLength && sqr > 1e-8f)
            {
                float scale = maxLength / MathF.Sqrt(sqr);
                return new Vector2D(X * scale, Y * scale);
            }
            return this;
        }

        public static float Dot(Vector2D a, Vector2D b) => a.X * b.X + a.Y * b.Y;
        public static float Cross(Vector2D a, Vector2D b) => a.X * b.Y - a.Y * b.X;
        public static float Distance(Vector2D a, Vector2D b) => (a - b).Magnitude;

        public static Vector2D operator +(Vector2D a, Vector2D b) => new Vector2D(a.X + b.X, a.Y + b.Y);
        public static Vector2D operator -(Vector2D a, Vector2D b) => new Vector2D(a.X - b.X, a.Y - b.Y);
        public static Vector2D operator -(Vector2D v) => new Vector2D(-v.X, -v.Y);
        public static Vector2D operator *(Vector2D a, float s) => new Vector2D(a.X * s, a.Y * s);
        public static Vector2D operator *(float s, Vector2D a) => new Vector2D(a.X * s, a.Y * s);

        public static Vector2D operator /(Vector2D a, float s)
        {
            if (MathF.Abs(s) < 1e-7f)
                throw new NumericalInstabilityException("Chia Vector2D cho 0 hoặc số quá nhỏ.");
            return new Vector2D(a.X / s, a.Y / s);
        }

        public bool Equals(Vector2D other) => MathF.Abs(X - other.X) < 1e-5f && MathF.Abs(Y - other.Y) < 1e-5f;
        public override bool Equals(object obj) => obj is Vector2D other && Equals(other);
        // Equals có sai số nên không tạo được hash theo giá trị cho khớp, trả hằng số là đúng nhất
        public override int GetHashCode() => 0;
        public static bool operator ==(Vector2D left, Vector2D right) => left.Equals(right);
        public static bool operator !=(Vector2D left, Vector2D right) => !left.Equals(right);
        public override string ToString() => $"({X:F3}, {Y:F3})";
    }
}
