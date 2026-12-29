using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DiscoFootball.Presentation.UI
{
    /// <summary>
    /// [Màn hình 5: Settings — Bám sát 100% ảnh mẫu DISCO SOCCER]
    /// - Card 1: Game sound (ON / OFF + tinh chỉnh BGM/SFX trượt mượt)
    /// - Card 2: Wide camera (ON / OFF - thay đổi góc nhìn Camera thật)
    /// - Card 3: ? CONTROLS (hiển thị chính xác toàn bộ phím đang hoạt động: WASD, SPACE, R/I, E/RMB, T, TAB/Q, P/ESC, F2)
    /// - Tự động lưu thay đổi (Changes are saved automatically).
    /// </summary>
    public sealed class DiscoSettingsView
    {
        public GameObject Root { get; }

        private readonly Image _soundCardBorder;
        private readonly Image _soundOnFill, _soundOffFill;
        private readonly TMP_Text _soundOnTxt, _soundOffTxt;
        private readonly Slider _bgmSlider, _sfxSlider;
        private readonly TMP_Text _bgmPctTxt, _sfxPctTxt;

        private readonly Image _camCardBorder;
        private readonly Image _camOnFill, _camOffFill;
        private readonly TMP_Text _camOnTxt, _camOffTxt;

        public DiscoSettingsView(
            Transform parent,
            Action onBackToMenu,
            Action<bool> onSoundToggle,
            Action<float> onBgmVolume,
            Action<float> onSfxVolume,
            Action<bool> onWideCameraToggle,
            Action playClick)
        {
            Root = DiscoUiKit.CreateFullOverlay(parent, "Screen_Settings", DiscoUiKit.BgDark, withBackdrop: true);
            GameObject card = DiscoUiKit.CreateRoundedBox(Root.transform, "SettingsBoard", Vector2.zero, new Vector2(1790f, 990f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle);

            // Top Nav Bar
            DiscoUiKit.CreatePillButton(card.transform, "BtnMainMenu", "<- MAIN MENU", new Vector2(-775f, 444f), new Vector2(175f, 46f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () => { playClick?.Invoke(); onBackToMenu?.Invoke(); });
            DiscoUiKit.CreateBadge(card.transform, "BadgePref", "PREFERENCES", new Vector2(650f, 444f), new Vector2(168f, 38f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15f);
            DiscoUiKit.CreateTopMiniLogo(card.transform, new Vector2(810f, 444f));

            DiscoUiKit.CreateLabel(card.transform, "Title", "SETTINGS", new Vector2(-545f, 366f), new Vector2(640f, 58f), 48f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(card.transform, "Sub", "Make the arena feel right for you.", new Vector2(-545f, 322f), new Vector2(640f, 30f), 18f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

            // Card 1: Game sound (ON/OFF + fine BGM/SFX sliders)
            GameObject soundCard = DiscoUiKit.CreateRoundedBox(card.transform, "Card_GameSound", new Vector2(0f, 206f), new Vector2(1690f, 142f), DiscoUiKit.CardFill, DiscoUiKit.NeonLime, out _, out _soundCardBorder, isPill: false);
            DiscoUiKit.CreateLabel(soundCard.transform, "LblSound", "Game sound", new Vector2(-620f, 32f), new Vector2(360f, 32f), 23f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(soundCard.transform, "SubSound", "Match effects, crowd whistle, and background music.", new Vector2(-520f, 2f), new Vector2(560f, 26f), 16.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

            // ON / OFF segmented pill on right
            GameObject soundSwitch = DiscoUiKit.CreateRoundedBox(soundCard.transform, "SoundSwitchBg", new Vector2(665f, 18f), new Vector2(276f, 56f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, isPill: false);
            DiscoUiKit.CreatePillButton(soundSwitch.transform, "BtnSoundOn", "ON", new Vector2(-66f, 0f), new Vector2(130f, 44f), DiscoUiKit.NeonLime, Color.clear, DiscoUiKit.DarkOnLime, 18f, () => { playClick?.Invoke(); onSoundToggle?.Invoke(true); }, out _soundOnFill, out _, out _soundOnTxt, fullPill: false);
            DiscoUiKit.CreatePillButton(soundSwitch.transform, "BtnSoundOff", "OFF", new Vector2(66f, 0f), new Vector2(130f, 44f), Color.clear, Color.clear, DiscoUiKit.TextMuted, 18f, () => { onSoundToggle?.Invoke(false); }, out _soundOffFill, out _, out _soundOffTxt, fullPill: false);

            // Compact BGM / SFX volume sliders neatly inside the bottom of Game Sound card
            _bgmPctTxt = DiscoUiKit.CreateLabel(soundCard.transform, "BgmLbl", "BGM: 65%", new Vector2(-735f, -40f), new Vector2(130f, 26f), 15.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            _bgmSlider = DiscoUiKit.CreateCleanSlider(soundCard.transform, "SliderBgm", new Vector2(-540f, -40f), new Vector2(240f, 24f), 0f, 1f, 0.65f, v =>
            {
                onBgmVolume?.Invoke(v);
                if (_bgmPctTxt != null) _bgmPctTxt.text = $"BGM: {Mathf.RoundToInt(v * 100f)}%";
            });

            _sfxPctTxt = DiscoUiKit.CreateLabel(soundCard.transform, "SfxLbl", "SFX: 85%", new Vector2(-280f, -40f), new Vector2(130f, 26f), 15.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            _sfxSlider = DiscoUiKit.CreateCleanSlider(soundCard.transform, "SliderSfx", new Vector2(-85f, -40f), new Vector2(240f, 24f), 0f, 1f, 0.85f, v =>
            {
                onSfxVolume?.Invoke(v);
                if (_sfxPctTxt != null) _sfxPctTxt.text = $"SFX: {Mathf.RoundToInt(v * 100f)}%";
            });

            // Card 2: Wide camera (ON / OFF)
            GameObject camCard = DiscoUiKit.CreateRoundedBox(card.transform, "Card_WideCam", new Vector2(0f, 64f), new Vector2(1690f, 108f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, out _, out _camCardBorder, isPill: false);
            DiscoUiKit.CreateLabel(camCard.transform, "LblCam", "Wide camera", new Vector2(-620f, 16f), new Vector2(360f, 32f), 23f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(camCard.transform, "SubCam", "Show more of the pitch during play.", new Vector2(-520f, -16f), new Vector2(560f, 26f), 16.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

            GameObject camSwitch = DiscoUiKit.CreateRoundedBox(camCard.transform, "CamSwitchBg", new Vector2(665f, 0f), new Vector2(276f, 56f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, isPill: false);
            DiscoUiKit.CreatePillButton(camSwitch.transform, "BtnCamOn", "ON", new Vector2(-66f, 0f), new Vector2(130f, 44f), Color.clear, Color.clear, DiscoUiKit.TextMuted, 18f, () => { playClick?.Invoke(); onWideCameraToggle?.Invoke(true); }, out _camOnFill, out _, out _camOnTxt, fullPill: false);
            DiscoUiKit.CreatePillButton(camSwitch.transform, "BtnCamOff", "OFF", new Vector2(66f, 0f), new Vector2(130f, 44f), DiscoUiKit.CardFill, Color.clear, DiscoUiKit.TextPrimary, 18f, () => { playClick?.Invoke(); onWideCameraToggle?.Invoke(false); }, out _camOffFill, out _, out _camOffTxt, fullPill: false);

            // Card 3: ? CONTROLS (Exact keycap layout matching all live working controls)
            GameObject ctrlCard = DiscoUiKit.CreateRoundedBox(card.transform, "Card_Controls", new Vector2(0f, -186f), new Vector2(1690f, 356f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, isPill: false);
            DiscoUiKit.CreateLabel(ctrlCard.transform, "CtrlHdr", "?  CONTROLS", new Vector2(-620f, 144f), new Vector2(360f, 28f), 17f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(ctrlCard.transform, "CtrlRight", "KEYBOARD & MOUSE", new Vector2(640f, 144f), new Vector2(320f, 28f), 15.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Right, FontStyles.Bold);

            // Left column of Controls
            float leftKeyX = -705f;
            float leftDescX = -320f;

            // Row 1: W A S D
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "W", new Vector2(leftKeyX - 78f, 92f), new Vector2(46f, 42f));
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "A", new Vector2(leftKeyX - 26f, 92f), new Vector2(46f, 42f));
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "S", new Vector2(leftKeyX + 26f, 92f), new Vector2(46f, 42f));
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "D", new Vector2(leftKeyX + 78f, 92f), new Vector2(46f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescMove", "Move your disc (or drag-flick with Left Mouse)", new Vector2(leftDescX, 92f), new Vector2(520f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            // Row 2: SPACE
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "SPACE", new Vector2(leftKeyX, 34f), new Vector2(202f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescShoot", "Shoot - hold to charge a stronger shot", new Vector2(leftDescX, 34f), new Vector2(520f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            // Row 3: R / I
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "R / I", new Vector2(leftKeyX, -24f), new Vector2(202f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescPass", "Pass to an open teammate", new Vector2(leftDescX, -24f), new Vector2(520f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            // Row 4: E / RMB
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "E / RMB", new Vector2(leftKeyX, -82f), new Vector2(202f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescSkill", "Activate Tactical Skill (4 Skills)", new Vector2(leftDescX, -82f), new Vector2(520f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            // Row 5: T
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "T", new Vector2(leftKeyX, -140f), new Vector2(202f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescEmoji", "Send a quick emote above your disc", new Vector2(leftDescX, -140f), new Vector2(520f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            // Right column of Controls (Switch Disc, Pause, Scientific Lab)
            float rightKeyX = 165f;
            float rightDescX = 520f;
            DiscoUiKit.CreateKeycap(ctrlCard.transform, "TAB / Q", new Vector2(rightKeyX, 92f), new Vector2(180f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescSwitch", "Switch active player disc", new Vector2(rightDescX, 92f), new Vector2(460f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            DiscoUiKit.CreateKeycap(ctrlCard.transform, "P / ESC", new Vector2(rightKeyX, 34f), new Vector2(180f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescPause", "Pause the match", new Vector2(rightDescX, 34f), new Vector2(460f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            DiscoUiKit.CreateKeycap(ctrlCard.transform, "F2", new Vector2(rightKeyX, -24f), new Vector2(180f, 42f));
            DiscoUiKit.CreateLabel(ctrlCard.transform, "DescLab", "Toggle KHTT Scientific Lab", new Vector2(rightDescX, -24f), new Vector2(460f, 32f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left);

            // Footer Bar
            DiscoUiKit.CreateLabel(card.transform, "AutoSaveTxt", "Changes are saved automatically.", new Vector2(-565f, -438f), new Vector2(540f, 32f), 17f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);
            DiscoUiKit.CreatePillButton(card.transform, "BtnSaveBack", "SAVE & BACK ->", new Vector2(705f, -438f), new Vector2(270f, 62f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 21f, () => { playClick?.Invoke(); onBackToMenu?.Invoke(); }, fullPill: true);
        }

        public void RefreshState(bool soundOn, float bgmVol, float sfxVol, bool wideCameraOn)
        {
            if (_soundCardBorder != null) _soundCardBorder.color = soundOn ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
            if (_soundOnFill != null) _soundOnFill.color = soundOn ? DiscoUiKit.NeonLime : Color.clear;
            if (_soundOnTxt != null) _soundOnTxt.color = soundOn ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;
            if (_soundOffFill != null) _soundOffFill.color = soundOn ? Color.clear : DiscoUiKit.CardFill;
            if (_soundOffTxt != null) _soundOffTxt.color = soundOn ? DiscoUiKit.TextMuted : DiscoUiKit.TextPrimary;

            if (_bgmSlider != null) _bgmSlider.SetValueWithoutNotify(bgmVol);
            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(sfxVol);
            if (_bgmPctTxt != null) _bgmPctTxt.text = $"BGM: {Mathf.RoundToInt(bgmVol * 100f)}%";
            if (_sfxPctTxt != null) _sfxPctTxt.text = $"SFX: {Mathf.RoundToInt(sfxVol * 100f)}%";

            if (_camCardBorder != null) _camCardBorder.color = wideCameraOn ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
            if (_camOnFill != null) _camOnFill.color = wideCameraOn ? DiscoUiKit.NeonLime : Color.clear;
            if (_camOnTxt != null) _camOnTxt.color = wideCameraOn ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;
            if (_camOffFill != null) _camOffFill.color = wideCameraOn ? Color.clear : DiscoUiKit.CardFill;
            if (_camOffTxt != null) _camOffTxt.color = wideCameraOn ? DiscoUiKit.TextMuted : DiscoUiKit.TextPrimary;
        }
    }
}
