namespace DiscoFootball.Core.Domain
{
    public interface IDiscStatProvider
    {
        float GetMoveSpeed();
        float GetKickMultiplier();
        float GetShieldRadiusBonus();
        float GetMass();
    }
}
