using UnityEngine;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Giữ tương thích GUID với các đối tượng GoalTrigger gắn sẵn trong MatchScene.unity.
    /// Toàn bộ kiểm định bàn thắng thực tế được xử lý tất định 100% bởi GoalFrame.IsGoalScored trong tầng Core.
    /// </summary>
    public class GoalTrigger : MonoBehaviour
    {
        [SerializeField] private Team scoringTeam;

        public Team ConfiguredScoringTeam => scoringTeam;

        private void Awake()
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.enabled = false;
            enabled = false;
        }
    }
}
