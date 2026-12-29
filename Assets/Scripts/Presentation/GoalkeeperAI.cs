using UnityEngine;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Giữ tương thích prefab/scene; hành vi AI thực tế do tầng Core (NewtonInterceptSolver / PotentialFieldPlanner) điều khiển.
    /// </summary>
    public class GoalkeeperAI : MonoBehaviour
    {
        [SerializeField] private Transform ballTransform;
        [SerializeField] private float homeX = 6.5f;
        [SerializeField] private float minY = -1.5f;
        [SerializeField] private float maxY = 1.5f;
        [SerializeField] private float moveSpeed = 5.5f;

        public Vector2 HomeBounds => new Vector2(homeX, Mathf.Clamp(ballTransform != null ? ballTransform.position.y : 0f, minY, maxY) * moveSpeed);

        private void Awake()
        {
            enabled = false;
        }
    }
}
