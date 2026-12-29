using UnityEngine;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Infrastructure
{
    /// <summary>
    /// Bộ chuyển đổi đầu vào cài đặt IPlayerInput (DIP):
    /// - Người chơi 1 (Đội Xanh): WASD di chuyển, giữ Space tụ lực sút, E dùng Skill, Tab/Q đổi cầu thủ.
    /// - Người chơi 2 (Đội Đỏ khi bật Local PvP): Phím Mũi tên di chuyển, Enter/RightShift sút, RightCtrl/Slash dùng Skill, RightAlt đổi cầu thủ.
    /// </summary>
    public class UnityInputAdapter : MonoBehaviour, IPlayerInput
    {
        [SerializeField] private int playerIndex = 1;
        [SerializeField] private float maxChargeTime = 1.0f;

        public int PlayerIndex
        {
            get => playerIndex;
            set => playerIndex = Mathf.Clamp(value, 1, 2);
        }

        public Vector2 MoveInput { get; private set; }
        public Vector2D MoveDirection => new Vector2D(MoveInput.x, MoveInput.y);
        public float ChargeRatio { get; private set; }
        public bool KickReleased { get; private set; }
        public bool PassPressed { get; private set; }
        public bool SkillPressed { get; private set; }
        public bool EmojiPressed { get; private set; }
        public bool SwitchDiscPressed { get; private set; }

        private float _chargeTimer;
        private bool _isCharging;

        private void Update()
        {
            if (playerIndex == 1)
                ReadPlayerOneKeyboard();
            else
                ReadPlayerTwoKeyboard();
        }

        private void ReadPlayerOneKeyboard()
        {
            float x = 0f;
            float y = 0f;
            if (Input.GetKey(KeyCode.A)) x -= 1f;
            if (Input.GetKey(KeyCode.D)) x += 1f;
            if (Input.GetKey(KeyCode.S)) y -= 1f;
            if (Input.GetKey(KeyCode.W)) y += 1f;
            MoveInput = new Vector2(x, y).normalized;

            KickReleased = false;
            PassPressed = Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.I);
            SkillPressed = Input.GetKeyDown(KeyCode.E);
            EmojiPressed = Input.GetKeyDown(KeyCode.T);
            SwitchDiscPressed = Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Q);

            UpdateKickCharge(KeyCode.Space);
        }

        private void ReadPlayerTwoKeyboard()
        {
            float x = 0f;
            float y = 0f;
            if (Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.UpArrow)) y += 1f;
            MoveInput = new Vector2(x, y).normalized;

            KickReleased = false;
            PassPressed = Input.GetKeyDown(KeyCode.RightBracket);
            SkillPressed = Input.GetKeyDown(KeyCode.RightControl) || Input.GetKeyDown(KeyCode.Slash);
            EmojiPressed = Input.GetKeyDown(KeyCode.Quote);
            SwitchDiscPressed = Input.GetKeyDown(KeyCode.RightAlt) || Input.GetKeyDown(KeyCode.Period);

            UpdateKickCharge(KeyCode.Return, KeyCode.RightShift);
        }

        private void UpdateKickCharge(KeyCode primaryKey, KeyCode altKey = KeyCode.None)
        {
            bool down = Input.GetKeyDown(primaryKey) || (altKey != KeyCode.None && Input.GetKeyDown(altKey));
            bool held = Input.GetKey(primaryKey) || (altKey != KeyCode.None && Input.GetKey(altKey));
            bool up = Input.GetKeyUp(primaryKey) || (altKey != KeyCode.None && Input.GetKeyUp(altKey));

            if (down)
            {
                _isCharging = true;
                _chargeTimer = 0f;
            }

            if (_isCharging && held)
            {
                _chargeTimer = Mathf.Min(_chargeTimer + Time.deltaTime, maxChargeTime);
                ChargeRatio = _chargeTimer / maxChargeTime;
            }

            if (_isCharging && up)
            {
                _isCharging = false;
                KickReleased = true;
            }
        }

        public void ConsumeCharge()
        {
            ChargeRatio = 0f;
            _chargeTimer = 0f;
            _isCharging = false;
        }
    }
}
