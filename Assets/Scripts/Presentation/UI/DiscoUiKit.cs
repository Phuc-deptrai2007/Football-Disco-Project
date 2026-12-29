using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;
using DiscoFootball.Core.Domain;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation.UI
{
    /// <summary>
    /// [Hệ thống Thiết kế UI Dark Navy + Neon Lime dùng chung (DRY)]
    /// Cung cấp bảng màu chuẩn theo 5 màn hình thiết kế Disco Soccer và các thành phần bo tròn 9-slice sắc nét.
    /// </summary>
    public static class DiscoUiKit
    {
        public static readonly Color BgDark = new Color(0.035f, 0.055f, 0.106f, 0.96f);
        public static readonly Color PanelSurface = new Color(0.063f, 0.090f, 0.149f, 0.96f);
        public static readonly Color CardFill = new Color(0.086f, 0.122f, 0.196f, 0.92f);
        public static readonly Color CardFillDark = new Color(0.055f, 0.078f, 0.133f, 0.95f);
        public static readonly Color CardSelectedLime = new Color(0.125f, 0.180f, 0.095f, 0.96f);
        public static readonly Color NeonLime = new Color(0.847f, 1.000f, 0.000f, 1.00f);
        public static readonly Color DarkOnLime = new Color(0.043f, 0.067f, 0.118f, 1.00f);
        public static readonly Color BorderSubtle = new Color(0.184f, 0.243f, 0.365f, 0.90f);
        public static readonly Color AccentGold = new Color(0.980f, 0.800f, 0.082f, 1.00f);
        public static readonly Color AccentEmerald = new Color(0.290f, 0.871f, 0.502f, 1.00f);
        public static readonly Color AccentCyan = new Color(0.133f, 0.827f, 0.933f, 1.00f);
        public static readonly Color AccentMagenta = new Color(0.910f, 0.340f, 0.820f, 1.00f);
        public static readonly Color AccentBlue = new Color(0.220f, 0.540f, 0.940f, 1.00f);
        public static readonly Color AccentRed = new Color(0.920f, 0.280f, 0.340f, 1.00f);
        public static readonly Color TextPrimary = new Color(0.973f, 0.980f, 0.988f, 1.00f);
        public static readonly Color TextMuted = new Color(0.580f, 0.655f, 0.765f, 1.00f);

        private static readonly Vector4 CardSlice = new Vector4(24f, 24f, 24f, 24f);
        private static readonly Vector4 PillSlice = new Vector4(44f, 44f, 44f, 44f);

        public static Sprite RoundFill => ResourceSpriteCatalog.LoadDiscoUiSprite("UI_RoundRect_Fill", CardSlice);
        public static Sprite RoundBorder => ResourceSpriteCatalog.LoadDiscoUiSprite("UI_RoundRect_Border", CardSlice);
        public static Sprite PillFill => ResourceSpriteCatalog.LoadDiscoUiSprite("UI_Pill_Fill", PillSlice);
        public static Sprite PillBorder => ResourceSpriteCatalog.LoadDiscoUiSprite("UI_Pill_Border", PillSlice);
        public static Sprite KeycapBorder => ResourceSpriteCatalog.LoadDiscoUiSprite("UI_Keycap_Border", CardSlice);

        public static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static GameObject CreateFullOverlay(Transform parent, string name, Color bgColor, bool withBackdrop = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            var img = go.GetComponent<Image>();
            img.color = bgColor;

            if (withBackdrop)
            {
                Sprite bgSp = ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_TitleBackdrop");
                if (bgSp != null)
                {
                    var artGo = new GameObject("BackdropArt", typeof(RectTransform), typeof(Image));
                    artGo.transform.SetParent(go.transform, false);
                    StretchFull(artGo.GetComponent<RectTransform>());
                    var artImg = artGo.GetComponent<Image>();
                    artImg.sprite = bgSp;
                    artImg.preserveAspect = false;
                    artImg.color = new Color(1f, 1f, 1f, 0.24f);
                    artImg.raycastTarget = false;
                }
            }
            return go;
        }

        public static GameObject CreateRoundedBox(
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            Color fillColor,
            Color borderColor,
            out Image fillImage,
            out Image borderImage,
            bool isPill = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            fillImage = go.GetComponent<Image>();
            Sprite fillSp = isPill ? PillFill : RoundFill;
            if (fillSp != null)
            {
                fillImage.sprite = fillSp;
                fillImage.type = Image.Type.Sliced;
                fillImage.pixelsPerUnitMultiplier = 1f;
            }
            fillImage.color = fillColor;

            var borderGo = new GameObject("Border", typeof(RectTransform), typeof(Image));
            borderGo.transform.SetParent(go.transform, false);
            StretchFull(borderGo.GetComponent<RectTransform>());
            borderImage = borderGo.GetComponent<Image>();
            Sprite borderSp = isPill ? PillBorder : RoundBorder;
            if (borderSp != null)
            {
                borderImage.sprite = borderSp;
                borderImage.type = Image.Type.Sliced;
                borderImage.pixelsPerUnitMultiplier = 1f;
            }
            borderImage.color = borderColor;
            borderImage.raycastTarget = false;

            return go;
        }

        public static GameObject CreateRoundedBox(
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            Color fillColor,
            Color borderColor,
            bool isPill = false)
            => CreateRoundedBox(parent, name, pos, size, fillColor, borderColor, out _, out _, isPill);

        public static TMP_Text CreateLabel(
            Transform parent,
            string name,
            string text,
            Vector2 pos,
            Vector2 size,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = VietnameseFontHelper.GetFont();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreatePillButton(
            Transform parent,
            string name,
            string label,
            Vector2 pos,
            Vector2 size,
            Color fillColor,
            Color borderColor,
            Color textColor,
            float fontSize,
            UnityAction onClick,
            out Image fillImg,
            out Image borderImg,
            out TMP_Text labelTxt,
            bool fullPill = true)
        {
            GameObject go = CreateRoundedBox(parent, name, pos, size, fillColor, borderColor, out fillImg, out borderImg, isPill: fullPill);
            labelTxt = CreateLabel(go.transform, "Lbl", label, Vector2.zero, size - new Vector2(18f, 4f), fontSize, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = fillImg;
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);
            return btn;
        }

        public static Button CreatePillButton(
            Transform parent,
            string name,
            string label,
            Vector2 pos,
            Vector2 size,
            Color fillColor,
            Color borderColor,
            Color textColor,
            float fontSize,
            UnityAction onClick,
            bool fullPill = true)
            => CreatePillButton(parent, name, label, pos, size, fillColor, borderColor, textColor, fontSize, onClick, out _, out _, out _, fullPill);

        public static GameObject CreateBadge(
            Transform parent,
            string name,
            string text,
            Vector2 pos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            float fontSize = 15f)
        {
            GameObject go = CreateRoundedBox(parent, name, pos, size, bgColor, Color.clear, isPill: true);
            CreateLabel(go.transform, "Txt", text, Vector2.zero, size - new Vector2(12f, 2f), fontSize, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
            return go;
        }

        public static Image CreateImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, bool preserveAspect = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return img;
        }

        public static GameObject CreateTopMiniLogo(Transform parent, Vector2 pos)
        {
            Sprite logoSp = ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_Logo");
            var img = CreateImage(parent, "MiniDiscoLogo", logoSp, pos, new Vector2(128f, 54f), preserveAspect: true);
            return img.gameObject;
        }

        public static GameObject CreateKeycap(Transform parent, string keyText, Vector2 pos, Vector2 size)
        {
            var go = new GameObject($"Key_{keyText}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            Sprite kSp = KeycapBorder;
            if (kSp != null)
            {
                img.sprite = kSp;
                img.type = Image.Type.Sliced;
            }
            else
            {
                img.color = CardFillDark;
            }
            img.raycastTarget = false;
            CreateLabel(go.transform, "KeyLbl", keyText, Vector2.zero, size - new Vector2(8f, 2f), 17f, TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            return go;
        }

        public static Slider CreateCleanSlider(
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            float min,
            float max,
            float initialVal,
            UnityAction<float> onChanged)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Slider));
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            CreateRoundedBox(root.transform, "Background", Vector2.zero, new Vector2(size.x, 10f), CardFillDark, BorderSubtle, isPill: true);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            var fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = new Vector2(0f, 0.30f);
            fart.anchorMax = new Vector2(1f, 0.70f);
            fart.offsetMin = new Vector2(4f, 0f);
            fart.offsetMax = new Vector2(-4f, 0f);

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            var frt = fill.GetComponent<RectTransform>();
            StretchFull(frt);
            var fillImg = fill.GetComponent<Image>();
            if (PillFill != null) { fillImg.sprite = PillFill; fillImg.type = Image.Type.Sliced; }
            fillImg.color = NeonLime;

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(root.transform, false);
            StretchFull(handleArea.GetComponent<RectTransform>());

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var hrt = handle.GetComponent<RectTransform>();
            hrt.sizeDelta = new Vector2(22f, 22f);
            var hImg = handle.GetComponent<Image>();
            if (PillFill != null) { hImg.sprite = PillFill; hImg.type = Image.Type.Sliced; }
            hImg.color = TextPrimary;

            var slider = root.GetComponent<Slider>();
            slider.fillRect = frt;
            slider.handleRect = hrt;
            slider.targetGraphic = hImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(initialVal);
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        public static TMP_InputField CreateInputField(Transform parent, string name, string initialVal, Vector2 pos, Vector2 size)
        {
            GameObject go = CreateRoundedBox(parent, name, pos, size, CardFillDark, BorderSubtle, isPill: false);

            var viewport = new GameObject("TextArea", typeof(RectTransform));
            viewport.transform.SetParent(go.transform, false);
            var vrt = viewport.GetComponent<RectTransform>();
            StretchFull(vrt);
            vrt.offsetMin = new Vector2(8f, 2f);
            vrt.offsetMax = new Vector2(-8f, -2f);

            TMP_Text txt = CreateLabel(viewport.transform, "Text", initialVal, Vector2.zero, size - new Vector2(16f, 4f), 17f, TextPrimary, TextAlignmentOptions.Center);

            var input = go.AddComponent<TMP_InputField>();
            input.textViewport = vrt;
            input.textComponent = txt;
            input.SetTextWithoutNotify(initialVal);
            return input;
        }

        public sealed class NationTileRefs
        {
            public string NationId;
            public Image Fill;
            public Image Border;
            public GameObject CheckBadge;
            public TMP_Text NameLabel;
        }

        public static NationTileRefs CreateNationTile(
            Transform parent,
            NationInfo nation,
            Vector2 pos,
            Vector2 size,
            UnityAction onClick)
        {
            GameObject tile = CreateRoundedBox(parent, $"Nation_{nation.Id}", pos, size, CardFill, BorderSubtle, out Image fill, out Image border, isPill: false);

            Sprite flagSp = ResourceSpriteCatalog.LoadNationFlag(nation.Id);
            CreateImage(tile.transform, "Flag", flagSp, new Vector2(0f, 12f), new Vector2(74f, 50f), preserveAspect: true);

            TMP_Text lbl = CreateLabel(tile.transform, "Name", nation.DisplayName, new Vector2(0f, -31f), new Vector2(size.x - 10f, 24f), 15.5f, TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

            GameObject check = CreateRoundedBox(tile.transform, "CheckBadge", new Vector2(size.x * 0.5f - 18f, size.y * 0.5f - 18f), new Vector2(22f, 22f), NeonLime, Color.clear, isPill: true);
            CreateLabel(check.transform, "Tick", "v", Vector2.zero, new Vector2(20f, 20f), 13f, DarkOnLime, TextAlignmentOptions.Center, FontStyles.Bold);
            check.SetActive(false);

            var btn = tile.AddComponent<Button>();
            btn.targetGraphic = fill;
            btn.onClick.AddListener(onClick);

            return new NationTileRefs
            {
                NationId = nation.Id,
                Fill = fill,
                Border = border,
                CheckBadge = check,
                NameLabel = lbl
            };
        }

        public static void SetNationTileSelected(NationTileRefs tile, bool selected)
        {
            if (tile == null) return;
            tile.Fill.color = selected ? CardSelectedLime : CardFill;
            tile.Border.color = selected ? NeonLime : BorderSubtle;
            if (tile.CheckBadge != null) tile.CheckBadge.SetActive(selected);
            if (tile.NameLabel != null) tile.NameLabel.color = selected ? NeonLime : TextPrimary;
        }
    }
}
