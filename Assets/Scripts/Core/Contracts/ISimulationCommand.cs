namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [GoF Command] Đóng gói thao tác điều khiển biên từ UI/Input vào mô phỏng lõi.
    /// </summary>
    public interface ISimulationCommand
    {
        string CommandName { get; }
        void Execute();
    }
}
