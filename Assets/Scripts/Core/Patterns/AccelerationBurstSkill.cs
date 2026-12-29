using System;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Skill 2 - Bứt Tốc Nước Rút (AccelerationBurst)]
    /// Cơ chế riêng: Bọc DiscBuffDecorator tăng tốc độ chạy từ balancing.json KÈM cú rướn quán tính tức thời (Sprint Dash) và đẩy bóng nhịp một.
    /// </summary>
    public class AccelerationBurstSkill : ISkillStrategy
    {
        public string Name => "AccelerationBurst";
        public float StaminaCost { get; }
        public float CooldownDuration { get; }
        public float SpeedMultiplier { get; }
        public float BuffDuration { get; }
        public float DashImpulse { get; }
        private readonly float _powerMultiplier;

        public AccelerationBurstSkill(SkillConfig cfg = null)
        {
            StaminaCost = (cfg != null && cfg.staminaCost > 0f) ? cfg.staminaCost : 30f;
            CooldownDuration = (cfg != null && cfg.cooldown > 0f) ? cfg.cooldown : 4f;
            SpeedMultiplier = (cfg != null && cfg.speedMultiplier > 0f) ? cfg.speedMultiplier : 1.48f;
            BuffDuration = (cfg != null && cfg.buffDuration > 0f) ? cfg.buffDuration : 2.2f;
            DashImpulse = (cfg != null && cfg.dashImpulse > 0f) ? cfg.dashImpulse : 1.65f;
            _powerMultiplier = (cfg != null && cfg.powerMultiplier > 0f) ? cfg.powerMultiplier : 1.15f;
        }

        public float CalculateKickForce(float baseForce) => baseForce * _powerMultiplier;

        public void OnActivated(PlayerDisc owner)
        {
            if (owner == null) return;
            owner.ApplyBuff("AccelBurst", BuffDuration, speedMult: SpeedMultiplier, kickMult: _powerMultiplier);

            Vector2D sprintDir = owner.Velocity.SqrMagnitude > 0.04f
                ? owner.Velocity.Normalized
                : (owner.DriveAcceleration.SqrMagnitude > 0.04f
                    ? owner.DriveAcceleration.Normalized
                    : (owner.Team == Team.Blue ? Vector2D.Right : -Vector2D.Right));
            owner.Velocity = (owner.Velocity + sprintDir * DashImpulse).ClampMagnitude(owner.EffectiveMoveSpeed * 1.15f);
        }

        public void ApplyBallSkillEffect(PlayerDisc owner, BallEntity ball, Vector2D direction, float finalKickForce)
        {
            if (ball == null) return;
            Vector2D dir = direction.SqrMagnitude > 1e-5f ? direction.Normalized : Vector2D.Right;
            // Đẩy bóng dài vừa tầm bứt tốc (Self-knock dribble) thay vì sút văng mất bóng
            float dribbleSpeed = Math.Clamp(finalKickForce * 0.78f, 5.8f, 8.4f);
            ball.Velocity = dir * MathF.Max(ball.Velocity.Magnitude, dribbleSpeed);
        }
    }
}
