namespace DiscoFootball.Core.Domain
{
    /// <summary>
    /// [LSP Subtype 1] Cầu thủ Đội trưởng: đồng nhất kích thước (Radius = 0.34m, BaseMass = 1.5kg) và tốc độ nền với các bot khác;
    /// sự khác biệt tốc độ trên sân chủ yếu đến từ vai trò động (Player 100% vs Chaser 82% vs Support/Sweeper 58-62%).
    /// </summary>
    public class BossCaptainDisc : PlayerDisc
    {
        private readonly float _captainPowerAura;
        private readonly float _curveSpinBonus;

        public BossCaptainDisc(
            ISkillStrategy skill,
            Team team = Team.Red,
            float captainPowerAura = 1.03f,
            float curveSpinBonus = 0.6f)
            : base(skill, maxStamina: 100f, regenPerSec: 18f, team: team)
        {
            if (float.IsNaN(captainPowerAura) || captainPowerAura <= 0f)
                throw new OutOfDomainParameterException(nameof(captainPowerAura), captainPowerAura, "> 0");
            if (float.IsNaN(curveSpinBonus) || float.IsInfinity(curveSpinBonus))
                throw new NumericalInstabilityException("BossCaptainDisc.curveSpinBonus nhận NaN/Infinity.");

            _captainPowerAura = captainPowerAura;
            _curveSpinBonus = curveSpinBonus;
            Radius = 0.34f;
            BaseMass = 1.5f;
            BaseMoveSpeed = 3.60f;
            RoleTag = "Normal";
        }

        public override float GetKickMultiplier() => _captainPowerAura;
        public override float GetBonusSpinOnKick() => _curveSpinBonus;
    }

    /// <summary>
    /// [Cross-Module LSP Subtype 2 - TV2 sang TV1] Cầu thủ Cơ động: cùng kích thước chuẩn (Radius = 0.34m, BaseMass = 1.5kg),
    /// hoạt động hoàn toàn đa hình trong IPhysicsSolver và ICollisionEngine của TV1 (0 downcast).
    /// </summary>
    public class SpeedsterDisc : PlayerDisc
    {
        private readonly float _aeroSpeedFactor;

        public SpeedsterDisc(
            ISkillStrategy skill,
            Team team = Team.Blue,
            float aeroSpeedFactor = 1.01f)
            : base(skill, maxStamina: 100f, regenPerSec: 18f, team: team)
        {
            if (float.IsNaN(aeroSpeedFactor) || aeroSpeedFactor <= 0f)
                throw new OutOfDomainParameterException(nameof(aeroSpeedFactor), aeroSpeedFactor, "> 0");

            _aeroSpeedFactor = aeroSpeedFactor;
            Radius = 0.34f;
            BaseMass = 1.5f;
            BaseMoveSpeed = 3.60f;
            RoleTag = "Normal";
        }

        public override float GetMoveSpeed() => BaseMoveSpeed * _aeroSpeedFactor;
        public override float GetBonusSpinOnKick() => -1.1f;
    }
}
