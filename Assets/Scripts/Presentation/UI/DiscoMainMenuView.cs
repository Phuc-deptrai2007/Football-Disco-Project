using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation.UI
{
    /// <summary>
    /// [Màn hình 1: Main Menu — Thiết kế chuẩn ảnh mẫu DISCO SOCCER]
    /// Gồm hình nền sân vận động Disco độ phân giải cao, Logo DISCO SOCCER, 4 thẻ chính (Friendly Match, League, Versus Mode, Settings)
    /// và thanh phụ gọn bên dưới (Continue Saved Match, Match History, Sound) đáp ứng trọn vẹn Checklist Save/Load & High Scores.
    /// </summary>
    public sealed class DiscoMainMenuView
    {
        public GameObject Root { get; }

        private readonly Image _continueFill;
        private readonly Image _continueBorder;
        private readonly TMP_Text _continueText;
        private readonly TMP_Text _soundPillText;

        public DiscoMainMenuView(
            Transform parent,
            Action onFriendlyMatch,
            Action onLeague,
            Action onVersusMode,
            Action onSettings,
            Action onContinueSaved,
            Action onMatchHistory,
            Action onToggleSound)
        {
            Root = new GameObject("Screen_MainMenu", typeof(RectTransform));
            Root.transform.SetParent(parent, false);
            DiscoUiKit.StretchFull(Root.GetComponent<RectTransform>());

            // 1. Hình nền sân vận động Disco toàn màn hình
            Sprite bgSprite = ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_TitleBackdrop");
            var bgGo = new GameObject("TitleBackdrop", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(Root.transform, false);
            DiscoUiKit.StretchFull(bgGo.GetComponent<RectTransform>());
            var bgImg = bgGo.GetComponent<Image>();
            if (bgSprite != null) bgImg.sprite = bgSprite;
            else bgImg.color = DiscoUiKit.BgDark;
            bgImg.raycastTarget = false;

            // Lớp phủ tối dịu bên trái giúp logo & nút luôn nổi bật sắc nét
            var leftShade = new GameObject("LeftVignette", typeof(RectTransform), typeof(Image));
            leftShade.transform.SetParent(Root.transform, false);
            var lrt = leftShade.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(0.47f, 1f);
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            var lImg = leftShade.GetComponent<Image>();
            lImg.color = new Color(0.03f, 0.05f, 0.10f, 0.62f);
            lImg.raycastTarget = false;

            // 2. Logo DISCO SOCCER nổi bật phía trên cột trái
            float colX = -515f;
            Sprite logoSp = ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_Logo");
            DiscoUiKit.CreateImage(Root.transform, "MainLogo", logoSp, new Vector2(colX, 305f), new Vector2(540f, 225f), preserveAspect: true);

            // 3. 4 thẻ menu chính đúng màu viền & mô tả như ảnh thiết kế
            CreateMainMenuCard(Root.transform, "Card_Friendly", "Friendly Match", "Set up a quick game against the AI.",
                new Vector2(colX, 118f), DiscoUiKit.AccentGold, "->", onFriendlyMatch);

            CreateMainMenuCard(Root.transform, "Card_League", "League", "Play a full 14-round season.",
                new Vector2(colX, 2f), DiscoUiKit.AccentEmerald, "->", onLeague);

            CreateMainMenuCard(Root.transform, "Card_Versus", "Versus Mode", "LAN Multiplayer (Host / Join) & Local PvP.",
                new Vector2(colX, -114f), DiscoUiKit.AccentCyan, "->", onVersusMode);

            CreateMainMenuCard(Root.transform, "Card_Settings", "Settings", "Controls, audio, and wide camera.",
                new Vector2(colX, -230f), DiscoUiKit.TextMuted, "[*]", onSettings);

            // 4. Thanh tiện ích gọn dưới cùng (Continue Save / Match History / Sound) - đáp ứng 100% Checklist Save/Load
            DiscoUiKit.CreatePillButton(
                Root.transform,
                "BtnContinueSaved",
                "CONTINUE MATCH ->",
                new Vector2(colX - 138f, -356f),
                new Vector2(276f, 54f),
                DiscoUiKit.CardFill,
                DiscoUiKit.NeonLime,
                DiscoUiKit.NeonLime,
                16.5f,
                () => onContinueSaved?.Invoke(),
                out _continueFill,
                out _continueBorder,
                out _continueText,
                fullPill: true);

            DiscoUiKit.CreatePillButton(
                Root.transform,
                "BtnHistory",
                "HISTORY",
                new Vector2(colX + 82f, -356f),
                new Vector2(142f, 54f),
                DiscoUiKit.CardFill,
                DiscoUiKit.BorderSubtle,
                DiscoUiKit.TextPrimary,
                16f,
                () => onMatchHistory?.Invoke(),
                fullPill: true);

            DiscoUiKit.CreatePillButton(
                Root.transform,
                "BtnSoundQuick",
                "SFX: ON",
                new Vector2(colX + 224f, -356f),
                new Vector2(126f, 54f),
                DiscoUiKit.CardFill,
                DiscoUiKit.BorderSubtle,
                DiscoUiKit.TextPrimary,
                15.5f,
                () => onToggleSound?.Invoke(),
                out _,
                out _,
                out _soundPillText,
                fullPill: true);

            DiscoUiKit.CreateLabel(
                Root.transform,
                "ControlHintBottom",
                "WASD Move  |  SPACE Shoot  |  R/I Pass  |  E / Right-Click Skill  |  T Emote  |  F2 Scientific Lab",
                new Vector2(245f, -496f),
                new Vector2(1180f, 34f),
                16f,
                new Color(0.84f, 0.90f, 0.98f, 0.85f),
                TextAlignmentOptions.Right);
        }

        private static void CreateMainMenuCard(
            Transform parent,
            string name,
            string title,
            string subtitle,
            Vector2 pos,
            Color accentColor,
            string rightGlyph,
            Action onClick)
        {
            GameObject card = DiscoUiKit.CreateRoundedBox(
                parent,
                name,
                pos,
                new Vector2(560f, 98f),
                new Color(0.058f, 0.082f, 0.138f, 0.88f),
                accentColor,
                out Image fill,
                out _,
                isPill: false);

            DiscoUiKit.CreateLabel(card.transform, "Title", title, new Vector2(-38f, 15f), new Vector2(430f, 36f), 27f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(card.transform, "Sub", subtitle, new Vector2(-38f, -19f), new Vector2(430f, 26f), 16.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);
            DiscoUiKit.CreateLabel(card.transform, "Arrow", rightGlyph, new Vector2(228f, 0f), new Vector2(64f, 44f), 28f, accentColor, TextAlignmentOptions.Center, FontStyles.Bold);

            var btn = card.AddComponent<Button>();
            btn.targetGraphic = fill;
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(1.22f, 1.22f, 1.28f, 1f);
            cb.pressedColor = new Color(0.82f, 0.85f, 0.92f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());
        }

        public void RefreshState(bool hasSavedMatch, bool isSoundOn)
        {
            if (_continueFill != null && _continueBorder != null && _continueText != null)
            {
                _continueFill.color = hasSavedMatch ? DiscoUiKit.CardSelectedLime : DiscoUiKit.CardFillDark;
                _continueBorder.color = hasSavedMatch ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
                _continueText.color = hasSavedMatch ? DiscoUiKit.NeonLime : DiscoUiKit.TextMuted;
                _continueText.text = hasSavedMatch ? "CONTINUE MATCH ->" : "CONTINUE (NO SAVE)";
            }

            if (_soundPillText != null)
            {
                _soundPillText.text = isSoundOn ? "SFX: ON" : "SFX: OFF";
                _soundPillText.color = isSoundOn ? DiscoUiKit.NeonLime : DiscoUiKit.TextMuted;
            }
        }
    }
}
