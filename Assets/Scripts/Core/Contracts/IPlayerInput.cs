using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [Input Contract - DIP] Trừu tượng hóa thiết bị đầu vào của người chơi bằng Vector2D thuần toán học (0 UnityEngine).
    /// </summary>
    public interface IPlayerInput
    {
        int PlayerIndex { get; set; }
        Vector2D MoveDirection { get; }
        float ChargeRatio { get; }
        bool KickReleased { get; }
        bool PassPressed { get; }
        bool SkillPressed { get; }
        bool EmojiPressed { get; }
        bool SwitchDiscPressed { get; }
        void ConsumeCharge();
    }
}
