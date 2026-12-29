using System;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Skill 3 - Chuyền Xoáy Kiến Tạo (PhenomenalPass)]
    /// Cơ chế riêng: Truyền vận tốc góc Spin cao lên bóng tạo quỹ đạo cong Magnus vòng qua hậu vệ đối phương, kèm Buff linh hoạt xoay trở.
    /// </summary>
    public class PhenomenalPassSkill : ISkillStrategy
    {
        public string Name => "PhenomenalPass";
        public float StaminaCost { get; }
        public float CooldownDuration { get; }
        public float BuffDuration { get; }
        public float AgilitySpeedMultiplier { get; }
        public float CurveSpinBonus { get; }
        private readonly float _powerMultiplier;

        public PhenomenalPassSkill(SkillConfig cfg = null)
        {
            StaminaCost = (cfg != null && cfg.staminaCost > 0f) ? cfg.staminaCost : 25f;
            CooldownDuration = (cfg != null && cfg.cooldown > 0f) ? cfg.cooldown : 3.5f;
            BuffDuration = (cfg != null && cfg.buffDuration > 0f) ? cfg.buffDuration : 1.8f;
            AgilitySpeedMultiplier = (cfg != null && cfg.speedMultiplier > 0f) ? cfg.speedMultiplier : 1.14f;
            CurveSpinBonus = (cfg != null && MathF.Abs(cfg.spinBonus) > 0.05f) ? cfg.spinBonus : 4.8f;
            _powerMultiplier = (cfg != null && cfg.powerMultiplier > 0f) ? cfg.powerMultiplier : 1.32f;
        }

        public float CalculateKickForce(float baseForce) => baseForce * _powerMultiplier;

        public void OnActivated(PlayerDisc owner)
        {
            if (owner == null) return;
            owner.ApplyBuff("PlaymakerVision", BuffDuration, speedMult: AgilitySpeedMultiplier, kickMult: 1.0f);
        }

        public void ApplyBallSkillEffect(PlayerDisc owner, BallEntity ball, Vector2D direction, float finalKickForce)
        {
            if (ball == null) return;
            Vector2D dir = direction.SqrMagnitude > 1e-5f ? direction.Normalized : Vector2D.Right;
            float curveSign = (owner != null && owner.Position.Y > 0f) ? -1f : 1f;
            float passSpeed = Math.Clamp(finalKickForce, 7.2f, 9.8f);
            ball.Velocity = dir * MathF.Max(ball.Velocity.Magnitude, passSpeed);
            ball.Spin = Math.Clamp(ball.Spin + curveSign * CurveSpinBonus, -6.0f, 6.0f);
        }
    }
}
