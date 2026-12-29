using System;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Solvers
{
    /// <summary>
    /// [TV1 Động cơ Va chạm] Giải bài toán va chạm đàn hồi 2 chiều có hệ số hoàn nguyên e (Restitution),
    /// bảo toàn động lượng tuyến tính m1*v1 + m2*v2 = m1*v1' + m2*v2' và truyền xoáy Magnus qua LSP.
    /// </summary>
    public class CollisionResolver : ICollisionEngine
    {
        public bool LastWallHitWasGoalPost { get; private set; }

        public bool ResolveDiscBallCollision(PlayerDisc disc, BallEntity ball, float restitution = 0.85f)
        {
            if (disc == null) throw new ArgumentNullException(nameof(disc));
            if (ball == null) throw new ArgumentNullException(nameof(ball));
            if (restitution < 0f || restitution > 1.3f || float.IsNaN(restitution))
                throw new OutOfDomainParameterException(nameof(restitution), restitution, "[0, 1.3]");

            Vector2D delta = ball.Position - disc.Position;
            float dist = delta.Magnitude;
            float minDist = disc.EffectiveRadius + ball.Radius;

            if (dist >= minDist) return false;

            Vector2D normal = dist > 1e-5f ? delta * (1f / dist) : Vector2D.Right;
            float overlap = minDist - dist;

            float invMassDisc = 1f / disc.EffectiveMass;
            float invMassBall = 1f / ball.Mass;
            float invMassSum = invMassDisc + invMassBall;

            // Tách chồng lấn theo tỷ lệ khối lượng nghịch đảo để không phá vỡ tâm khối lượng
            disc.Position -= normal * (overlap * (invMassDisc / invMassSum));
            ball.Position += normal * (overlap * (invMassBall / invMassSum));

            Vector2D relVel = ball.Velocity - disc.Velocity;
            float velAlongNormal = Vector2D.Dot(relVel, normal);
            if (velAlongNormal > 0f) return true;

            float j = -(1f + restitution) * velAlongNormal / invMassSum;
            Vector2D impulse = normal * j;

            disc.Velocity -= impulse * invMassDisc;
            ball.Velocity += impulse * invMassBall;

            // Thành phần tiếp tuyến tạo độ xoáy tự nhiên + kỹ năng xoáy đa hình từ lớp con (LSP),
            // tỉ lệ theo vận tốc va chạm để khi rê bóng nhẹ sát chân liên tục không bị cộng dồn xoáy ảo
            Vector2D tangent = normal.PerpendicularLeft;
            float tangentVel = Vector2D.Dot(relVel, tangent);
            float impactScale = Math.Clamp(-velAlongNormal / 2.5f, 0.05f, 1.0f);
            ball.Spin = Math.Clamp(ball.Spin + disc.GetBonusSpinOnKick() * impactScale - tangentVel * 0.18f, -6.5f, 6.5f);
            return true;
        }

        public bool ResolveDiscDiscCollision(PlayerDisc discA, PlayerDisc discB, float restitution = 0.80f)
        {
            if (discA == null || discB == null || ReferenceEquals(discA, discB)) return false;

            Vector2D delta = discB.Position - discA.Position;
            float dist = delta.Magnitude;
            float minDist = discA.EffectiveRadius + discB.EffectiveRadius;
            if (dist >= minDist) return false;

            Vector2D normal = dist > 1e-5f ? delta * (1f / dist) : Vector2D.Right;
            float overlap = minDist - dist;

            float invA = 1f / discA.EffectiveMass;
            float invB = 1f / discB.EffectiveMass;
            float invSum = invA + invB;

            discA.Position -= normal * (overlap * (invA / invSum));
            discB.Position += normal * (overlap * (invB / invSum));

            Vector2D relVel = discB.Velocity - discA.Velocity;
            float vn = Vector2D.Dot(relVel, normal);
            if (vn > 0f) return true;

            float j = -(1f + Math.Clamp(restitution, 0f, 1.2f)) * vn / invSum;
            Vector2D impulse = normal * j;

            discA.Velocity -= impulse * invA;
            discB.Velocity += impulse * invB;
            return true;
        }

        public bool ResolveBallWallCollision(
            BallEntity ball,
            ArenaBounds bounds,
            GoalFrame leftGoal,
            GoalFrame rightGoal,
            float restitution)
        {
            LastWallHitWasGoalPost = false;
            if (ball == null || bounds == null) return false;
            float e = Math.Clamp(restitution, 0f, 1.2f);
            bool hit = false;

            // Tường trên / dưới
            if (ball.Position.Y + ball.Radius > bounds.HalfHeight)
            {
                ball.Position = new Vector2D(ball.Position.X, bounds.HalfHeight - ball.Radius);
                if (ball.Velocity.Y > 0f) ball.Velocity = new Vector2D(ball.Velocity.X, -ball.Velocity.Y * e);
                hit = true;
            }
            else if (ball.Position.Y - ball.Radius < -bounds.HalfHeight)
            {
                ball.Position = new Vector2D(ball.Position.X, -bounds.HalfHeight + ball.Radius);
                if (ball.Velocity.Y < 0f) ball.Velocity = new Vector2D(ball.Velocity.X, -ball.Velocity.Y * e);
                hit = true;
            }

            // Kiểm tra lọt khung thành trái / phải trước khi bật tường biên dọc
            bool inLeftMouth = leftGoal != null && MathF.Abs(ball.Position.Y - leftGoal.CenterY) < leftGoal.HalfWidth;
            bool inRightMouth = rightGoal != null && MathF.Abs(ball.Position.Y - rightGoal.CenterY) < rightGoal.HalfWidth;

            if (!inLeftMouth && ball.Position.X - ball.Radius < -bounds.HalfWidth)
            {
                ball.Position = new Vector2D(-bounds.HalfWidth + ball.Radius, ball.Position.Y);
                if (ball.Velocity.X < 0f) ball.Velocity = new Vector2D(-ball.Velocity.X * e, ball.Velocity.Y);
                hit = true;
            }
            else if (!inRightMouth && ball.Position.X + ball.Radius > bounds.HalfWidth)
            {
                ball.Position = new Vector2D(bounds.HalfWidth - ball.Radius, ball.Position.Y);
                if (ball.Velocity.X > 0f) ball.Velocity = new Vector2D(-ball.Velocity.X * e, ball.Velocity.Y);
                hit = true;
            }

            // Va chạm cột dọc khung thành (Goal Posts) — tách cờ riêng để phát âm thanh bật xà cột (sfx_post_clang)
            bool hitPost = false;
            if (leftGoal != null)
            {
                hitPost |= ResolveBallPost(ball, leftGoal.TopPost, leftGoal.PostRadius, e);
                hitPost |= ResolveBallPost(ball, leftGoal.BottomPost, leftGoal.PostRadius, e);
            }
            if (rightGoal != null)
            {
                hitPost |= ResolveBallPost(ball, rightGoal.TopPost, rightGoal.PostRadius, e);
                hitPost |= ResolveBallPost(ball, rightGoal.BottomPost, rightGoal.PostRadius, e);
            }

            LastWallHitWasGoalPost = hitPost;
            hit |= hitPost;
            return hit;
        }

        private static bool ResolveBallPost(BallEntity ball, Vector2D postPos, float postRadius, float restitution)
        {
            Vector2D delta = ball.Position - postPos;
            float dist = delta.Magnitude;
            float minDist = ball.Radius + postRadius;
            if (dist >= minDist || dist < 1e-5f) return false;

            Vector2D normal = delta * (1f / dist);
            ball.Position = postPos + normal * minDist;
            float vn = Vector2D.Dot(ball.Velocity, normal);
            if (vn < 0f)
                ball.Velocity -= normal * ((1f + restitution) * vn);
            return true;
        }

        public void ResolveDiscWallCollision(PlayerDisc disc, ArenaBounds bounds, float restitution)
        {
            if (disc == null || bounds == null) return;
            float e = Math.Clamp(restitution, 0f, 1.1f);
            float r = disc.EffectiveRadius;

            if (disc.Position.X + r > bounds.HalfWidth)
            {
                disc.Position = new Vector2D(bounds.HalfWidth - r, disc.Position.Y);
                if (disc.Velocity.X > 0f) disc.Velocity = new Vector2D(-disc.Velocity.X * e, disc.Velocity.Y);
            }
            else if (disc.Position.X - r < -bounds.HalfWidth)
            {
                disc.Position = new Vector2D(-bounds.HalfWidth + r, disc.Position.Y);
                if (disc.Velocity.X < 0f) disc.Velocity = new Vector2D(-disc.Velocity.X * e, disc.Velocity.Y);
            }

            if (disc.Position.Y + r > bounds.HalfHeight)
            {
                disc.Position = new Vector2D(disc.Position.X, bounds.HalfHeight - r);
                if (disc.Velocity.Y > 0f) disc.Velocity = new Vector2D(disc.Velocity.X, -disc.Velocity.Y * e);
            }
            else if (disc.Position.Y - r < -bounds.HalfHeight)
            {
                disc.Position = new Vector2D(disc.Position.X, -bounds.HalfHeight + r);
                if (disc.Velocity.Y < 0f) disc.Velocity = new Vector2D(disc.Velocity.X, -disc.Velocity.Y * e);
            }
        }

        public bool ResolveBallObstacleCollision(BallEntity ball, ObstacleEntity obstacle)
        {
            if (ball == null || obstacle == null) return false;

            Vector2D delta = ball.Position - obstacle.Position;
            float dist = delta.Magnitude;
            float minDist = ball.Radius + obstacle.Radius;

            if (dist >= minDist) return false;

            if (obstacle.Kind == ObstacleKind.SpeedPad)
            {
                float currentSpeed = ball.Velocity.Magnitude;
                if (currentSpeed > 0.35f && currentSpeed < 24.5f)
                {
                    float smoothBoost = 1f + Math.Max(0.05f, (obstacle.Power - 1f) * 0.35f);
                    ball.Velocity = (ball.Velocity * smoothBoost).ClampMagnitude(28f);
                    return true;
                }
                return false;
            }

            if (obstacle.Kind == ObstacleKind.PinballBumper)
            {
                Vector2D normal = dist > 1e-5f ? delta * (1f / dist) : Vector2D.Right;
                ball.Position = obstacle.Position + normal * minDist;
                float speed = Math.Clamp(MathF.Max(ball.Velocity.Magnitude, 6f) * obstacle.Power, 6f, 28f);
                ball.Velocity = normal * speed;
                return true;
            }

            return false;
        }
    }
}
