using System;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Skill 4 - Tì Đè Chắn Bóng (MagneticShield)]
    /// Cơ chế riêng: Mở rộng bán kính can thiệp & tăng khối lượng tì đè qua DiscBuffDecorator, đồng thời hãm êm bóng đang bay gắt (First-Touch Cushion).
    /// </summary>
    public class MagneticShieldSkill : ISkillStrategy
    {
        public string Name => "MagneticShield";
        public float StaminaCost { get; }
        public float CooldownDuration { get; }
        public float BuffDuration { get; }
        public float SpeedMultiplier { get; }
        public float ShieldRadiusBonus { get; }
        public float MassBonus { get; }
        private readonly float _powerMultiplier;

        public MagneticShieldSkill(SkillConfig cfg = null)
        {
            StaminaCost = (cfg != null && cfg.staminaCost > 0f) ? cfg.staminaCost : 35f;
            CooldownDuration = (cfg != null && cfg.cooldown > 0f) ? cfg.cooldown : 6f;
            BuffDuration = (cfg != null && cfg.buffDuration > 0f) ? cfg.buffDuration : 2.8f;
            SpeedMultiplier = (cfg != null && cfg.speedMultiplier > 0f) ? cfg.speedMultiplier : 1.06f;
            ShieldRadiusBonus = (cfg != null && cfg.shieldBonus > 0f) ? cfg.shieldBonus : 0.22f;
            MassBonus = (cfg != null && cfg.massBonus > 0f) ? cfg.massBonus : 0.80f;
            _powerMultiplier = (cfg != null && cfg.powerMultiplier > 0f) ? cfg.powerMultiplier : 1.10f;
        }

        public float CalculateKickForce(float baseForce) => baseForce * _powerMultiplier;

        public void OnActivated(PlayerDisc owner)
        {
            if (owner == null) return;
            owner.ApplyBuff(
                "TacticalShield",
                BuffDuration,
                speedMult: SpeedMultiplier,
                kickMult: _powerMultiplier,
                shieldBonus: ShieldRadiusBonus,
                massBonus: MassBonus);
        }

        public void ApplyBallSkillEffect(PlayerDisc owner, BallEntity ball, Vector2D direction, float finalKickForce)
        {
            if (ball == null) return;
            Vector2D safeClearDir = direction.SqrMagnitude > 1e-5f ? direction.Normalized : Vector2D.Right;
            // Hãm xung lực bóng sút căng rồi cài bóng gọn trước mặt hậu vệ
            ball.Velocity = safeClearDir * Math.Clamp(finalKickForce * 0.62f, 4.2f, 7.2f);
            ball.Spin *= 0.20f;
        }
    }
}
