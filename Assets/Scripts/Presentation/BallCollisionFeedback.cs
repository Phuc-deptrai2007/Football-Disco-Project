using UnityEngine;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Giữ tương thích GUID với Ball.prefab; phản hồi âm thanh và VFX va chạm thực tế do MatchEventBus (Core -> Presentation) điều phối.
    /// </summary>
    public class BallCollisionFeedback : MonoBehaviour
    {
        private void Awake()
        {
            enabled = false;
        }
    }
}
