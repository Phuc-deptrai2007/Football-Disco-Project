using UnityEngine;
using TMPro;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Adapter hiển thị Nút cầu thủ hình tròn hoàn hảo kiểu HaxBall / Disco Soccer:
    /// - MỌI cầu thủ trên sân đều là hình tròn đều 100% cùng kích thước (UniformWorldDiameter = 0.68m = 2 * Radius).
    /// - In số áo sắc nét ngay tâm đĩa (#7 cho người chơi, #10, #2, #18, #8, #3 cho các cầu thủ trên sân).
    /// - Tự động hiện chữ "Mine!" phía trên đầu con Bot đang nhận vai trò tranh bóng (Chaser).
    /// </summary>
    public class DiscView : MonoBehaviour
    {
        private const float UniformWorldDiameter = 0.68f;

        [Header("Tham chiếu cũ từ Prefab (tự động tắt)")]
        [SerializeField] private Transform facingIndicator;

        private SpriteRenderer _spriteRenderer;
        private SpriteRenderer _selectionRing;
        private TextMeshPro _jerseyLabel;
        private TextMeshPro _mineLabel;
        private TextMeshPro _emoteLabel;
        private float _emoteTimer;
        private Rigidbody2D _rb;
        private PlayerDisc _disc;
        private bool _isSelectedHuman;
        private float _baseSpriteDiameter = 2.1333f;

        public PlayerDisc Model => _disc;
        public bool IsSelectedHuman => _isSelectedHuman;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _rb = GetComponent<Rigidbody2D>();
            if (_rb != null)
            {
                _rb.bodyType = RigidbodyType2D.Kinematic;
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }

            // Ẩn vĩnh viễn mọi sprite con cũ từ Prefab gốc
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform ch = transform.GetChild(i);
                if (ch != null && ch.name != "ActiveSelectionRing" && ch.name != "JerseyNumberLabel" && ch.name != "MineCalloutLabel" && ch.name != "EmoteCalloutLabel")
                {
                    ch.gameObject.SetActive(false);
                }
            }
            if (facingIndicator != null && facingIndicator.name != "ActiveSelectionRing")
            {
                facingIndicator.gameObject.SetActive(false);
            }

            transform.rotation = Quaternion.identity;
            EnsureSelectionRing();
            EnsureWorldLabels();
        }

        public void BindModel(PlayerDisc model, bool isSelectedHuman = false)
        {
            _disc = model;
            if (_disc == null) return;

            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            // Tất cả cầu thủ trong đội dùng chung áo tròn đồng bộ (không cố định áo thủ môn chết 1 chỗ)
            Sprite roleSprite = ResourceSpriteCatalog.LoadDiscSprite(_disc.Team == Team.Blue, _disc.RoleTag);
            if (_spriteRenderer != null && roleSprite != null)
            {
                _spriteRenderer.sprite = roleSprite;
                _spriteRenderer.sortingOrder = 5;
                if (roleSprite.bounds.size.x > 0.05f)
                {
                    _baseSpriteDiameter = roleSprite.bounds.size.x;
                }
            }

            transform.rotation = Quaternion.identity;
            EnsureWorldLabels();
            if (_jerseyLabel != null)
            {
                _jerseyLabel.text = _disc.JerseyNumber.ToString();
            }

            ApplyUniformScale();
            SetSelectedHuman(isSelectedHuman);
            SyncFromModel();
        }

        public void SetSelectedHuman(bool selected)
        {
            _isSelectedHuman = selected;
            EnsureSelectionRing();
            if (_selectionRing != null)
            {
                _selectionRing.enabled = selected;
                Sprite markerSp = ResourceSpriteCatalog.LoadAimRingSprite();
                if (markerSp != null)
                {
                    _selectionRing.sprite = markerSp;
                    float markerW = Mathf.Max(0.1f, markerSp.bounds.size.x);
                    float ringLocalScale = (_baseSpriteDiameter * 1.06f) / markerW;
                    _selectionRing.transform.localScale = new Vector3(ringLocalScale, ringLocalScale, 1f);
                }
                _selectionRing.color = (_disc != null && _disc.Team == Team.Red)
                    ? new Color(1f, 0.80f, 0.75f, 0.88f)
                    : new Color(0.85f, 0.96f, 1f, 0.92f);
            }
        }

        public void SyncFromModel()
        {
            if (_disc == null) return;
            Vector3 worldPos = new Vector3(_disc.Position.X, _disc.Position.Y, 0f);
            transform.SetPositionAndRotation(worldPos, Quaternion.identity);
            if (_rb != null)
            {
                _rb.position = new Vector2(_disc.Position.X, _disc.Position.Y);
                _rb.rotation = 0f;
            }

            ApplyUniformScale();
            UpdateBuffRingVisual();

            if (_mineLabel != null)
            {
                bool showMine = _disc.IsCallingMine;
                if (_mineLabel.gameObject.activeSelf != showMine)
                {
                    _mineLabel.gameObject.SetActive(showMine);
                }
            }
        }

        private void UpdateBuffRingVisual()
        {
            if (_selectionRing == null || _disc == null) return;
            bool hasBuff = _disc.HasActiveBuff;
            _selectionRing.enabled = _isSelectedHuman || hasBuff;
            if (!_selectionRing.enabled) return;

            float radiusRatio = Mathf.Max(1.0f, _disc.EffectiveRadius / Mathf.Max(0.1f, _disc.Radius));
            Sprite markerSp = _selectionRing.sprite;
            if (markerSp != null)
            {
                float markerW = Mathf.Max(0.1f, markerSp.bounds.size.x);
                float ringLocalScale = (_baseSpriteDiameter * 1.06f * radiusRatio) / markerW;
                _selectionRing.transform.localScale = new Vector3(ringLocalScale, ringLocalScale, 1f);
            }

            if (hasBuff)
            {
                _selectionRing.color = new Color(0.45f, 0.96f, 1f, 0.92f);
            }
            else
            {
                _selectionRing.color = _disc.Team == Team.Red
                    ? new Color(1f, 0.80f, 0.75f, 0.88f)
                    : new Color(0.85f, 0.96f, 1f, 0.92f);
            }
        }

        private void Update()
        {
            if (_emoteTimer > 0f)
            {
                _emoteTimer -= Time.unscaledDeltaTime;
                if (_emoteTimer <= 0f && _emoteLabel != null)
                {
                    _emoteLabel.gameObject.SetActive(false);
                }
            }
        }

        public void ShowEmote(string text, float duration = 1.6f)
        {
            EnsureWorldLabels();
            if (_emoteLabel == null || string.IsNullOrWhiteSpace(text)) return;
            _emoteLabel.text = text;
            _emoteLabel.gameObject.SetActive(true);
            _emoteTimer = Mathf.Max(0.4f, duration);
        }

        public void ResetFacingForKickoff()
        {
            transform.rotation = Quaternion.identity;
        }

        private void ApplyUniformScale()
        {
            float canvasScale = (UniformWorldDiameter * 1.24f) / Mathf.Max(0.1f, _baseSpriteDiameter);
            transform.localScale = new Vector3(canvasScale, canvasScale, 1f);

            float invScale = 1f / Mathf.Max(0.05f, canvasScale);
            if (_jerseyLabel != null)
            {
                _jerseyLabel.transform.localScale = new Vector3(invScale, invScale, 1f);
                _jerseyLabel.transform.localPosition = new Vector3(0f, 0.01f, -0.02f);
            }
            if (_mineLabel != null)
            {
                _mineLabel.transform.localScale = new Vector3(invScale, invScale, 1f);
                // Hiện chữ "Mine!" cố định ngay phía trên đầu đĩa (cao hơn tâm 0.54m theo đơn vị thế giới)
                _mineLabel.transform.localPosition = new Vector3(0f, 0.54f * invScale, -0.03f);
            }
            if (_emoteLabel != null)
            {
                _emoteLabel.transform.localScale = new Vector3(invScale, invScale, 1f);
                _emoteLabel.transform.localPosition = new Vector3(0f, 0.86f * invScale, -0.04f);
            }
        }

        public void ResetDisc(ISkillStrategy skill = null)
        {
            if (_disc == null) _disc = new PlayerDisc(skill ?? new ScreamerSkill(1.0f));
            else if (skill != null) _disc.SetSkill(skill);
            _disc.ResetState();
            SyncFromModel();
        }

        public void RestoreDisc(float stamina, float cooldownRemaining, ISkillStrategy skill = null)
        {
            if (_disc == null) _disc = new PlayerDisc(skill ?? new ScreamerSkill(1.0f));
            else if (skill != null) _disc.SetSkill(skill);
            _disc.RestoreState(stamina, cooldownRemaining);
            SyncFromModel();
        }

        private void EnsureSelectionRing()
        {
            if (_selectionRing != null) return;
            Transform existing = transform.Find("ActiveSelectionRing");
            GameObject ringGo = existing != null ? existing.gameObject : new GameObject("ActiveSelectionRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = Vector3.zero;
            ringGo.transform.localRotation = Quaternion.identity;
            ringGo.transform.localScale = Vector3.one;

            _selectionRing = ringGo.GetComponent<SpriteRenderer>();
            if (_selectionRing == null) _selectionRing = ringGo.AddComponent<SpriteRenderer>();
            Sprite ringSp = ResourceSpriteCatalog.LoadAimRingSprite();
            if (ringSp != null)
            {
                _selectionRing.sprite = ringSp;
                float markerW = Mathf.Max(0.1f, ringSp.bounds.size.x);
                float ringLocalScale = (_baseSpriteDiameter * 1.06f) / markerW;
                ringGo.transform.localScale = new Vector3(ringLocalScale, ringLocalScale, 1f);
            }
            _selectionRing.sortingOrder = 4;
            _selectionRing.enabled = _isSelectedHuman;
        }

        private void EnsureWorldLabels()
        {
            TMP_FontAsset font = VietnameseFontHelper.GetFont();

            if (_jerseyLabel == null)
            {
                Transform existingJ = transform.Find("JerseyNumberLabel");
                GameObject jGo = existingJ != null ? existingJ.gameObject : new GameObject("JerseyNumberLabel");
                jGo.transform.SetParent(transform, false);
                _jerseyLabel = jGo.GetComponent<TextMeshPro>();
                if (_jerseyLabel == null) _jerseyLabel = jGo.AddComponent<TextMeshPro>();
                if (font != null) _jerseyLabel.font = font;
                _jerseyLabel.fontSize = 2.75f;
                _jerseyLabel.fontStyle = FontStyles.Bold;
                _jerseyLabel.alignment = TextAlignmentOptions.Center;
                _jerseyLabel.color = new Color(0.98f, 0.99f, 1f, 0.96f);
                _jerseyLabel.textWrappingMode = TextWrappingModes.NoWrap;
                _jerseyLabel.rectTransform.sizeDelta = new Vector2(1.2f, 0.8f);
                _jerseyLabel.sortingOrder = 6;
            }

            if (_mineLabel == null)
            {
                Transform existingM = transform.Find("MineCalloutLabel");
                GameObject mGo = existingM != null ? existingM.gameObject : new GameObject("MineCalloutLabel");
                mGo.transform.SetParent(transform, false);
                _mineLabel = mGo.GetComponent<TextMeshPro>();
                if (_mineLabel == null) _mineLabel = mGo.AddComponent<TextMeshPro>();
                if (font != null) _mineLabel.font = font;
                _mineLabel.text = "Mine!";
                _mineLabel.fontSize = 2.35f;
                _mineLabel.fontStyle = FontStyles.Bold;
                _mineLabel.alignment = TextAlignmentOptions.Center;
                _mineLabel.color = new Color(1f, 0.95f, 0.35f, 0.98f);
                _mineLabel.outlineWidth = 0.22f;
                _mineLabel.outlineColor = new Color32(15, 20, 30, 240);
                _mineLabel.textWrappingMode = TextWrappingModes.NoWrap;
                _mineLabel.rectTransform.sizeDelta = new Vector2(2.2f, 0.7f);
                _mineLabel.sortingOrder = 8;
                mGo.SetActive(false);
            }

            if (_emoteLabel == null)
            {
                Transform existingE = transform.Find("EmoteCalloutLabel");
                GameObject eGo = existingE != null ? existingE.gameObject : new GameObject("EmoteCalloutLabel");
                eGo.transform.SetParent(transform, false);
                _emoteLabel = eGo.GetComponent<TextMeshPro>();
                if (_emoteLabel == null) _emoteLabel = eGo.AddComponent<TextMeshPro>();
                if (font != null) _emoteLabel.font = font;
                _emoteLabel.fontSize = 2.45f;
                _emoteLabel.fontStyle = FontStyles.Bold;
                _emoteLabel.alignment = TextAlignmentOptions.Center;
                _emoteLabel.color = new Color(0.84f, 1.0f, 0.08f, 1.0f);
                _emoteLabel.outlineWidth = 0.24f;
                _emoteLabel.outlineColor = new Color32(10, 16, 30, 245);
                _emoteLabel.textWrappingMode = TextWrappingModes.NoWrap;
                _emoteLabel.rectTransform.sizeDelta = new Vector2(3.2f, 0.8f);
                _emoteLabel.sortingOrder = 9;
                eGo.SetActive(false);
            }
        }
    }
}
