using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [VFX Contract - DIP] Trừu tượng hóa ObjectPool hiệu ứng hình ảnh để không cần gọi VfxManager.Instance trực tiếp.
    /// </summary>
    public interface IVfxService
    {
        void SpawnSkillAura(Vector2D worldPos, string skillName);
        void SpawnCollisionRipple(Vector2D worldPos);
        void SpawnGoalCelebration(Vector2D worldPos);
        void ClearAll();
    }
}
