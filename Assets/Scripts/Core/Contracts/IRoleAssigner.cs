using System.Collections.Generic;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [TV2 Contract - DIP] Bộ phân vai chiến thuật động 3v3 (Chaser "Mine!", Support, Sweeper),
    /// thay thế hoàn toàn gọi static cứng để hỗ trợ tiêm Stub/Fake trong Unit Test.
    /// </summary>
    public interface IRoleAssigner
    {
        void AssignRoles(
            IReadOnlyList<PlayerDisc> allDiscs,
            ISet<PlayerDisc> humanControlledDiscs,
            BallEntity ball,
            Vector2D leftGoalCenter,
            Vector2D rightGoalCenter);
    }
}
