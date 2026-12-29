using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation.UI
{
    /// <summary>
    /// [Màn hình 6: Versus Mode — LAN Multiplayer (Host/Join) & Local PvP (2 người cùng máy)]
    /// Đồng bộ tuyệt đối ngôn ngữ thiết kế Dark Navy + Neon Lime (#D8FF00) với toàn bộ hệ thống UI Disco Soccer.
    /// - Tab 1: LAN MULTIPLAYER (Host Room + UDP Auto-Discovery + Direct IP/127.0.0.1 + Ready Sync + Ping ms).
    /// - Tab 2: LOCAL PVP (2 người cùng bàn phím: P1 WASD vs P2 Arrows, tùy chỉnh Quốc gia/Map/Skill/Đội hình).
    /// </summary>
    public sealed class DiscoVersusLanView
    {
        public GameObject Root { get; }

        private readonly GameBootstrapper _game;
        private readonly Action _playClick;
        private readonly Action<string, string> _showPopup;
        private readonly Action _onStartLocalPvpMatch;

        // Top tab widgets
        private readonly Image _tabLanFill, _tabLanBorder, _tabLocalFill, _tabLocalBorder;
        private readonly TMP_Text _tabLanTxt, _tabLocalTxt, _subtitleTxt;
        private readonly GameObject _lanTabRoot;
        private readonly GameObject _localTabRoot;

        // LAN sub-tab widgets
        private readonly Image _subHostFill, _subHostBorder, _subJoinFill, _subJoinBorder;
        private readonly TMP_Text _subHostTxt, _subJoinTxt;
        private readonly Image _lanStatusBorder;
        private readonly TMP_Text _lanStatusTxt;
        private readonly GameObject _hostPane;
        private readonly GameObject _joinPane;

        // Host Room state & UI
        private readonly TMP_InputField _hostRoomNameInput;
        private readonly TMP_InputField _hostPortInput;
        private readonly Image _btnCreateRoomFill, _btnCreateRoomBorder;
        private readonly TMP_Text _btnCreateRoomTxt;
        private readonly List<DiscoUiKit.NationTileRefs> _hostNationTiles = new List<DiscoUiKit.NationTileRefs>();
        private readonly List<(int Size, Image Fill, Image Border, TMP_Text Lbl)> _hostSizePills = new List<(int, Image, Image, TMP_Text)>();
        private readonly List<(int Mins, Image Fill, Image Border, TMP_Text Lbl)> _hostLenPills = new List<(int, Image, Image, TMP_Text)>();
        private readonly Image _hostGgFill, _hostGgBorder;
        private readonly TMP_Text _hostGgTxt;
        private readonly List<(string Id, Image Fill, Image Border, TMP_Text Lbl)> _hostSkillPills = new List<(string, Image, Image, TMP_Text)>();
        private readonly List<(string Id, Image Fill, Image Border, TMP_Text Lbl)> _hostArenaPills = new List<(string, Image, Image, TMP_Text)>();

        private readonly TMP_Text _hostIpBannerTxt;
        private readonly Image _hostCardBlueFlag, _hostCardRedFlag, _hostStartFill, _hostStartBorder;
        private readonly TMP_Text _hostCardBlueName, _hostCardBlueSkill, _hostCardRedName, _hostCardRedSkill, _hostCardRedStatus, _hostSummaryTxt, _hostStartTxt;
        private readonly Button _hostStartBtn;

        // Join Room state & UI
        private readonly List<DiscoveredRowRefs> _discoveredRows = new List<DiscoveredRowRefs>();
        private readonly TMP_Text _discoveryEmptyTxt;
        private readonly TMP_InputField _joinIpInput;
        private readonly TMP_InputField _joinPortInput;
        private readonly Image _btnConnectFill, _btnConnectBorder;
        private readonly TMP_Text _btnConnectTxt;
        private readonly List<DiscoUiKit.NationTileRefs> _joinNationTiles = new List<DiscoUiKit.NationTileRefs>();
        private readonly List<(string Id, Image Fill, Image Border, TMP_Text Lbl)> _joinSkillPills = new List<(string, Image, Image, TMP_Text)>();
        private readonly TMP_Text _joinLobbySyncTxt;
        private readonly Image _joinReadyFill, _joinReadyBorder;
        private readonly TMP_Text _joinReadyTxt;
        private readonly Button _joinReadyBtn;

        // Local PvP state & UI
        private readonly List<DiscoUiKit.NationTileRefs> _localBlueTiles = new List<DiscoUiKit.NationTileRefs>();
        private readonly List<DiscoUiKit.NationTileRefs> _localRedTiles = new List<DiscoUiKit.NationTileRefs>();
        private readonly List<(int Size, Image Fill, Image Border, TMP_Text Lbl)> _localSizePills = new List<(int, Image, Image, TMP_Text)>();
        private readonly List<(int Mins, Image Fill, Image Border, TMP_Text Lbl)> _localLenPills = new List<(int, Image, Image, TMP_Text)>();
        private readonly List<(string Id, Image Fill, Image Border, TMP_Text Lbl)> _localArenaPills = new List<(string, Image, Image, TMP_Text)>();
        private readonly List<(string Id, Image Fill, Image Border, TMP_Text Lbl)> _localBlueSkillPills = new List<(string, Image, Image, TMP_Text)>();
        private readonly List<(string Id, Image Fill, Image Border, TMP_Text Lbl)> _localRedSkillPills = new List<(string, Image, Image, TMP_Text)>();

        private int _activeMainTab; // 0 = LAN, 1 = Local PvP
        private int _activeLanSubTab; // 0 = Host, 1 = Join
        private float _refreshTimer;

        // Selected config values
        private string _hostNationId = "Brazil";
        private int _hostTeamSize = 3;
        private int _hostMatchMinutes = 4;
        private bool _hostGoldenGoal = true;
        private string _hostSkillId = "Screamer";
        private string _hostArenaId = "Random";

        private string _joinNationId = "France";
        private string _joinSkillId = "Screamer";
        private bool _joinReady;

        public string LocalBlueNation { get; private set; } = "Brazil";
        public string LocalRedNation { get; private set; } = "Argentina";
        public int LocalTeamSize { get; private set; } = 3;
        public int LocalMatchMinutes { get; private set; } = 4;
        public string LocalArenaId { get; private set; } = "Classic";
        public string LocalBlueSkillId { get; private set; } = "Screamer";
        public string LocalRedSkillId { get; private set; } = "AccelerationBurst";

        private static readonly (string Id, string ShortLabel)[] SkillItems =
        {
            ("Screamer", "Screamer"),
            ("AccelerationBurst", "Accel Burst"),
            ("PhenomenalPass", "Phenom Pass"),
            ("MagneticShield", "Mag Shield")
        };

        private static readonly (string Id, string Label)[] ArenaItems =
        {
            ("Classic", "Classic"),
            ("Ice", "Ice Rink"),
            ("NeonDisco", "Neon Disco"),
            ("Street", "Street"),
            ("NarrowTurbo", "Turbo"),
            ("Random", "Random")
        };

        private sealed class DiscoveredRowRefs
        {
            public GameObject RowObject;
            public TMP_Text InfoText;
            public string HostIp;
            public int TcpPort;
        }

        public DiscoVersusLanView(
            Transform parent,
            GameBootstrapper game,
            Action onMainMenu,
            Action onStartLocalPvp,
            Action playClick,
            Action<string, string> showPopup)
        {
            _game = game;
            _onStartLocalPvpMatch = onStartLocalPvp;
            _playClick = playClick;
            _showPopup = showPopup;

            int defaultPort = _game != null && _game.AppConfig != null ? _game.AppConfig.lanDefaultPort : 7777;

            Root = DiscoUiKit.CreateFullOverlay(parent, "Screen_VersusLan", DiscoUiKit.BgDark, withBackdrop: true);
            GameObject panel = DiscoUiKit.CreateRoundedBox(Root.transform, "VersusPanel", Vector2.zero, new Vector2(1800f, 990f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle);

            // Header bar
            DiscoUiKit.CreatePillButton(panel.transform, "BtnMainMenu", "<- MAIN MENU", new Vector2(-770f, 444f), new Vector2(200f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 16f, () => { _playClick?.Invoke(); onMainMenu?.Invoke(); });

            GameObject tabBox = DiscoUiKit.CreateRoundedBox(panel.transform, "ModeTabBox", new Vector2(-240f, 444f), new Vector2(530f, 48f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, isPill: true);
            DiscoUiKit.CreatePillButton(tabBox.transform, "TabLan", "LAN MULTIPLAYER", new Vector2(-130f, 0f), new Vector2(260f, 40f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 16f, () => { _playClick?.Invoke(); SwitchMainTab(0); }, out _tabLanFill, out _tabLanBorder, out _tabLanTxt);
            DiscoUiKit.CreatePillButton(tabBox.transform, "TabLocalPvp", "LOCAL PVP (SAME PC)", new Vector2(132f, 0f), new Vector2(256f, 40f), Color.clear, Color.clear, DiscoUiKit.TextMuted, 16f, () => { _playClick?.Invoke(); SwitchMainTab(1); }, out _tabLocalFill, out _tabLocalBorder, out _tabLocalTxt);

            DiscoUiKit.CreateBadge(panel.transform, "VersusBadge", "VERSUS ARENA", new Vector2(632f, 444f), new Vector2(186f, 38f), DiscoUiKit.AccentCyan, DiscoUiKit.DarkOnLime, 15.5f);
            DiscoUiKit.CreateTopMiniLogo(panel.transform, new Vector2(800f, 444f));

            DiscoUiKit.CreateLabel(panel.transform, "Title", "VERSUS MODE", new Vector2(-470f, 382f), new Vector2(780f, 52f), 42f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            _subtitleTxt = DiscoUiKit.CreateLabel(panel.transform, "Subtitle", "Host or join a real-time LAN match over Wi-Fi / Ethernet or 127.0.0.1 loopback.", new Vector2(-240f, 342f), new Vector2(1240f, 28f), 17.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

            // =========================================================================
            // TAB 1: LAN MULTIPLAYER
            // =========================================================================
            _lanTabRoot = new GameObject("Tab_LanMultiplayer", typeof(RectTransform));
            _lanTabRoot.transform.SetParent(panel.transform, false);
            DiscoUiKit.StretchFull(_lanTabRoot.GetComponent<RectTransform>());

            DiscoUiKit.CreatePillButton(_lanTabRoot.transform, "SubHostBtn", "HOST ROOM (BLUE TEAM)", new Vector2(-710f, 288f), new Vector2(300f, 44f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 16f, () => { _playClick?.Invoke(); SwitchLanSubTab(0); }, out _subHostFill, out _subHostBorder, out _subHostTxt);
            DiscoUiKit.CreatePillButton(_lanTabRoot.transform, "SubJoinBtn", "JOIN ROOM (RED TEAM)", new Vector2(-396f, 288f), new Vector2(300f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextMuted, 16f, () => { _playClick?.Invoke(); SwitchLanSubTab(1); }, out _subJoinFill, out _subJoinBorder, out _subJoinTxt);

            GameObject statusPill = DiscoUiKit.CreateRoundedBox(_lanTabRoot.transform, "LanStatusPill", new Vector2(325f, 288f), new Vector2(1070f, 44f), DiscoUiKit.CardFillDark, DiscoUiKit.AccentCyan, out _, out _lanStatusBorder, isPill: true);
            _lanStatusTxt = DiscoUiKit.CreateLabel(statusPill.transform, "StatusVal", "IDLE  |  Ready to Host or Join a LAN Room", Vector2.zero, new Vector2(1030f, 32f), 16f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Center, FontStyles.Bold);

            // --- SUB-TAB 1A: HOST PANE ---
            _hostPane = new GameObject("Pane_HostRoom", typeof(RectTransform));
            _hostPane.transform.SetParent(_lanTabRoot.transform, false);
            DiscoUiKit.StretchFull(_hostPane.GetComponent<RectTransform>());

            DiscoUiKit.CreateLabel(_hostPane.transform, "LblRoom", "ROOM NAME & PORT", new Vector2(-650f, 244f), new Vector2(400f, 22f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            _hostRoomNameInput = DiscoUiKit.CreateInputField(_hostPane.transform, "InputRoomName", "Disco Arena", new Vector2(-695f, 206f), new Vector2(320f, 44f));
            _hostPortInput = DiscoUiKit.CreateInputField(_hostPane.transform, "InputHostPort", defaultPort.ToString(), new Vector2(-455f, 206f), new Vector2(126f, 44f));
            DiscoUiKit.CreatePillButton(_hostPane.transform, "BtnCreateCloseRoom", "CREATE ROOM", new Vector2(-212f, 206f), new Vector2(316f, 44f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 17f, OnClickToggleHostRoom, out _btnCreateRoomFill, out _btnCreateRoomBorder, out _btnCreateRoomTxt);

            DiscoUiKit.CreateLabel(_hostPane.transform, "LblHostNation", "01  HOST NATIONAL TEAM (BLUE)", new Vector2(-610f, 152f), new Vector2(500f, 24f), 15f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left, FontStyles.Bold);
            BuildCompactNationGrid(_hostPane.transform, -752f, 94f, _hostNationTiles, id =>
            {
                _playClick?.Invoke();
                _hostNationId = id;
                PushHostLobbyUpdateIfHosting();
                RefreshAllVisuals();
            });

            DiscoUiKit.CreateLabel(_hostPane.transform, "LblHostRules", "02  TEAM SIZE                         03  MATCH LENGTH              GOLDEN GOAL", new Vector2(-445f, -38f), new Vector2(820f, 24f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            int[] sizes = { 1, 2, 3, 4 };
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                DiscoUiKit.CreatePillButton(_hostPane.transform, $"HostSz_{sz}", $"{sz}v{sz}", new Vector2(-818f + i * 82f, -80f), new Vector2(74f, 42f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () =>
                {
                    _playClick?.Invoke();
                    _hostTeamSize = sz;
                    PushHostLobbyUpdateIfHosting();
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _hostSizePills.Add((sz, f, b, t));
            }

            int[] mins = { 3, 4, 6 };
            for (int i = 0; i < mins.Length; i++)
            {
                int mn = mins[i];
                DiscoUiKit.CreatePillButton(_hostPane.transform, $"HostLen_{mn}", $"{mn} MIN", new Vector2(-462f + i * 96f, -80f), new Vector2(88f, 42f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15f, () =>
                {
                    _playClick?.Invoke();
                    _hostMatchMinutes = mn;
                    PushHostLobbyUpdateIfHosting();
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _hostLenPills.Add((mn, f, b, t));
            }

            DiscoUiKit.CreatePillButton(_hostPane.transform, "HostGgToggle", "GG: ON", new Vector2(-118f, -80f), new Vector2(128f, 42f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15f, () =>
            {
                _playClick?.Invoke();
                _hostGoldenGoal = !_hostGoldenGoal;
                PushHostLobbyUpdateIfHosting();
                RefreshAllVisuals();
            }, out _hostGgFill, out _hostGgBorder, out _hostGgTxt);

            DiscoUiKit.CreateLabel(_hostPane.transform, "LblHostSkill", "04  HOST SKILL [E / RIGHT-CLICK]", new Vector2(-610f, -138f), new Vector2(500f, 24f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < SkillItems.Length; i++)
            {
                string sid = SkillItems[i].Id;
                DiscoUiKit.CreatePillButton(_hostPane.transform, $"HostSk_{sid}", SkillItems[i].ShortLabel, new Vector2(-756f + i * 204f, -180f), new Vector2(194f, 42f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15f, () =>
                {
                    _playClick?.Invoke();
                    _hostSkillId = sid;
                    PushHostLobbyUpdateIfHosting();
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _hostSkillPills.Add((sid, f, b, t));
            }

            DiscoUiKit.CreateLabel(_hostPane.transform, "LblHostArena", "05  SELECT ARENA (5 REAL ARENAS + RANDOM)", new Vector2(-610f, -238f), new Vector2(520f, 24f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < ArenaItems.Length; i++)
            {
                string aid = ArenaItems[i].Id;
                DiscoUiKit.CreatePillButton(_hostPane.transform, $"HostAr_{aid}", ArenaItems[i].Label, new Vector2(-786f + i * 136f, -280f), new Vector2(128f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 14.5f, () =>
                {
                    _playClick?.Invoke();
                    _hostArenaId = aid;
                    PushHostLobbyUpdateIfHosting();
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _hostArenaPills.Add((aid, f, b, t));
            }

            // Right column: Host Live Lobby Card
            GameObject hostLobbyCard = DiscoUiKit.CreateRoundedBox(_hostPane.transform, "HostLobbyCard", new Vector2(445f, -34f), new Vector2(820f, 578f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle);
            GameObject ipBox = DiscoUiKit.CreateRoundedBox(hostLobbyCard.transform, "IpShareBox", new Vector2(0f, 224f), new Vector2(768f, 82f), DiscoUiKit.CardFillDark, DiscoUiKit.AccentCyan);
            DiscoUiKit.CreateLabel(ipBox.transform, "IpHint", "SHARE THIS ADDRESS WITH YOUR OPPONENT ON THE SAME LAN / WI-FI:", new Vector2(0f, 20f), new Vector2(740f, 22f), 13.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
            _hostIpBannerTxt = DiscoUiKit.CreateLabel(ipBox.transform, "IpVal", $"IP: 127.0.0.1   |   PORT: {defaultPort}   |   1-PC TEST: 127.0.0.1", new Vector2(0f, -14f), new Vector2(740f, 34f), 21f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);

            // Blue (Host) Card vs Red (Client) Card
            GameObject blueBox = DiscoUiKit.CreateRoundedBox(hostLobbyCard.transform, "SlotHostBlue", new Vector2(-194f, 66f), new Vector2(344f, 198f), DiscoUiKit.CardFillDark, DiscoUiKit.AccentBlue);
            DiscoUiKit.CreateBadge(blueBox.transform, "BdgHost", "HOST (BLUE)", new Vector2(0f, 70f), new Vector2(150f, 28f), DiscoUiKit.AccentBlue, DiscoUiKit.TextPrimary, 13.5f);
            _hostCardBlueFlag = DiscoUiKit.CreateImage(blueBox.transform, "BlueFlag", ResourceSpriteCatalog.LoadNationFlag(_hostNationId), new Vector2(0f, 16f), new Vector2(86f, 56f));
            _hostCardBlueName = DiscoUiKit.CreateLabel(blueBox.transform, "BlueName", "Brazil", new Vector2(0f, -32f), new Vector2(310f, 30f), 22f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            _hostCardBlueSkill = DiscoUiKit.CreateLabel(blueBox.transform, "BlueSk", "Skill: Screamer  |  HOST READY", new Vector2(0f, -66f), new Vector2(320f, 24f), 14.5f, DiscoUiKit.AccentEmerald, TextAlignmentOptions.Center, FontStyles.Bold);

            DiscoUiKit.CreateLabel(hostLobbyCard.transform, "VsLbl", "VS", new Vector2(0f, 66f), new Vector2(72f, 44f), 30f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);

            GameObject redBox = DiscoUiKit.CreateRoundedBox(hostLobbyCard.transform, "SlotClientRed", new Vector2(194f, 66f), new Vector2(344f, 198f), DiscoUiKit.CardFillDark, DiscoUiKit.AccentRed);
            DiscoUiKit.CreateBadge(redBox.transform, "BdgClient", "CLIENT (RED)", new Vector2(0f, 70f), new Vector2(150f, 28f), DiscoUiKit.AccentRed, DiscoUiKit.TextPrimary, 13.5f);
            _hostCardRedFlag = DiscoUiKit.CreateImage(redBox.transform, "RedFlag", ResourceSpriteCatalog.LoadNationFlag("France"), new Vector2(0f, 16f), new Vector2(86f, 56f));
            _hostCardRedName = DiscoUiKit.CreateLabel(redBox.transform, "RedName", "Waiting for Client...", new Vector2(0f, -32f), new Vector2(310f, 30f), 20f, DiscoUiKit.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
            _hostCardRedSkill = DiscoUiKit.CreateLabel(redBox.transform, "RedSk", "Skill: --", new Vector2(0f, -56f), new Vector2(320f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Center);
            _hostCardRedStatus = DiscoUiKit.CreateLabel(redBox.transform, "RedSt", "OFFLINE", new Vector2(0f, -78f), new Vector2(320f, 22f), 14f, DiscoUiKit.AccentGold, TextAlignmentOptions.Center, FontStyles.Bold);

            GameObject sumBox = DiscoUiKit.CreateRoundedBox(hostLobbyCard.transform, "HostSummaryBox", new Vector2(0f, -94f), new Vector2(768f, 88f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle);
            _hostSummaryTxt = DiscoUiKit.CreateLabel(sumBox.transform, "SumTxt", "", Vector2.zero, new Vector2(736f, 76f), 16f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center);

            _hostStartBtn = DiscoUiKit.CreatePillButton(hostLobbyCard.transform, "BtnStartLanMatch", "WAITING FOR CLIENT READY...", new Vector2(0f, -214f), new Vector2(768f, 68f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, DiscoUiKit.TextMuted, 22f, OnClickLaunchLanMatch, out _hostStartFill, out _hostStartBorder, out _hostStartTxt);

            // --- SUB-TAB 1B: JOIN PANE ---
            _joinPane = new GameObject("Pane_JoinRoom", typeof(RectTransform));
            _joinPane.transform.SetParent(_lanTabRoot.transform, false);
            DiscoUiKit.StretchFull(_joinPane.GetComponent<RectTransform>());

            DiscoUiKit.CreateLabel(_joinPane.transform, "LblDisc", "01  AUTO-DISCOVERED LAN ROOMS (UDP SCAN)", new Vector2(-600f, 234f), new Vector2(540f, 26f), 15.5f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreatePillButton(_joinPane.transform, "BtnScanLan", "SCAN LAN", new Vector2(-132f, 234f), new Vector2(156f, 38f), DiscoUiKit.CardFill, DiscoUiKit.AccentCyan, DiscoUiKit.AccentCyan, 15f, () =>
            {
                _playClick?.Invoke();
                _game?.StartLanDiscovery();
                RefreshLiveLanState();
            });

            GameObject discBox = DiscoUiKit.CreateRoundedBox(_joinPane.transform, "DiscoveryListBox", new Vector2(-446f, 82f), new Vector2(822f, 246f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle);
            _discoveryEmptyTxt = DiscoUiKit.CreateLabel(discBox.transform, "EmptyDisc", "Scanning LAN... Click CREATE ROOM on Host PC, or type Host IP directly below (127.0.0.1 for 1-PC test).", Vector2.zero, new Vector2(760f, 80f), 17f, DiscoUiKit.TextMuted, TextAlignmentOptions.Center);

            for (int i = 0; i < 4; i++)
            {
                int rowIdx = i;
                GameObject row = DiscoUiKit.CreateRoundedBox(discBox.transform, $"DiscRow_{i}", new Vector2(0f, 82f - i * 56f), new Vector2(786f, 48f), DiscoUiKit.CardFill, DiscoUiKit.AccentCyan, out Image rFill, out _, isPill: true);
                TMP_Text info = DiscoUiKit.CreateLabel(row.transform, "RowInfo", "", new Vector2(-58f, 0f), new Vector2(620f, 32f), 15.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
                DiscoUiKit.CreateLabel(row.transform, "JoinArrow", "JOIN ->", new Vector2(320f, 0f), new Vector2(110f, 30f), 15.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Right, FontStyles.Bold);

                var btn = row.AddComponent<Button>();
                btn.targetGraphic = rFill;
                btn.onClick.AddListener(() => OnClickDiscoveredRow(rowIdx));
                row.SetActive(false);

                _discoveredRows.Add(new DiscoveredRowRefs { RowObject = row, InfoText = info });
            }

            DiscoUiKit.CreateLabel(_joinPane.transform, "LblDirect", "02  DIRECT IP CONNECT (WI-FI LAN OR 127.0.0.1)", new Vector2(-600f, -64f), new Vector2(540f, 26f), 15f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            _joinIpInput = DiscoUiKit.CreateInputField(_joinPane.transform, "InputJoinIp", "127.0.0.1", new Vector2(-695f, -110f), new Vector2(324f, 48f));
            _joinPortInput = DiscoUiKit.CreateInputField(_joinPane.transform, "InputJoinPort", defaultPort.ToString(), new Vector2(-455f, -110f), new Vector2(130f, 48f));
            DiscoUiKit.CreatePillButton(_joinPane.transform, "BtnConnectLan", "CONNECT ->", new Vector2(-210f, -110f), new Vector2(336f, 48f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 17.5f, OnClickToggleConnectClient, out _btnConnectFill, out _btnConnectBorder, out _btnConnectTxt);

            DiscoUiKit.CreateLabel(_joinPane.transform, "LblJoinSkill", "03  YOUR SKILL [E / RIGHT-CLICK]", new Vector2(-610f, -178f), new Vector2(500f, 24f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < SkillItems.Length; i++)
            {
                string sid = SkillItems[i].Id;
                DiscoUiKit.CreatePillButton(_joinPane.transform, $"JoinSk_{sid}", SkillItems[i].ShortLabel, new Vector2(-756f + i * 204f, -220f), new Vector2(194f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15f, () =>
                {
                    _playClick?.Invoke();
                    _joinSkillId = sid;
                    PushClientSelectionIfConnected();
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _joinSkillPills.Add((sid, f, b, t));
            }

            DiscoUiKit.CreateLabel(_joinPane.transform, "JoinControlsTip", "LAN Client Controls: WASD Move | SPACE Shoot | R/I Pass | E Skill | T Emote | TAB Switch Disc", new Vector2(-446f, -286f), new Vector2(820f, 28f), 14.5f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left);

            // Right column of Join Pane: Client Nation + Synced Lobby Info + READY UP
            DiscoUiKit.CreateLabel(_joinPane.transform, "LblJoinNation", "04  YOUR NATIONAL TEAM (RED)", new Vector2(260f, 234f), new Vector2(460f, 26f), 15.5f, DiscoUiKit.AccentRed, TextAlignmentOptions.Left, FontStyles.Bold);
            BuildCompactNationGrid(_joinPane.transform, 146f, 176f, _joinNationTiles, id =>
            {
                _playClick?.Invoke();
                _joinNationId = id;
                PushClientSelectionIfConnected();
                RefreshAllVisuals();
            });

            GameObject syncCard = DiscoUiKit.CreateRoundedBox(_joinPane.transform, "JoinSyncCard", new Vector2(450f, -72f), new Vector2(812f, 220f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle);
            DiscoUiKit.CreateLabel(syncCard.transform, "SyncHdr", "HOST LOBBY SYNC", new Vector2(0f, 82f), new Vector2(760f, 26f), 16f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);
            _joinLobbySyncTxt = DiscoUiKit.CreateLabel(syncCard.transform, "SyncBody", "Not connected to a Host room yet.\nSelect a discovered room or enter Host IP & Port to join.", new Vector2(0f, -12f), new Vector2(760f, 156f), 17.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center);

            _joinReadyBtn = DiscoUiKit.CreatePillButton(_joinPane.transform, "BtnClientReady", "CONNECT TO HOST FIRST", new Vector2(450f, -242f), new Vector2(812f, 68f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, DiscoUiKit.TextMuted, 22f, OnClickToggleClientReady, out _joinReadyFill, out _joinReadyBorder, out _joinReadyTxt);

            // =========================================================================
            // TAB 2: LOCAL PVP (SAME PC — 2 PLAYERS)
            // =========================================================================
            _localTabRoot = new GameObject("Tab_LocalPvP", typeof(RectTransform));
            _localTabRoot.transform.SetParent(panel.transform, false);
            DiscoUiKit.StretchFull(_localTabRoot.GetComponent<RectTransform>());

            DiscoUiKit.CreateLabel(_localTabRoot.transform, "LocBlueHdr", "01  PLAYER 1 TEAM (BLUE - WASD)", new Vector2(-600f, 272f), new Vector2(520f, 26f), 16f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left, FontStyles.Bold);
            BuildCompactNationGrid(_localTabRoot.transform, -752f, 212f, _localBlueTiles, id =>
            {
                _playClick?.Invoke();
                LocalBlueNation = id;
                RefreshAllVisuals();
            });

            DiscoUiKit.CreateLabel(_localTabRoot.transform, "LocRedHdr", "02  PLAYER 2 TEAM (RED - ARROWS)", new Vector2(280f, 272f), new Vector2(520f, 26f), 16f, DiscoUiKit.AccentRed, TextAlignmentOptions.Left, FontStyles.Bold);
            BuildCompactNationGrid(_localTabRoot.transform, 146f, 212f, _localRedTiles, id =>
            {
                _playClick?.Invoke();
                LocalRedNation = id;
                RefreshAllVisuals();
            });

            // Local PvP Rules Row
            DiscoUiKit.CreateLabel(_localTabRoot.transform, "LocRulesHdr", "03  TEAM SIZE & MATCH LENGTH", new Vector2(-600f, 68f), new Vector2(520f, 24f), 15f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                DiscoUiKit.CreatePillButton(_localTabRoot.transform, $"LocSz_{sz}", $"{sz}v{sz}", new Vector2(-816f + i * 84f, 24f), new Vector2(76f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 16f, () =>
                {
                    _playClick?.Invoke();
                    LocalTeamSize = sz;
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _localSizePills.Add((sz, f, b, t));
            }
            for (int i = 0; i < mins.Length; i++)
            {
                int mn = mins[i];
                DiscoUiKit.CreatePillButton(_localTabRoot.transform, $"LocLen_{mn}", $"{mn} MIN", new Vector2(-416f + i * 106f, 24f), new Vector2(96f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () =>
                {
                    _playClick?.Invoke();
                    LocalMatchMinutes = mn;
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _localLenPills.Add((mn, f, b, t));
            }

            DiscoUiKit.CreateLabel(_localTabRoot.transform, "LocArenaHdr", "04  CHOOSE ARENA", new Vector2(280f, 68f), new Vector2(460f, 24f), 15f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < ArenaItems.Length; i++)
            {
                string aid = ArenaItems[i].Id;
                DiscoUiKit.CreatePillButton(_localTabRoot.transform, $"LocAr_{aid}", ArenaItems[i].Label, new Vector2(114f + i * 136f, 24f), new Vector2(128f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 14.5f, () =>
                {
                    _playClick?.Invoke();
                    LocalArenaId = aid;
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _localArenaPills.Add((aid, f, b, t));
            }

            // Skills for P1 & P2
            DiscoUiKit.CreateLabel(_localTabRoot.transform, "LocSk1Hdr", "05  P1 SKILL [E / RIGHT-CLICK]", new Vector2(-600f, -40f), new Vector2(500f, 24f), 15f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < SkillItems.Length; i++)
            {
                string sid = SkillItems[i].Id;
                DiscoUiKit.CreatePillButton(_localTabRoot.transform, $"LocSkB_{sid}", SkillItems[i].ShortLabel, new Vector2(-756f + i * 204f, -84f), new Vector2(194f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15f, () =>
                {
                    _playClick?.Invoke();
                    LocalBlueSkillId = sid;
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _localBlueSkillPills.Add((sid, f, b, t));
            }

            DiscoUiKit.CreateLabel(_localTabRoot.transform, "LocSk2Hdr", "06  P2 SKILL [RIGHT CTRL / SLASH]", new Vector2(280f, -40f), new Vector2(500f, 24f), 15f, DiscoUiKit.AccentRed, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < SkillItems.Length; i++)
            {
                string sid = SkillItems[i].Id;
                DiscoUiKit.CreatePillButton(_localTabRoot.transform, $"LocSkR_{sid}", SkillItems[i].ShortLabel, new Vector2(146f + i * 204f, -84f), new Vector2(194f, 44f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15f, () =>
                {
                    _playClick?.Invoke();
                    LocalRedSkillId = sid;
                    RefreshAllVisuals();
                }, out Image f, out Image b, out TMP_Text t);
                _localRedSkillPills.Add((sid, f, b, t));
            }

            // Keyboard Cheat-Sheet + Kick Off CTA
            GameObject keyBox = DiscoUiKit.CreateRoundedBox(_localTabRoot.transform, "LocalControlsCard", new Vector2(0f, -214f), new Vector2(1710f, 120f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle);
            DiscoUiKit.CreateLabel(keyBox.transform, "P1Keys", "PLAYER 1 (BLUE):   WASD Move   |   SPACE Shoot (Hold to Charge)   |   R Pass   |   E Skill   |   T Emote   |   TAB Switch Disc", new Vector2(-210f, 24f), new Vector2(1240f, 34f), 17f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(keyBox.transform, "P2Keys", "PLAYER 2 (RED):    ARROWS Move   |   ENTER / RSHIFT Shoot   |   ] Pass   |   RCTRL / / Skill   |   ' Emote   |   RALT / . Switch", new Vector2(-210f, -24f), new Vector2(1240f, 34f), 17f, DiscoUiKit.AccentRed, TextAlignmentOptions.Left, FontStyles.Bold);

            DiscoUiKit.CreatePillButton(keyBox.transform, "BtnKickOffLocal", "KICK OFF LOCAL PVP ->", new Vector2(640f, 0f), new Vector2(360f, 70f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 21f, () =>
            {
                _playClick?.Invoke();
                _onStartLocalPvpMatch?.Invoke();
            });

            SwitchMainTab(0);
            SwitchLanSubTab(0);
            RefreshAllVisuals();
            Root.SetActive(false);
        }

        private static void BuildCompactNationGrid(
            Transform parent,
            float startX,
            float topRowY,
            List<DiscoUiKit.NationTileRefs> targetList,
            Action<string> onSelect)
        {
            const float stepX = 204f;
            const float stepY = 80f;
            var tileSize = new Vector2(194f, 72f);

            for (int i = 0; i < NationCatalog.All.Count; i++)
            {
                NationInfo nation = NationCatalog.All[i];
                int col = i % 4;
                int row = i / 4;
                Vector2 pos = new Vector2(startX + col * stepX, topRowY - row * stepY);

                GameObject tile = DiscoUiKit.CreateRoundedBox(parent, $"LanNation_{nation.Id}", pos, tileSize, DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, out Image fill, out Image border, isPill: false);
                Sprite flagSp = ResourceSpriteCatalog.LoadNationFlag(nation.Id);
                DiscoUiKit.CreateImage(tile.transform, "Flag", flagSp, new Vector2(-52f, 0f), new Vector2(60f, 40f), preserveAspect: true);
                TMP_Text lbl = DiscoUiKit.CreateLabel(tile.transform, "Name", nation.DisplayName, new Vector2(32f, 0f), new Vector2(114f, 44f), 15f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);

                GameObject check = DiscoUiKit.CreateRoundedBox(tile.transform, "CheckBadge", new Vector2(tileSize.x * 0.5f - 14f, tileSize.y * 0.5f - 14f), new Vector2(18f, 18f), DiscoUiKit.NeonLime, Color.clear, isPill: true);
                DiscoUiKit.CreateLabel(check.transform, "Tick", "v", Vector2.zero, new Vector2(16f, 16f), 11f, DiscoUiKit.DarkOnLime, TextAlignmentOptions.Center, FontStyles.Bold);
                check.SetActive(false);

                string capturedId = nation.Id;
                var btn = tile.AddComponent<Button>();
                btn.targetGraphic = fill;
                btn.onClick.AddListener(() => onSelect?.Invoke(capturedId));

                targetList.Add(new DiscoUiKit.NationTileRefs
                {
                    NationId = capturedId,
                    Fill = fill,
                    Border = border,
                    CheckBadge = check,
                    NameLabel = lbl
                });
            }
        }

        public void OnOpened()
        {
            RefreshAllVisuals();
            RefreshLiveLanState();
            if (_activeMainTab == 0 && _activeLanSubTab == 1 && _game?.LanCoordinator?.Role == LanRole.None)
            {
                _game?.StartLanDiscovery();
            }
        }

        public void TickVisuals(float deltaTime)
        {
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.15f)
            {
                _refreshTimer = 0f;
                RefreshLiveLanState();
            }
        }

        public void SwitchMainTab(int tabIndex)
        {
            _activeMainTab = tabIndex;
            bool isLan = tabIndex == 0;
            _lanTabRoot.SetActive(isLan);
            _localTabRoot.SetActive(!isLan);

            _tabLanFill.color = isLan ? DiscoUiKit.NeonLime : Color.clear;
            _tabLanBorder.color = isLan ? DiscoUiKit.NeonLime : Color.clear;
            _tabLanTxt.color = isLan ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;

            _tabLocalFill.color = !isLan ? DiscoUiKit.NeonLime : Color.clear;
            _tabLocalBorder.color = !isLan ? DiscoUiKit.NeonLime : Color.clear;
            _tabLocalTxt.color = !isLan ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;

            _subtitleTxt.text = isLan
                ? "Host or join a real-time LAN match over Wi-Fi / Ethernet or 127.0.0.1 loopback."
                : "2 players on one keyboard: Player 1 Blue (WASD + Space) vs Player 2 Red (Arrows + Enter).";

            if (isLan) RefreshLiveLanState();
        }

        public void SwitchLanSubTab(int subTab)
        {
            _activeLanSubTab = subTab;
            bool isHost = subTab == 0;
            _hostPane.SetActive(isHost);
            _joinPane.SetActive(!isHost);

            _subHostFill.color = isHost ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
            _subHostBorder.color = isHost ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
            _subHostTxt.color = isHost ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;

            _subJoinFill.color = !isHost ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
            _subJoinBorder.color = !isHost ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
            _subJoinTxt.color = !isHost ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;

            if (!isHost && _game?.LanCoordinator?.Role == LanRole.None)
            {
                _game?.StartLanDiscovery();
            }
            RefreshLiveLanState();
        }

        private void OnClickToggleHostRoom()
        {
            _playClick?.Invoke();
            if (_game == null || _game.LanCoordinator == null) return;

            if (_game.LanCoordinator.Role == LanRole.Host)
            {
                _game.DisconnectLan("Host closed room");
                RefreshLiveLanState();
                return;
            }

            int port = ParsePortOrDefault(_hostPortInput != null ? _hostPortInput.text : "7777", 7777);
            string roomName = _hostRoomNameInput != null ? _hostRoomNameInput.text : "Disco Arena";
            try
            {
                _game.StartLanHost(roomName, port, BuildCurrentHostConfig());
                RefreshLiveLanState();
            }
            catch (GameException ex)
            {
                _showPopup?.Invoke("LAN HOST ERROR", ex.UserMessage);
            }
        }

        private void OnClickLaunchLanMatch()
        {
            _playClick?.Invoke();
            if (_game == null || _game.LanCoordinator == null) return;
            try
            {
                _game.LaunchLanMatchAsHost();
            }
            catch (GameException ex)
            {
                _showPopup?.Invoke("LAN START ERROR", ex.UserMessage);
            }
        }

        private void OnClickDiscoveredRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _discoveredRows.Count) return;
            DiscoveredRowRefs row = _discoveredRows[rowIndex];
            if (string.IsNullOrWhiteSpace(row.HostIp)) return;

            _playClick?.Invoke();
            if (_joinIpInput != null) _joinIpInput.SetTextWithoutNotify(row.HostIp);
            if (_joinPortInput != null) _joinPortInput.SetTextWithoutNotify(row.TcpPort.ToString());
            ConnectClientNow(row.HostIp, row.TcpPort);
        }

        private void OnClickToggleConnectClient()
        {
            _playClick?.Invoke();
            if (_game == null || _game.LanCoordinator == null) return;

            if (_game.LanCoordinator.Role == LanRole.Client &&
                (_game.LanCoordinator.State == LanSessionState.Connecting || _game.LanCoordinator.State == LanSessionState.ConnectedLobby))
            {
                _joinReady = false;
                _game.DisconnectLan("Client left room");
                _game.StartLanDiscovery();
                RefreshLiveLanState();
                return;
            }

            string ip = _joinIpInput != null ? _joinIpInput.text.Trim() : "127.0.0.1";
            int port = ParsePortOrDefault(_joinPortInput != null ? _joinPortInput.text : "7777", 7777);
            ConnectClientNow(ip, port);
        }

        private void ConnectClientNow(string ip, int port)
        {
            try
            {
                _joinReady = false;
                _game.ConnectLanClient(ip, port, _joinNationId, _joinSkillId);
                RefreshLiveLanState();
            }
            catch (GameException ex)
            {
                _showPopup?.Invoke("LAN CONNECT ERROR", ex.UserMessage);
            }
        }

        private void OnClickToggleClientReady()
        {
            _playClick?.Invoke();
            if (_game?.LanCoordinator == null || _game.LanCoordinator.Role != LanRole.Client || !_game.LanCoordinator.IsConnected)
                return;

            _joinReady = !_joinReady;
            _game.UpdateLanClientSelection(_joinNationId, _joinSkillId, _joinReady);
            RefreshLiveLanState();
        }

        private LanLobbyConfig BuildCurrentHostConfig()
        {
            return new LanLobbyConfig
            {
                RoomName = _hostRoomNameInput != null ? _hostRoomNameInput.text : "Disco Arena",
                HostNationId = _hostNationId,
                ArenaId = _hostArenaId,
                TeamSize = _hostTeamSize,
                MatchMinutes = _hostMatchMinutes,
                HostSkillId = _hostSkillId,
                EnableGoldenGoal = _hostGoldenGoal
            };
        }

        private void PushHostLobbyUpdateIfHosting()
        {
            if (_game?.LanCoordinator != null && _game.LanCoordinator.Role == LanRole.Host)
            {
                _game.UpdateLanHostLobby(BuildCurrentHostConfig());
            }
        }

        private void PushClientSelectionIfConnected()
        {
            if (_game?.LanCoordinator != null && _game.LanCoordinator.Role == LanRole.Client && _game.LanCoordinator.IsConnected)
            {
                _game.UpdateLanClientSelection(_joinNationId, _joinSkillId, _joinReady);
            }
        }

        public void RefreshAllVisuals()
        {
            for (int i = 0; i < _hostNationTiles.Count; i++)
                DiscoUiKit.SetNationTileSelected(_hostNationTiles[i], _hostNationTiles[i].NationId == _hostNationId);
            for (int i = 0; i < _joinNationTiles.Count; i++)
                DiscoUiKit.SetNationTileSelected(_joinNationTiles[i], _joinNationTiles[i].NationId == _joinNationId);
            for (int i = 0; i < _localBlueTiles.Count; i++)
                DiscoUiKit.SetNationTileSelected(_localBlueTiles[i], _localBlueTiles[i].NationId == LocalBlueNation);
            for (int i = 0; i < _localRedTiles.Count; i++)
                DiscoUiKit.SetNationTileSelected(_localRedTiles[i], _localRedTiles[i].NationId == LocalRedNation);

            StyleIntPills(_hostSizePills, _hostTeamSize);
            StyleIntPills(_hostLenPills, _hostMatchMinutes);
            StyleStringPills(_hostSkillPills, _hostSkillId);
            StyleStringPills(_hostArenaPills, _hostArenaId);
            StyleStringPills(_joinSkillPills, _joinSkillId);

            StyleIntPills(_localSizePills, LocalTeamSize);
            StyleIntPills(_localLenPills, LocalMatchMinutes);
            StyleStringPills(_localArenaPills, LocalArenaId);
            StyleStringPills(_localBlueSkillPills, LocalBlueSkillId);
            StyleStringPills(_localRedSkillPills, LocalRedSkillId);

            if (_hostGgFill != null && _hostGgBorder != null && _hostGgTxt != null)
            {
                _hostGgFill.color = _hostGoldenGoal ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
                _hostGgBorder.color = _hostGoldenGoal ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
                _hostGgTxt.color = _hostGoldenGoal ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;
                _hostGgTxt.text = _hostGoldenGoal ? "GG: ON" : "GG: OFF";
            }

            RefreshLiveLanState();
        }

        public void RefreshLiveLanState()
        {
            LanMatchCoordinator lan = _game != null ? _game.LanCoordinator : null;
            if (lan == null) return;

            string localIp = lan.LocalIpAddress;
            int shownPort = lan.ActivePort > 0 ? lan.ActivePort : ParsePortOrDefault(_hostPortInput != null ? _hostPortInput.text : "7777", 7777);

            // Top status bar
            Color stColor = lan.State switch
            {
                LanSessionState.ConnectedLobby or LanSessionState.InMatch => DiscoUiKit.NeonLime,
                LanSessionState.HostingLobby or LanSessionState.Connecting => DiscoUiKit.AccentCyan,
                LanSessionState.Disconnected => DiscoUiKit.AccentRed,
                _ => DiscoUiKit.TextMuted
            };
            _lanStatusBorder.color = stColor;
            _lanStatusTxt.color = stColor;
            string pingStr = lan.IsConnected ? $"  |  Ping: {lan.PingMs} ms" : "";
            _lanStatusTxt.text = $"[{lan.State.ToString().ToUpperInvariant()}]  {lan.LastStatusMessage}{pingStr}";

            // Host Pane live updates
            bool isHosting = lan.Role == LanRole.Host;
            _btnCreateRoomFill.color = isHosting ? DiscoUiKit.AccentRed : DiscoUiKit.NeonLime;
            _btnCreateRoomBorder.color = isHosting ? DiscoUiKit.AccentRed : DiscoUiKit.NeonLime;
            _btnCreateRoomTxt.color = isHosting ? DiscoUiKit.TextPrimary : DiscoUiKit.DarkOnLime;
            _btnCreateRoomTxt.text = isHosting ? "CLOSE ROOM" : "CREATE ROOM";

            _hostIpBannerTxt.text = $"IP: {localIp}   |   PORT: {shownPort}   |   1-PC TEST: 127.0.0.1";

            NationInfo hostNat = NationCatalog.GetById(_hostNationId);
            _hostCardBlueFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(hostNat.Id);
            _hostCardBlueName.text = hostNat.DisplayName;
            _hostCardBlueSkill.text = $"Skill: {_hostSkillId}  |  HOST READY";

            bool hasClient = isHosting && lan.Lobby.ClientConnected;
            bool clientReady = hasClient && lan.Lobby.ClientReady;
            NationInfo cliNat = NationCatalog.GetById(hasClient ? lan.Lobby.ClientNationId : "France");
            _hostCardRedFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(cliNat.Id);
            _hostCardRedFlag.color = hasClient ? Color.white : new Color(1f, 1f, 1f, 0.25f);
            _hostCardRedName.text = hasClient ? cliNat.DisplayName : "Waiting for Client...";
            _hostCardRedName.color = hasClient ? DiscoUiKit.TextPrimary : DiscoUiKit.TextMuted;
            _hostCardRedSkill.text = hasClient ? $"Skill: {lan.Lobby.ClientSkillId}" : "Open another instance or LAN PC";
            _hostCardRedStatus.text = !isHosting
                ? "CLICK 'CREATE ROOM' FIRST"
                : (!hasClient ? "LISTENING ON LAN..." : (clientReady ? "CLIENT READY!" : "JOINED - WAITING FOR READY"));
            _hostCardRedStatus.color = clientReady ? DiscoUiKit.NeonLime : (hasClient ? DiscoUiKit.AccentGold : DiscoUiKit.TextMuted);

            string ggStr = _hostGoldenGoal ? "Golden Goal ON" : "Draw Allowed";
            _hostSummaryTxt.text =
                $"Arena: {_hostArenaId}   |   Format: {_hostTeamSize}v{_hostTeamSize}   |   Length: {_hostMatchMinutes} min   |   {ggStr}\n" +
                (hasClient ? $"Connected Client: {lan.RemoteEndPoint}   |   RTT Ping: {lan.PingMs} ms" : $"UDP Auto-Discovery Active on Port {(_game.AppConfig?.lanDiscoveryPort ?? 7778)}");

            bool canStart = isHosting && hasClient && clientReady;
            _hostStartBtn.interactable = canStart;
            _hostStartFill.color = canStart ? DiscoUiKit.NeonLime : DiscoUiKit.CardFillDark;
            _hostStartBorder.color = canStart ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
            _hostStartTxt.color = canStart ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextMuted;
            _hostStartTxt.text = canStart
                ? "START LAN MATCH ->"
                : (!isHosting ? "CREATE ROOM TO HOST LAN MATCH" : (!hasClient ? "WAITING FOR CLIENT TO JOIN..." : "WAITING FOR CLIENT TO CLICK READY..."));

            // Join Pane live updates: Discovered rooms
            IReadOnlyList<LanDiscoveredRoom> rooms = lan.DiscoveredRooms;
            int shownRooms = Math.Min(rooms.Count, _discoveredRows.Count);
            _discoveryEmptyTxt.gameObject.SetActive(shownRooms == 0);
            for (int i = 0; i < _discoveredRows.Count; i++)
            {
                bool vis = i < shownRooms;
                _discoveredRows[i].RowObject.SetActive(vis);
                if (vis)
                {
                    LanDiscoveredRoom r = rooms[i];
                    _discoveredRows[i].HostIp = r.HostIp;
                    _discoveredRows[i].TcpPort = r.TcpPort;
                    _discoveredRows[i].InfoText.text = $"{r.RoomName}   |   {r.HostIp}:{r.TcpPort}   |   {r.HostNationId}   |   {r.TeamSize}v{r.TeamSize}   |   {r.ArenaId}";
                }
            }

            bool clientBusy = lan.Role == LanRole.Client &&
                              (lan.State == LanSessionState.Connecting || lan.State == LanSessionState.ConnectedLobby);
            bool clientConnected = lan.Role == LanRole.Client && lan.IsConnected;

            _btnConnectFill.color = clientBusy ? DiscoUiKit.AccentRed : DiscoUiKit.NeonLime;
            _btnConnectBorder.color = clientBusy ? DiscoUiKit.AccentRed : DiscoUiKit.NeonLime;
            _btnConnectTxt.color = clientBusy ? DiscoUiKit.TextPrimary : DiscoUiKit.DarkOnLime;
            _btnConnectTxt.text = clientBusy ? "DISCONNECT" : "CONNECT ->";

            if (clientConnected)
            {
                LanLobbyConfig lb = lan.Lobby;
                NationInfo hNat = NationCatalog.GetById(lb.HostNationId);
                NationInfo cNat = NationCatalog.GetById(_joinNationId);
                _joinLobbySyncTxt.text =
                    $"Room: {lb.RoomName}  ({lan.RemoteEndPoint}  |  Ping: {lan.PingMs} ms)\n" +
                    $"Matchup: {hNat.DisplayName} [BLUE - HOST]  VS  {cNat.DisplayName} [RED - YOU]\n" +
                    $"Arena: {lb.ArenaId}   |   Format: {lb.TeamSize}v{lb.TeamSize}   |   Length: {lb.MatchMinutes} min   |   Host Skill: {lb.HostSkillId}\n" +
                    (_joinReady ? "Status: YOU ARE READY! Waiting for Host to start match..." : "Status: Pick your Nation & Skill, then click READY UP!");
            }
            else if (lan.Role == LanRole.Client && lan.State == LanSessionState.Connecting)
            {
                _joinLobbySyncTxt.text = $"Connecting to {lan.RemoteEndPoint}...\nPlease ensure Host clicked CREATE ROOM and firewall allows TCP {shownPort}.";
            }
            else
            {
                _joinLobbySyncTxt.text = !string.IsNullOrEmpty(lan.LastErrorMessage)
                    ? $"Last Notice: {lan.LastErrorMessage}\n\nSelect a room from the list or enter Host IP (127.0.0.1 for 1-PC test) and click CONNECT."
                    : "Not connected to a Host room yet.\nSelect a discovered LAN room or enter Host IP & Port (default 127.0.0.1 : 7777).";
            }

            _joinReadyBtn.interactable = clientConnected;
            if (!clientConnected)
            {
                _joinReadyFill.color = DiscoUiKit.CardFillDark;
                _joinReadyBorder.color = DiscoUiKit.BorderSubtle;
                _joinReadyTxt.color = DiscoUiKit.TextMuted;
                _joinReadyTxt.text = "CONNECT TO HOST FIRST";
            }
            else if (_joinReady)
            {
                _joinReadyFill.color = DiscoUiKit.CardSelectedLime;
                _joinReadyBorder.color = DiscoUiKit.NeonLime;
                _joinReadyTxt.color = DiscoUiKit.NeonLime;
                _joinReadyTxt.text = "READY! (CLICK TO CANCEL)";
            }
            else
            {
                _joinReadyFill.color = DiscoUiKit.NeonLime;
                _joinReadyBorder.color = DiscoUiKit.NeonLime;
                _joinReadyTxt.color = DiscoUiKit.DarkOnLime;
                _joinReadyTxt.text = "READY UP ->";
            }
        }

        private static void StyleIntPills(List<(int Val, Image Fill, Image Border, TMP_Text Lbl)> list, int selected)
        {
            for (int i = 0; i < list.Count; i++)
            {
                bool on = list[i].Val == selected;
                list[i].Fill.color = on ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
                list[i].Border.color = on ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
                list[i].Lbl.color = on ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextPrimary;
            }
        }

        private static void StyleStringPills(List<(string Val, Image Fill, Image Border, TMP_Text Lbl)> list, string selected)
        {
            for (int i = 0; i < list.Count; i++)
            {
                bool on = string.Equals(list[i].Val, selected, StringComparison.OrdinalIgnoreCase);
                list[i].Fill.color = on ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
                list[i].Border.color = on ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
                list[i].Lbl.color = on ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextPrimary;
            }
        }

        private static int ParsePortOrDefault(string raw, int fallback)
        {
            if (int.TryParse(raw?.Trim(), out int p) && p >= 1024 && p <= 65535)
                return p;
            return fallback;
        }
    }
}
