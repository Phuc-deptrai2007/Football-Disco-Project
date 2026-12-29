using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Giữ tương thích với component HudController gắn sẵn trên Canvas của MatchScene.
    /// LƯU Ý QUAN TRỌNG: Tuyệt đối KHÔNG gọi gameObject.SetActive(false) tại đây vì trên MatchScene,
    /// HudController nằm trực tiếp trên root Canvas cùng với UIFlowManager! Chỉ tắt riêng component này.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button replayButton;

        public bool HasLegacyBindings =>
            scoreText != null || timerText != null || statusText != null || pauseButton != null || replayButton != null;

        private void Awake()
        {
            // Chỉ vô hiệu hóa script HudController cũ, giữ nguyên Canvas luôn Active cho UIFlowManager hoạt động
            enabled = false;
        }
    }
}
