using System;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Skill 1 - Sút Xa Sấm Sét (Screamer)]
    /// Cơ chế riêng: Khuếch đại xung lực dứt điểm căng phẳng ít xoáy (Knuckleball) và tạo tư thế trụ vững chống giật lùi (Follow-through Mass Buff).
    /// </summary>
    public class ScreamerSkill : ISkillStrategy
    {
        public string Name => "Screamer";
        public float StaminaCost { get; }
        public float CooldownDuration { get; }
        public float PowerMultiplier { get; }
        public float BuffDuration { get; }
        public float FollowThroughMassBonus { get; }

        public ScreamerSkill(float powerMultiplier = 2.0f)
        {
            if (float.IsNaN(powerMultiplier) || powerMultiplier <= 0f)
                throw new OutOfDomainParameterException(nameof(powerMultiplier), powerMultiplier, "> 0");

            StaminaCost = 40f;
            CooldownDuration = 5f;
            PowerMultiplier = powerMultiplier;
            BuffDuration = 1.1f;
            FollowThroughMassBonus = 0.45f;
        }

        public ScreamerSkill(SkillConfig cfg)
        {
            StaminaCost = (cfg != null && cfg.staminaCost > 0f) ? cfg.staminaCost : 40f;
            CooldownDuration = (cfg != null && cfg.cooldown > 0f) ? cfg.cooldown : 5f;
            PowerMultiplier = (cfg != null && cfg.powerMultiplier > 0f) ? cfg.powerMultiplier : 1.65f;
            BuffDuration = (cfg != null && cfg.buffDuration > 0f) ? cfg.buffDuration : 1.1f;
            FollowThroughMassBonus = (cfg != null && cfg.massBonus > 0f) ? cfg.massBonus : 0.45f;
        }

        public float CalculateKickForce(float baseForce) => baseForce * PowerMultiplier;

        public void OnActivated(PlayerDisc owner)
        {
            if (owner == null) return;
            // Trụ vững khi vung chân sút xa (tăng khối lượng trụ tạm thời, giữ kickMult = 1.0 để không nhân đôi PowerMultiplier)
            owner.ApplyBuff("ScreamerStance", BuffDuration, speedMult: 1.05f, kickMult: 1.0f, shieldBonus: 0f, massBonus: FollowThroughMassBonus);
        }

        public void ApplyBallSkillEffect(PlayerDisc owner, BallEntity ball, Vector2D direction, float finalKickForce)
        {
            if (ball == null) return;
            Vector2D dir = direction.SqrMagnitude > 1e-5f ? direction.Normalized : Vector2D.Right;
            float targetSpeed = Math.Clamp(finalKickForce, 8.8f, 11.2f);
            ball.Velocity = dir * MathF.Max(ball.Velocity.Magnitude, targetSpeed);
            // Bóng bay căng, dìm xoáy ngang kiểu Knuckleball
            ball.Spin = Math.Clamp(ball.Spin * 0.25f + (owner != null ? owner.GetBonusSpinOnKick() * 0.2f : 0f), -2.5f, 2.5f);
        }
    }
}
