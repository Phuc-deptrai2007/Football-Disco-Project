namespace DiscoFootball.Core.Domain
{
    /// <summary>
    /// [GoF Strategy - Live OCP Contract]
    /// Mỗi kỹ năng tự đóng gói toàn bộ hiệu ứng kích hoạt lên cầu thủ (OnActivated) và lên bóng (ApplyBallSkillEffect).
    /// Thêm kỹ năng mới không cần sửa bất kỳ dòng nào trong PlayerDisc hay MatchSimulationRunner.
    /// </summary>
    public interface ISkillStrategy
    {
        string Name { get; }
        float StaminaCost { get; }
        float CooldownDuration { get; }
        float CalculateKickForce(float baseForce);
        void OnActivated(PlayerDisc owner);
        void ApplyBallSkillEffect(PlayerDisc owner, BallEntity ball, Vector2D direction, float finalKickForce);
    }
}
