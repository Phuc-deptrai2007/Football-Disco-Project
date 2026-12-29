using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Infrastructure;
using DiscoFootball.Presentation.UI;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// [Điều phối Giao diện Người dùng (SRP Orchestrator — Dark Navy + Neon Lime Disco Soccer)]
    /// Kết nối 5 màn hình tách mô-đun (Main Menu, Friendly Match Setup, League Entry & Standings Hub, Settings, Scientific Lab [F2])
    /// cùng In-Match HUD hiển thị quốc kỳ/tỉ số/Skill, Pause Modal, Result Screen và Match History.
    /// </summary>
    public class UIFlowManager : MonoBehaviour
    {
        [Header("Tham chiếu cũ từ MatchScene (tự động ẩn an toàn)")]
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private GameObject setupPanel;
        [SerializeField] private GameObject hudPanel;
        [SerializeField] private GameObject pauseSettingsPanel;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private GameObject highScorePanel;
        [SerializeField] private GameObject errorPopupPanel;
        [SerializeField] private TMP_Dropdown modeDropdown;
        [SerializeField] private TMP_Dropdown arenaDropdown;
        [SerializeField] private TMP_Dropdown skillDropdown;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultScoreText;
        [SerializeField] private TMP_Text highScoreListText;
        [SerializeField] private TMP_Text errorMessageText;
        [SerializeField] private Slider bgmSlider;
        [SerializeField] private Slider sfxSlider;

        private GameBootstrapper _game;
        private IAudioService _audio;
        private Transform _uiRoot;

        // Modular Views (SRP)
        private DiscoMainMenuView _mainMenuView;
        private DiscoFriendlySetupView _friendlyView;
        private DiscoLeagueView _leagueView;
        private DiscoVersusLanView _versusView;
        private DiscoSettingsView _settingsView;
        private DiscoScientificLabView _labView;

        // In-Match HUD & Overlays
        private GameObject _hudScreen;
        private GameObject _pauseModal;
        private GameObject _resultScreen;
        private GameObject _historyScreen;
        private GameObject _popupModal;

        // Dynamic HUD widgets
        private Image _hudBlueFlagImg, _hudRedFlagImg;
        private TMP_Text _hudBlueTeamTxt, _hudRedTeamTxt, _hudScoreCenterTxt, _hudTimerTxt, _hudBannerTxt, _hudFooterStatsTxt;
        private TMP_Text _hudMutePillTxt;

        // Modals widgets
        private TMP_Text _resTitleTxt, _resScoreTxt, _resPrimaryBtnTxt, _historyBodyTxt, _popupTitleTxt, _popupBodyTxt;
        private Slider _pauseBgmSlider, _pauseSfxSlider;
        private TMP_Text _pauseBgmTxt, _pauseSfxTxt;

        public void BindDependencies(GameBootstrapper game, IAudioService audio)
        {
            _game = game;
            _audio = audio;
        }

        private void Awake()
        {
            var canvasComp = GetComponent<Canvas>();
            if (canvasComp != null) canvasComp.enabled = true;
            var raycaster = GetComponent<GraphicRaycaster>();
            if (raycaster != null) raycaster.enabled = true;
        }

        private void Start()
        {
            if (_game == null) _game = FindAnyObjectByType<GameBootstrapper>();
            if (_audio == null) _audio = _game != null ? _game.Audio : AudioManager.EnsureInstance();

            EnsureEventSystemReady();
            VietnameseFontHelper.GetFont();
            DisableLegacyBrokenPanels();
            EnsureCanvasScaler1080p();
            BuildAllDiscoScreens();

            if (_game != null && _game.EventBus != null)
            {
                _game.EventBus.OnGoalScored += OnGoalScoredEvent;
                _game.EventBus.OnScoreRestored += RefreshHudScore;
                _game.EventBus.OnStateChanged += OnStateChangedEvent;
                _game.EventBus.OnMatchReset += OnMatchResetEvent;
                _game.EventBus.OnTelemetryRecorded += OnTelemetryEvent;
                _game.EventBus.OnGoldenGoalStarted += OnGoldenGoalEvent;
            }

            ShowTitleMenu();
        }

        private void OnDestroy()
        {
            if (_game != null && _game.EventBus != null)
            {
                _game.EventBus.OnGoalScored -= OnGoalScoredEvent;
                _game.EventBus.OnScoreRestored -= RefreshHudScore;
                _game.EventBus.OnStateChanged -= OnStateChangedEvent;
                _game.EventBus.OnMatchReset -= OnMatchResetEvent;
                _game.EventBus.OnTelemetryRecorded -= OnTelemetryEvent;
                _game.EventBus.OnGoldenGoalStarted -= OnGoldenGoalEvent;
            }
        }

        private static void EnsureEventSystemReady()
        {
            EventSystem es = EventSystem.current != null
                ? EventSystem.current
                : FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);

            if (es != null)
            {
                if (!es.gameObject.activeSelf) es.gameObject.SetActive(true);
                es.enabled = true;
                return;
            }

            var esGo = new GameObject("EventSystem_Auto", typeof(EventSystem));
            Type inputSysModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputSysModule != null) esGo.AddComponent(inputSysModule);
            else esGo.AddComponent<StandaloneInputModule>();
        }

        private void DisableLegacyBrokenPanels()
        {
            GameObject[] old = { titlePanel, setupPanel, hudPanel, pauseSettingsPanel, resultPanel, highScorePanel, errorPopupPanel };
            for (int i = 0; i < old.Length; i++) if (old[i] != null) old[i].SetActive(false);

            Component[] legacyWidgets = { modeDropdown, arenaDropdown, skillDropdown, resultTitleText, resultScoreText, highScoreListText, errorMessageText, bgmSlider, sfxSlider };
            for (int i = 0; i < legacyWidgets.Length; i++) if (legacyWidgets[i] != null) legacyWidgets[i].gameObject.SetActive(false);

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform ch = transform.GetChild(i);
                if (ch.name != "ModernArcadeUIRoot") ch.gameObject.SetActive(false);
            }
        }

        private void EnsureCanvasScaler1080p()
        {
            var scaler = GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }
        }

        private void BuildAllDiscoScreens()
        {
            Transform oldRoot = transform.Find("ModernArcadeUIRoot");
            if (oldRoot != null) Destroy(oldRoot.gameObject);

            var rootGo = new GameObject("ModernArcadeUIRoot", typeof(RectTransform));
            rootGo.transform.SetParent(transform, false);
            DiscoUiKit.StretchFull(rootGo.GetComponent<RectTransform>());
            _uiRoot = rootGo.transform;

            Action playClick = () => _audio?.PlayUiClick();

            // 1. Main Menu
            _mainMenuView = new DiscoMainMenuView(
                _uiRoot,
                onFriendlyMatch: ShowFriendlySetupScreen,
                onLeague: ShowLeagueFlow,
                onVersusMode: ShowVersusScreen,
                onSettings: ShowSettingsScreen,
                onContinueSaved: OnClickContinueSavedGame,
                onMatchHistory: ShowHighScores,
                onToggleSound: OnClickToggleMute);

            // 2. Friendly Match Setup
            _friendlyView = new DiscoFriendlySetupView(
                _uiRoot,
                onMainMenu: ShowTitleMenu,
                onSwitchToLeague: ShowLeagueFlow,
                onKickOff: OnClickStartFriendlyMatch,
                playClick: playClick);

            // 3 & 4. League Entry + Standings Hub
            _leagueView = new DiscoLeagueView(
                _uiRoot,
                onMainMenu: ShowTitleMenu,
                onSwitchToFriendly: ShowFriendlySetupScreen,
                onStartSeason: OnClickStartNewLeagueSeason,
                onNewLeague: OnClickResetLeagueSeason,
                onPlayRound: OnClickPlayLeagueRound,
                playClick: playClick);

            // 5. Versus Mode (LAN Multiplayer + Local PvP)
            _versusView = new DiscoVersusLanView(
                _uiRoot,
                _game,
                onMainMenu: ShowTitleMenu,
                onStartLocalPvp: OnClickStartLocalPvpMatch,
                playClick: playClick,
                showPopup: ShowPopup);

            // 6. Settings
            _settingsView = new DiscoSettingsView(
                _uiRoot,
                onBackToMenu: ShowTitleMenu,
                onSoundToggle: enabled => { _game?.SetSoundEnabled(enabled); RefreshSettingsAndSoundLabels(); },
                onBgmVolume: v => { _audio?.SetBgmVolume(v); },
                onSfxVolume: v => { _audio?.SetSfxVolume(v); },
                onWideCameraToggle: wide => { _game?.SetWideCamera(wide); RefreshSettingsAndSoundLabels(); },
                playClick: playClick);

            // 6. In-Match HUD + Pause + Result + History + Lab [F2] + Popup
            BuildHudScreen();
            BuildPauseModal();
            BuildResultScreen();
            BuildHistoryScreen();
            _labView = new DiscoScientificLabView(_uiRoot, _game, playClick, msg => ShowPopup("SCIENTIFIC LAB", msg), ToggleScientificLab);
            BuildPopupModal();
        }

        // ==================== IN-MATCH HUD (DARK NEON) ====================
        private void BuildHudScreen()
        {
            _hudScreen = new GameObject("Screen_HUD", typeof(RectTransform));
            _hudScreen.transform.SetParent(_uiRoot, false);
            DiscoUiKit.StretchFull(_hudScreen.GetComponent<RectTransform>());

            // Top-center sleek Scoreboard Pill with Flags + Score + Timer
            GameObject sb = DiscoUiKit.CreateRoundedBox(_hudScreen.transform, "TopScoreboard", Vector2.zero, new Vector2(640f, 74f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle, isPill: true);
            var sbRt = sb.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.5f, 1f);
            sbRt.anchorMax = new Vector2(0.5f, 1f);
            sbRt.pivot = new Vector2(0.5f, 1f);
            sbRt.anchoredPosition = new Vector2(0f, -14f);

            _hudBlueFlagImg = DiscoUiKit.CreateImage(sb.transform, "BlueFlag", null, new Vector2(-260f, 0f), new Vector2(46f, 30f));
            _hudBlueTeamTxt = DiscoUiKit.CreateLabel(sb.transform, "BlueTeam", "BRA", new Vector2(-178f, 0f), new Vector2(105f, 36f), 22f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left, FontStyles.Bold);
            _hudScoreCenterTxt = DiscoUiKit.CreateLabel(sb.transform, "ScoreVal", "0  -  0", new Vector2(0f, 0f), new Vector2(170f, 44f), 34f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            _hudRedTeamTxt = DiscoUiKit.CreateLabel(sb.transform, "RedTeam", "FRA", new Vector2(178f, 0f), new Vector2(105f, 36f), 22f, DiscoUiKit.AccentRed, TextAlignmentOptions.Right, FontStyles.Bold);
            _hudRedFlagImg = DiscoUiKit.CreateImage(sb.transform, "RedFlag", null, new Vector2(260f, 0f), new Vector2(46f, 30f));

            GameObject timerPill = DiscoUiKit.CreateRoundedBox(_hudScreen.transform, "TimerPill", Vector2.zero, new Vector2(180f, 36f), DiscoUiKit.CardFillDark, DiscoUiKit.NeonLime, isPill: true);
            var trt = timerPill.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 1f);
            trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -94f);
            _hudTimerTxt = DiscoUiKit.CreateLabel(timerPill.transform, "TimerVal", "04:00", Vector2.zero, new Vector2(168f, 30f), 20f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);

            _hudBannerTxt = DiscoUiKit.CreateLabel(_hudScreen.transform, "CenterGoalToast", "", new Vector2(0f, 170f), new Vector2(1100f, 90f), 58f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);

            // Top-right action bar (LAB [F2], SAVE, SOUND, REPLAY, PAUSE, MENU)
            var topRight = new GameObject("HudTopRight", typeof(RectTransform));
            topRight.transform.SetParent(_hudScreen.transform, false);
            var trRt = topRight.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-18f, -16f);
            trRt.sizeDelta = new Vector2(610f, 52f);

            DiscoUiKit.CreatePillButton(topRight.transform, "BtnLab", "LAB [F2]", new Vector2(-536f, -24f), new Vector2(126f, 44f), DiscoUiKit.CardFill, DiscoUiKit.AccentCyan, DiscoUiKit.AccentCyan, 15.5f, () => { _audio?.PlayUiClick(); ToggleScientificLab(); });
            DiscoUiKit.CreatePillButton(topRight.transform, "BtnSave", "SAVE", new Vector2(-414f, -24f), new Vector2(96f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15f, () => { _audio?.PlayUiClick(); OnClickSaveGame(); });
            DiscoUiKit.CreatePillButton(topRight.transform, "BtnMute", "SFX:ON", new Vector2(-306f, -24f), new Vector2(102f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.NeonLime, 14.5f, OnClickToggleMute, out _, out _, out _hudMutePillTxt);
            DiscoUiKit.CreatePillButton(topRight.transform, "BtnReplay", "RESET", new Vector2(-198f, -24f), new Vector2(96f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 14.5f, () => { _audio?.PlayUiClick(); _game?.ReplayMatch(); });
            DiscoUiKit.CreatePillButton(topRight.transform, "BtnPause", "PAUSE", new Vector2(-94f, -24f), new Vector2(96f, 44f), DiscoUiKit.CardFill, DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, 14.5f, () => { _audio?.PlayUiClick(); TogglePausePanel(); });

            // Bottom telemetry & skill strip
            GameObject botBar = DiscoUiKit.CreateRoundedBox(_hudScreen.transform, "BottomHudStrip", Vector2.zero, new Vector2(1420f, 40f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle, isPill: true);
            var bRt = botBar.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0f);
            bRt.anchorMax = new Vector2(0.5f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(0f, 12f);
            _hudFooterStatsTxt = DiscoUiKit.CreateLabel(botBar.transform, "FooterStats", "", Vector2.zero, new Vector2(1380f, 32f), 15.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center);
        }

        // ==================== PAUSE MODAL ====================
        private void BuildPauseModal()
        {
            _pauseModal = DiscoUiKit.CreateFullOverlay(_uiRoot, "Modal_Pause", new Color(0.02f, 0.04f, 0.08f, 0.78f));
            GameObject box = DiscoUiKit.CreateRoundedBox(_pauseModal.transform, "PauseCard", Vector2.zero, new Vector2(720f, 600f), DiscoUiKit.PanelSurface, DiscoUiKit.NeonLime);

            DiscoUiKit.CreateLabel(box.transform, "PauseTitle", "MATCH PAUSED", new Vector2(0f, 236f), new Vector2(560f, 48f), 36f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

            GameObject audioCard = DiscoUiKit.CreateRoundedBox(box.transform, "AudioSubCard", new Vector2(0f, 108f), new Vector2(610f, 144f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle);
            float initBgm = _audio != null ? _audio.Config.bgmVolume : 0.65f;
            float initSfx = _audio != null ? _audio.Config.sfxVolume : 0.85f;

            _pauseBgmTxt = DiscoUiKit.CreateLabel(audioCard.transform, "LblBgm", $"BGM Volume: {Mathf.RoundToInt(initBgm * 100f)}%", new Vector2(-155f, 32f), new Vector2(240f, 30f), 17.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            _pauseBgmSlider = DiscoUiKit.CreateCleanSlider(audioCard.transform, "SldBgm", new Vector2(125f, 32f), new Vector2(260f, 26f), 0f, 1f, initBgm, v =>
            {
                _audio?.SetBgmVolume(v);
                if (_pauseBgmTxt != null) _pauseBgmTxt.text = $"BGM Volume: {Mathf.RoundToInt(v * 100f)}%";
            });

            _pauseSfxTxt = DiscoUiKit.CreateLabel(audioCard.transform, "LblSfx", $"SFX Volume: {Mathf.RoundToInt(initSfx * 100f)}%", new Vector2(-155f, -30f), new Vector2(240f, 30f), 17.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            _pauseSfxSlider = DiscoUiKit.CreateCleanSlider(audioCard.transform, "SldSfx", new Vector2(125f, -30f), new Vector2(260f, 26f), 0f, 1f, initSfx, v =>
            {
                _audio?.SetSfxVolume(v);
                if (_pauseSfxTxt != null) _pauseSfxTxt.text = $"SFX Volume: {Mathf.RoundToInt(v * 100f)}%";
            });

            DiscoUiKit.CreatePillButton(box.transform, "BtnResume", "RESUME MATCH ->", new Vector2(0f, -26f), new Vector2(460f, 58f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 21f, () => { _audio?.PlayUiClick(); TogglePausePanel(); });
            DiscoUiKit.CreatePillButton(box.transform, "BtnSaveMatch", "SAVE MATCH (JSON)", new Vector2(0f, -100f), new Vector2(460f, 52f), DiscoUiKit.CardFill, DiscoUiKit.AccentCyan, DiscoUiKit.AccentCyan, 18.5f, () => { _audio?.PlayUiClick(); OnClickSaveGame(); });
            DiscoUiKit.CreatePillButton(box.transform, "BtnOpenSettings", "SETTINGS", new Vector2(-118f, -176f), new Vector2(220f, 50f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 17f, () => { _audio?.PlayUiClick(); ShowSettingsScreen(); });
            DiscoUiKit.CreatePillButton(box.transform, "BtnQuitMenu", "MAIN MENU", new Vector2(118f, -176f), new Vector2(220f, 50f), DiscoUiKit.CardFill, DiscoUiKit.AccentRed, DiscoUiKit.AccentRed, 17f, () => { _audio?.PlayUiClick(); ShowTitleMenu(); });
            _pauseModal.SetActive(false);
        }

        // ==================== RESULT SCREEN ====================
        private void BuildResultScreen()
        {
            _resultScreen = DiscoUiKit.CreateFullOverlay(_uiRoot, "Screen_Result", DiscoUiKit.BgDark, withBackdrop: true);
            GameObject box = DiscoUiKit.CreateRoundedBox(_resultScreen.transform, "ResultCard", Vector2.zero, new Vector2(880f, 480f), DiscoUiKit.PanelSurface, DiscoUiKit.NeonLime);

            DiscoUiKit.CreateBadge(box.transform, "FullTimeBadge", "FULL TIME", new Vector2(0f, 178f), new Vector2(160f, 36f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15.5f);
            _resTitleTxt = DiscoUiKit.CreateLabel(box.transform, "ResHeader", "VICTORY!", new Vector2(0f, 92f), new Vector2(780f, 70f), 50f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            _resScoreTxt = DiscoUiKit.CreateLabel(box.transform, "ResScore", "BRAZIL  0  -  0  FRANCE", new Vector2(0f, 6f), new Vector2(780f, 52f), 32f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);

            DiscoUiKit.CreatePillButton(box.transform, "BtnResPrimary", "PLAY AGAIN ->", new Vector2(-185f, -135f), new Vector2(320f, 62f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 20f, OnClickResultPrimary, out _, out _, out _resPrimaryBtnTxt);
            DiscoUiKit.CreatePillButton(box.transform, "BtnResMenu", "MAIN MENU", new Vector2(185f, -135f), new Vector2(320f, 62f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 20f, () => { _audio?.PlayUiClick(); ShowTitleMenu(); });
        }

        // ==================== MATCH HISTORY MODAL ====================
        private void BuildHistoryScreen()
        {
            _historyScreen = DiscoUiKit.CreateFullOverlay(_uiRoot, "Screen_History", DiscoUiKit.BgDark, withBackdrop: true);
            GameObject box = DiscoUiKit.CreateRoundedBox(_historyScreen.transform, "HistoryCard", Vector2.zero, new Vector2(1060f, 720f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle);

            DiscoUiKit.CreateLabel(box.transform, "HsTitle", "MATCH HISTORY & STATISTICS", new Vector2(0f, 294f), new Vector2(880f, 50f), 34f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);
            _historyBodyTxt = DiscoUiKit.CreateLabel(box.transform, "HsBody", "", new Vector2(0f, 18f), new Vector2(940f, 440f), 19.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.TopLeft);
            DiscoUiKit.CreatePillButton(box.transform, "BtnCloseHs", "<- BACK TO MAIN MENU", new Vector2(0f, -284f), new Vector2(340f, 58f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 19f, () => { _audio?.PlayUiClick(); ShowTitleMenu(); });
        }

        // ==================== POPUP MODAL ====================
        private void BuildPopupModal()
        {
            _popupModal = DiscoUiKit.CreateFullOverlay(_uiRoot, "Modal_Popup", new Color(0.02f, 0.04f, 0.08f, 0.74f));
            GameObject card = DiscoUiKit.CreateRoundedBox(_popupModal.transform, "PopupCard", Vector2.zero, new Vector2(820f, 380f), DiscoUiKit.PanelSurface, DiscoUiKit.AccentCyan);
            _popupTitleTxt = DiscoUiKit.CreateLabel(card.transform, "PopTitle", "NOTICE", new Vector2(0f, 126f), new Vector2(720f, 42f), 28f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);
            _popupBodyTxt = DiscoUiKit.CreateLabel(card.transform, "PopBody", "", new Vector2(0f, 8f), new Vector2(720f, 165f), 19.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center);
            DiscoUiKit.CreatePillButton(card.transform, "BtnOkPopup", "OK", new Vector2(0f, -124f), new Vector2(220f, 54f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 20f, () => { _audio?.PlayUiClick(); CloseErrorPopup(); });
            _popupModal.SetActive(false);
        }

        // ==================== RUNTIME UPDATE & EVENTS ====================
        private void Update()
        {
            if (_game == null || _game.Runner == null) return;

            if (_versusView != null && _versusView.Root.activeSelf)
            {
                _versusView.TickVisuals(Time.unscaledDeltaTime);
            }

            if (_hudScreen != null && _hudScreen.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.F2)) ToggleScientificLab();
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) TogglePausePanel();
                UpdateHudLiveWidgets();
            }
        }

        private void UpdateHudLiveWidgets()
        {
            if (_hudTimerTxt != null)
            {
                if (_game.StateMachine.IsGoldenGoalOvertime)
                {
                    _hudTimerTxt.text = "GOLDEN GOAL";
                    _hudTimerTxt.color = DiscoUiKit.AccentGold;
                }
                else
                {
                    float t = _game.StateMachine.TimeRemaining;
                    int m = Mathf.FloorToInt(t / 60f);
                    int s = Mathf.FloorToInt(t % 60f);
                    _hudTimerTxt.text = $"{m:00}:{s:00}";
                    _hudTimerTxt.color = t <= 5.05f ? DiscoUiKit.AccentRed : DiscoUiKit.NeonLime;
                }
            }

            if (_hudFooterStatsTxt != null)
            {
                var b = _game.Runner.Ball;
                bool isLanClient = _game.IsLanMatchActive && _game.ActiveLanRole == LanRole.Client;
                var active = isLanClient ? _game.ActiveRedDisc : _game.ActiveBlueDisc;
                string pNum = active != null ? $"#{active.JerseyNumber}" : "#7";
                string skillTag = "READY";
                if (active != null && active.ActiveSkill != null)
                {
                    skillTag = active.Cooldown.IsReady && active.Stamina >= active.ActiveSkill.StaminaCost
                        ? $"{active.ActiveSkill.Name}: READY [E]"
                        : (!active.Cooldown.IsReady
                            ? $"{active.ActiveSkill.Name}: CD {active.Cooldown.Remaining:F1}s"
                            : $"{active.ActiveSkill.Name}: Stamina {active.Stamina:F0}%");
                }

                string modeTag = _game.IsLanMatchActive
                    ? $"LAN {(_game.ActiveLanRole == LanRole.Host ? "HOST-BLUE" : "CLIENT-RED")} ({_game.LanCoordinator.PingMs}ms)"
                    : (_game.IsLocalPvP ? "LOCAL PVP" : _game.CurrentDifficulty.ToString());

                _hudFooterStatsTxt.text =
                    $"Disc {pNum} ({skillTag})  |  Arena: {_game.CurrentArenaId} [{modeTag}]  |  " +
                    $"[{_game.Runner.ActiveSolver.SolverName}+{_game.Runner.ActivePlanner.PlannerName}]  |  Ball: {b.Velocity.Magnitude:F1} m/s  |  R/I Pass - T Emote - P Pause";
            }
        }

        private void OnGoalScoredEvent(Team team, int blue, int red) => RefreshHudScore(blue, red);
        private void OnMatchResetEvent() => RefreshHudScore(0, 0);
        private void OnGoldenGoalEvent()
        {
            if (_hudBannerTxt != null) _hudBannerTxt.text = "GOLDEN GOAL - NEXT GOAL WINS!";
        }

        private void OnStateChangedEvent(MatchState st)
        {
            if (_hudBannerTxt == null) return;
            _hudBannerTxt.text = st switch
            {
                MatchState.GoalCelebration => "GOAAAAL!!",
                MatchState.Paused => (_pauseModal != null && _pauseModal.activeSelf) ? "" : "PAUSED (Step Ready)",
                MatchState.Ended => "FULL TIME!",
                _ => (_game != null && _game.StateMachine.IsGoldenGoalOvertime) ? "GOLDEN GOAL!" : ""
            };
        }

        private void OnTelemetryEvent(SimulationTelemetryStep step)
        {
            if (_labView != null && _labView.Root.activeSelf)
                _labView.Refresh();
        }

        private void RefreshHudScore(int blue, int red)
        {
            if (_hudScoreCenterTxt != null) _hudScoreCenterTxt.text = $"{blue}  -  {red}";
            if (_game != null)
            {
                NationInfo bn = _game.CurrentBlueNation ?? NationCatalog.GetById("Brazil");
                NationInfo rn = _game.CurrentRedNation ?? NationCatalog.GetById("France");
                if (_hudBlueTeamTxt != null) _hudBlueTeamTxt.text = bn.ShortCode;
                if (_hudRedTeamTxt != null) _hudRedTeamTxt.text = rn.ShortCode;
                if (_hudBlueFlagImg != null) _hudBlueFlagImg.sprite = ResourceSpriteCatalog.LoadNationFlag(bn.Id);
                if (_hudRedFlagImg != null) _hudRedFlagImg.sprite = ResourceSpriteCatalog.LoadNationFlag(rn.Id);
            }
        }

        // ==================== NAVIGATION ====================
        private void HideAllScreens()
        {
            if (_mainMenuView != null) _mainMenuView.Root.SetActive(false);
            if (_friendlyView != null) _friendlyView.Root.SetActive(false);
            if (_leagueView != null) { _leagueView.EntryRoot.SetActive(false); _leagueView.HubRoot.SetActive(false); }
            if (_versusView != null) _versusView.Root.SetActive(false);
            if (_settingsView != null) _settingsView.Root.SetActive(false);
            if (_hudScreen != null) _hudScreen.SetActive(false);
            if (_pauseModal != null) _pauseModal.SetActive(false);
            if (_resultScreen != null) _resultScreen.SetActive(false);
            if (_historyScreen != null) _historyScreen.SetActive(false);
            if (_labView != null) _labView.Root.SetActive(false);
        }

        public void ShowTitleMenu()
        {
            if (_game != null && _game.LanCoordinator != null && _game.LanCoordinator.Role != LanRole.None)
                _game.DisconnectLan("Returned to Main Menu");
            if (_game != null && _game.StateMachine.CurrentState == MatchState.Playing)
                _game.StateMachine.SetPaused(true);

            HideAllScreens();
            if (_mainMenuView != null)
            {
                _mainMenuView.Root.SetActive(true);
                bool hasSave = _game != null && _game.Storage != null && _game.Storage.HasSavedMatch();
                bool soundOn = _audio == null || _audio.Config == null || !_audio.Config.isMuted;
                _mainMenuView.RefreshState(hasSave, soundOn);
            }
        }

        public void ShowVersusScreen()
        {
            if (_game != null && _game.StateMachine.CurrentState == MatchState.Playing)
                _game.StateMachine.SetPaused(true);

            HideAllScreens();
            if (_versusView != null)
            {
                _versusView.Root.SetActive(true);
                _versusView.OnOpened();
            }
        }

        public void ShowInMatchHudFromLan()
        {
            HideAllScreens();
            if (_hudScreen != null) _hudScreen.SetActive(true);
            RefreshHudScore(0, 0);
            RefreshSettingsAndSoundLabels();
        }

        public void HandleLanDisconnected(string reason)
        {
            if (_hudScreen != null && _hudScreen.activeSelf)
            {
                ShowVersusScreen();
            }
            else if (_versusView != null && _versusView.Root.activeSelf)
            {
                _versusView.RefreshLiveLanState();
            }
            ShowPopup("LAN DISCONNECTED", reason);
        }

        public void NotifyLanEvent(string notice)
        {
            if (_versusView != null && _versusView.Root.activeSelf)
            {
                _versusView.RefreshLiveLanState();
            }
        }

        public void ShowFriendlySetupScreen()
        {
            if (_game != null && _game.StateMachine.CurrentState == MatchState.Playing)
                _game.StateMachine.SetPaused(true);

            HideAllScreens();
            if (_friendlyView != null)
            {
                _friendlyView.Root.SetActive(true);
                _friendlyView.RefreshVisuals();
            }
        }

        public void ShowLeagueFlow()
        {
            if (_game != null && _game.StateMachine.CurrentState == MatchState.Playing)
                _game.StateMachine.SetPaused(true);

            HideAllScreens();
            if (_leagueView == null) return;

            if (_game != null && _game.HasActiveLeagueSeason)
            {
                _leagueView.HubRoot.SetActive(true);
                _leagueView.RefreshHub(_game.LeagueManager);
            }
            else
            {
                _leagueView.EntryRoot.SetActive(true);
                _leagueView.RefreshEntryVisuals();
            }
        }

        public void ShowSettingsScreen()
        {
            if (_game != null && _game.StateMachine.CurrentState == MatchState.Playing)
                _game.StateMachine.SetPaused(true);

            HideAllScreens();
            if (_settingsView != null)
            {
                _settingsView.Root.SetActive(true);
                RefreshSettingsAndSoundLabels();
            }
        }

        private void RefreshSettingsAndSoundLabels()
        {
            bool soundOn = _audio == null || _audio.Config == null || !_audio.Config.isMuted;
            float bgm = _audio != null && _audio.Config != null ? _audio.Config.bgmVolume : 0.65f;
            float sfx = _audio != null && _audio.Config != null ? _audio.Config.sfxVolume : 0.85f;
            bool wideCam = _game != null && _game.IsWideCamera;

            _settingsView?.RefreshState(soundOn, bgm, sfx, wideCam);
            if (_mainMenuView != null)
            {
                bool hasSave = _game != null && _game.Storage != null && _game.Storage.HasSavedMatch();
                _mainMenuView.RefreshState(hasSave, soundOn);
            }
            if (_hudMutePillTxt != null)
            {
                _hudMutePillTxt.text = soundOn ? "SFX:ON" : "SFX:OFF";
                _hudMutePillTxt.color = soundOn ? DiscoUiKit.NeonLime : DiscoUiKit.TextMuted;
            }
        }

        // ==================== ACTIONS ====================
        private void OnClickStartLocalPvpMatch()
        {
            if (_game == null || _versusView == null) return;
            HideAllScreens();
            if (_hudScreen != null) _hudScreen.SetActive(true);

            _game.StartLocalPvPMatch(
                _versusView.LocalBlueNation,
                _versusView.LocalRedNation,
                _versusView.LocalArenaId,
                _versusView.LocalBlueSkillId,
                _versusView.LocalRedSkillId,
                _versusView.LocalTeamSize,
                _versusView.LocalMatchMinutes * 60,
                enableGoldenGoal: true);

            RefreshHudScore(0, 0);
            RefreshSettingsAndSoundLabels();
        }

        private void OnClickStartFriendlyMatch()
        {
            if (_game == null || _friendlyView == null) return;
            HideAllScreens();
            if (_hudScreen != null) _hudScreen.SetActive(true);

            _game.StartFriendlyMatch(
                _friendlyView.SelectedBlueNation,
                _friendlyView.SelectedRedNation,
                _friendlyView.SelectedArenaId,
                _friendlyView.SelectedSkillId,
                _friendlyView.SelectedTeamSize,
                _friendlyView.SelectedDifficulty,
                _friendlyView.SelectedMatchMinutes * 60,
                _friendlyView.SelectedControlScheme,
                enableGoldenGoal: true);

            RefreshHudScore(0, 0);
            RefreshSettingsAndSoundLabels();
        }

        private void OnClickStartNewLeagueSeason()
        {
            if (_game == null || _leagueView == null) return;
            _game.StartNewLeagueSeason(
                _leagueView.SelectedNationId,
                _leagueView.SelectedTeamSize,
                _leagueView.SelectedDifficulty,
                _leagueView.SelectedSkillId);

            HideAllScreens();
            _leagueView.HubRoot.SetActive(true);
            _leagueView.SwitchHubTab(0);
            _leagueView.RefreshHub(_game.LeagueManager);
        }

        private void OnClickResetLeagueSeason()
        {
            if (_game == null || _leagueView == null) return;
            _game.ResetLeagueSeason();
            HideAllScreens();
            _leagueView.EntryRoot.SetActive(true);
            _leagueView.RefreshEntryVisuals();
        }

        private void OnClickPlayLeagueRound()
        {
            if (_game == null || _leagueView == null) return;
            if (_game.LeagueManager == null || _game.LeagueManager.IsSeasonFinished)
            {
                OnClickResetLeagueSeason();
                return;
            }

            if (_game.StartCurrentLeagueRound())
            {
                HideAllScreens();
                if (_hudScreen != null) _hudScreen.SetActive(true);
                RefreshHudScore(0, 0);
                RefreshSettingsAndSoundLabels();
            }
        }

        public void OnClickContinueSavedGame()
        {
            try
            {
                _game.LoadSavedMatch();
                HideAllScreens();
                if (_hudScreen != null) _hudScreen.SetActive(true);
                RefreshHudScore(_game.StateMachine.BlueScore, _game.StateMachine.RedScore);
                RefreshSettingsAndSoundLabels();
            }
            catch (GameException ex)
            {
                ShowPopup("LOAD SAVE ERROR", ex.UserMessage);
            }
        }

        public void OnClickSaveGame()
        {
            try
            {
                _game.SaveCurrentMatch();
                ShowPopup("MATCH SAVED", "Current match state (positions, velocities, cooldowns, score, timer & RNG seed) saved safely to savegame.json!");
            }
            catch (GameException ex)
            {
                ShowPopup("SAVE ERROR", ex.UserMessage);
            }
        }

        public void TogglePausePanel()
        {
            try
            {
                if (_game != null && _game.IsLanMatchActive && _game.ActiveLanRole == LanRole.Client)
                {
                    if (_pauseModal != null) _pauseModal.SetActive(!_pauseModal.activeSelf);
                    return;
                }

                _game.TogglePause();
                bool isPaused = _game.StateMachine.CurrentState == MatchState.Paused;
                if (_pauseModal != null)
                {
                    _pauseModal.SetActive(isPaused);
                    if (isPaused && _audio != null && _audio.Config != null)
                    {
                        _pauseBgmSlider?.SetValueWithoutNotify(_audio.Config.bgmVolume);
                        _pauseSfxSlider?.SetValueWithoutNotify(_audio.Config.sfxVolume);
                        if (_pauseBgmTxt != null) _pauseBgmTxt.text = $"BGM Volume: {Mathf.RoundToInt(_audio.Config.bgmVolume * 100f)}%";
                        if (_pauseSfxTxt != null) _pauseSfxTxt.text = $"SFX Volume: {Mathf.RoundToInt(_audio.Config.sfxVolume * 100f)}%";
                    }
                }
            }
            catch (GameException ex)
            {
                ShowPopup("STATE GUARD", ex.UserMessage);
            }
        }

        public void ToggleScientificLab()
        {
            if (_labView == null) return;
            bool next = !_labView.Root.activeSelf;
            _labView.Root.SetActive(next);
            if (next) _labView.Refresh();
        }

        public void ShowResultScreen(int blueScore, int redScore)
        {
            HideAllScreens();
            if (_resultScreen != null) _resultScreen.SetActive(true);

            NationInfo bn = _game != null ? _game.CurrentBlueNation : NationCatalog.GetById("Brazil");
            NationInfo rn = _game != null ? _game.CurrentRedNation : NationCatalog.GetById("France");
            MatchOutcome outcome = MatchRulesEngine.EvaluateOutcome(blueScore, redScore);

            if (_resTitleTxt != null)
            {
                _resTitleTxt.text = outcome switch
                {
                    MatchOutcome.BlueVictory => $"{bn.DisplayName.ToUpperInvariant()} WINS!",
                    MatchOutcome.Draw => "MATCH DRAWN!",
                    _ => $"{rn.DisplayName.ToUpperInvariant()} WINS!"
                };
            }
            if (_resScoreTxt != null)
                _resScoreTxt.text = $"{bn.DisplayName.ToUpperInvariant()}   {blueScore}  -  {redScore}   {rn.DisplayName.ToUpperInvariant()}";

            if (_resPrimaryBtnTxt != null)
            {
                if (_game != null && _game.IsLanMatchActive) _resPrimaryBtnTxt.text = "BACK TO LAN LOBBY ->";
                else if (_game != null && _game.IsLeagueMatchActive) _resPrimaryBtnTxt.text = "LEAGUE TABLE ->";
                else _resPrimaryBtnTxt.text = "PLAY AGAIN ->";
            }
        }

        private void OnClickResultPrimary()
        {
            _audio?.PlayUiClick();
            if (_game != null && _game.IsLanMatchActive)
            {
                _game.LanCoordinator.ReturnToLobbyAfterMatch();
                ShowVersusScreen();
                return;
            }
            if (_game != null && _game.IsLeagueMatchActive)
            {
                ShowLeagueFlow();
                return;
            }

            HideAllScreens();
            if (_hudScreen != null) _hudScreen.SetActive(true);
            _game?.ReplayMatch();
            RefreshHudScore(0, 0);
        }

        public void ShowHighScores()
        {
            HideAllScreens();
            if (_historyScreen != null) _historyScreen.SetActive(true);

            HighScoreDatabase db = _game.Storage.LoadHighScores();
            var sb = new StringBuilder();
            sb.AppendLine($"Matches: {db.totalMatches}   |   Wins: {db.totalWins}   |   Draws: {db.totalDraws}   |   Goals Scored: {db.totalGoalsScored}\n");
            if (db.records.Count == 0)
            {
                sb.AppendLine("No matches recorded yet. Kick off a Friendly Match or League season!");
            }
            else
            {
                for (int i = 0; i < db.records.Count; i++)
                {
                    var r = db.records[i];
                    string badge = r.isVictory ? "WIN" : (r.isDraw || r.blueScore == r.redScore ? "DRAW" : "LOSS");
                    sb.AppendLine($"{i + 1,2}. [{r.date}]  Arena: {r.arena,-12} ({r.mode})  -  Blue {r.blueScore} : {r.redScore} Red  [{badge}]");
                }
            }
            if (_historyBodyTxt != null) _historyBodyTxt.text = sb.ToString();
        }

        public void ShowPopup(string title, string message)
        {
            if (_popupTitleTxt != null) _popupTitleTxt.text = title;
            if (_popupBodyTxt != null) _popupBodyTxt.text = message;
            if (_popupModal != null) _popupModal.SetActive(true);
        }

        public void ShowError(string message) => ShowPopup("SYSTEM NOTICE", message);

        public void CloseErrorPopup()
        {
            if (_popupModal != null) _popupModal.SetActive(false);
        }

        private void OnClickToggleMute()
        {
            if (_audio == null) return;
            _audio.ToggleMute();
            if (!_audio.Config.isMuted) _audio.PlayUiClick();
            RefreshSettingsAndSoundLabels();
        }
    }
}
