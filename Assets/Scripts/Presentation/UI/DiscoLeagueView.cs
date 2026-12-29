using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation.UI
{
    /// <summary>
    /// [Màn hình 3 & 4: League Season Entry + League Standings Hub (Round 1 of 14)]
    /// Đồng bộ 100% với LeagueSeasonManager ở tầng Core:
    /// - Entry: Chọn đội tuyển, Random Map System (AUTO-SHUFFLE ON), 3v3/4v4, Easy/Normal/Hard, 5 MIN FIXED, 4 Skill -> START THE SEASON.
    /// - Hub: Next Match Banner, 3 tab chạy thật (TABLE 8 đội + 6 tiêu chí phụ, ROUNDS 14 vòng, TOP SCORERS) -> PLAY ROUND X!
    /// </summary>
    public sealed class DiscoLeagueView
    {
        public GameObject EntryRoot { get; }
        public GameObject HubRoot { get; }

        public string SelectedNationId { get; private set; } = "Brazil";
        public int SelectedTeamSize { get; private set; } = 3;
        public AIDifficulty SelectedDifficulty { get; private set; } = AIDifficulty.Easy;
        public string SelectedSkillId { get; private set; } = "Screamer";

        private readonly Action _playClick;

        // Entry controls
        private readonly List<DiscoUiKit.NationTileRefs> _entryNations = new List<DiscoUiKit.NationTileRefs>();
        private readonly TMP_Text _entryNationHdr;
        private readonly Image _entryNationFlag;
        private readonly List<(int Val, Image Fill, Image Border, TMP_Text Txt)> _teamBtns = new List<(int, Image, Image, TMP_Text)>();
        private readonly List<(AIDifficulty Val, Image Fill, Image Border, TMP_Text Txt)> _diffBtns = new List<(AIDifficulty, Image, Image, TMP_Text)>();
        private readonly List<(string Val, Image Fill, Image Border, TMP_Text Txt)> _skillBtns = new List<(string, Image, Image, TMP_Text)>();

        // Hub controls
        private readonly TMP_Text _hubRoundTitle;
        private readonly TMP_Text _hubSubtitle;
        private readonly TMP_Text _bannerRoundTag;
        private readonly Image _bannerHomeFlag;
        private readonly TMP_Text _bannerHomeName;
        private readonly Image _bannerAwayFlag;
        private readonly TMP_Text _bannerAwayName;
        private readonly TMP_Text _bannerArenaTxt;
        private readonly TMP_Text _playRoundBtnTxt;

        private readonly List<(int Tab, Image Fill, Image Border, TMP_Text Txt)> _hubTabBtns = new List<(int, Image, Image, TMP_Text)>();
        private readonly GameObject _tabTablePane;
        private readonly GameObject _tabRoundsPane;
        private readonly GameObject _tabScorersPane;

        private readonly List<StandingRowUi> _standingRows = new List<StandingRowUi>();
        private readonly TMP_Text _roundsHeaderTxt;
        private readonly TMP_Text _roundsBodyTxt;
        private readonly TMP_Text _scorersBodyTxt;
        private int _activeHubTab; // 0=TABLE, 1=ROUNDS, 2=TOP SCORERS
        private int _viewingRound = 1;
        private LeagueSeasonManager _boundLeague;

        private sealed class StandingRowUi
        {
            public Image Bg;
            public Image Border;
            public TMP_Text Rank;
            public Image Flag;
            public TMP_Text Nation;
            public GameObject YouBadge;
            public TMP_Text StatsCols;
            public TMP_Text Pts;
        }

        private static readonly (string Id, string Short)[] SkillChoices =
        {
            ("Screamer", "Screamer"),
            ("AccelerationBurst", "AccelBurst"),
            ("PhenomenalPass", "PhenomPass"),
            ("MagneticShield", "MagShield")
        };

        public DiscoLeagueView(
            Transform parent,
            Action onMainMenu,
            Action onSwitchToFriendly,
            Action onStartSeason,
            Action onNewLeague,
            Action onPlayRound,
            Action playClick)
        {
            _playClick = playClick;

            // ==================== SUB-SCREEN A: LEAGUE ENTRY (MOCKUP 3) ====================
            EntryRoot = DiscoUiKit.CreateFullOverlay(parent, "Screen_LeagueEntry", DiscoUiKit.BgDark, withBackdrop: true);
            GameObject eCard = DiscoUiKit.CreateRoundedBox(EntryRoot.transform, "LeagueEntryCard", Vector2.zero, new Vector2(1790f, 990f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle);

            DiscoUiKit.CreatePillButton(eCard.transform, "BtnMenu", "<- MAIN MENU", new Vector2(-775f, 444f), new Vector2(175f, 46f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () => { _playClick?.Invoke(); onMainMenu?.Invoke(); });
            DiscoUiKit.CreatePillButton(eCard.transform, "TabFriendly", "FRIENDLY MATCH", new Vector2(-545f, 444f), new Vector2(200f, 44f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, DiscoUiKit.TextMuted, 15f, () => { _playClick?.Invoke(); onSwitchToFriendly?.Invoke(); });
            DiscoUiKit.CreateBadge(eCard.transform, "TabLeagueActive", "LEAGUE", new Vector2(-360f, 444f), new Vector2(138f, 44f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15.5f);

            DiscoUiKit.CreateBadge(eCard.transform, "BadgeEntry", "SEASON ENTRY", new Vector2(655f, 444f), new Vector2(168f, 38f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15f);
            DiscoUiKit.CreateTopMiniLogo(eCard.transform, new Vector2(810f, 444f));

            DiscoUiKit.CreateLabel(eCard.transform, "EntryTitle", "LEAGUE", new Vector2(-545f, 366f), new Vector2(640f, 58f), 48f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(eCard.transform, "EntrySub", "Choose your nation, team size and difficulty. They stay the same for the whole season.", new Vector2(-390f, 322f), new Vector2(950f, 30f), 18f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);
            DiscoUiKit.CreateRoundedBox(eCard.transform, "DivTop", new Vector2(0f, 294f), new Vector2(1700f, 2f), DiscoUiKit.BorderSubtle, Color.clear);

            // 01 YOUR NATIONAL TEAM (Left 4x2 grid)
            DiscoUiKit.CreateLabel(eCard.transform, "Sec01", "01  YOUR NATIONAL TEAM", new Vector2(-695f, 258f), new Vector2(340f, 26f), 15.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);
            _entryNationHdr = DiscoUiKit.CreateLabel(eCard.transform, "NatHdr", "Brazil", new Vector2(-725f, 220f), new Vector2(270f, 36f), 30f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            _entryNationFlag = DiscoUiKit.CreateImage(eCard.transform, "NatFlag", null, new Vector2(-545f, 222f), new Vector2(46f, 30f));
            DiscoUiKit.CreateBadge(eCard.transform, "BadgePuck", "PLAYER PUCK", new Vector2(-415f, 222f), new Vector2(150f, 32f), new Color(0.11f, 0.25f, 0.45f, 0.95f), DiscoUiKit.AccentCyan, 13.5f);

            float tileW = 248f, tileH = 122f, gapX = 18f, gapY = 18f;
            for (int i = 0; i < NationCatalog.All.Count; i++)
            {
                NationInfo nation = NationCatalog.All[i];
                int col = i % 4;
                int row = i / 4;
                Vector2 pos = new Vector2(-735f + col * (tileW + gapX), 124f - row * (tileH + gapY));
                var tile = DiscoUiKit.CreateNationTile(eCard.transform, nation, pos, new Vector2(tileW, tileH), () =>
                {
                    _playClick?.Invoke();
                    SelectedNationId = nation.Id;
                    RefreshEntryVisuals();
                });
                _entryNations.Add(tile);
            }

            // 02 MAP SELECTION — RANDOM MAP SYSTEM (Right Card)
            DiscoUiKit.CreateLabel(eCard.transform, "Sec02", "02  MAP SELECTION", new Vector2(560f, 258f), new Vector2(340f, 26f), 15.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(eCard.transform, "MapSubHdr", "Random Map System", new Vector2(560f, 220f), new Vector2(340f, 36f), 26f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);

            GameObject rndCard = DiscoUiKit.CreateRoundedBox(eCard.transform, "RandomMapCard", new Vector2(575f, 54f), new Vector2(540f, 266f), DiscoUiKit.CardFillDark, DiscoUiKit.NeonLime, isPill: false);
            DiscoUiKit.CreateImage(rndCard.transform, "RndArt", ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_RandomMapThumb"), new Vector2(0f, 44f), new Vector2(520f, 168f), preserveAspect: false);
            DiscoUiKit.CreateLabel(rndCard.transform, "RndTitle", "RANDOM MAP (EACH ROUND)", new Vector2(-12f, -48f), new Vector2(490f, 28f), 18.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(rndCard.transform, "RndDesc", "Different arena selected randomly for every match of the season across all 5 pitches.", new Vector2(-12f, -78f), new Vector2(490f, 36f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);
            DiscoUiKit.CreateBadge(rndCard.transform, "BadgeShuffle", "* AUTO-SHUFFLE ON", new Vector2(-148f, -108f), new Vector2(210f, 28f), DiscoUiKit.CardSelectedLime, DiscoUiKit.NeonLime, 13.5f);

            // 03 MATCH RULES (Bottom strip)
            DiscoUiKit.CreateRoundedBox(eCard.transform, "DivMidH", new Vector2(0f, -118f), new Vector2(1700f, 2f), DiscoUiKit.BorderSubtle, Color.clear);
            DiscoUiKit.CreateLabel(eCard.transform, "Sec03", "03  MATCH RULES", new Vector2(-695f, -150f), new Vector2(340f, 26f), 15.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);

            DiscoUiKit.CreateLabel(eCard.transform, "LblTeam", "TEAM SIZE", new Vector2(-775f, -188f), new Vector2(180f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            AddEntryTeamBtn(eCard.transform, 3, "3 vs 3", new Vector2(-780f, -230f), new Vector2(172f, 54f));
            AddEntryTeamBtn(eCard.transform, 4, "4 vs 4", new Vector2(-598f, -230f), new Vector2(172f, 54f));

            DiscoUiKit.CreateLabel(eCard.transform, "LblDiff", "AI DIFFICULTY", new Vector2(-330f, -188f), new Vector2(220f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            AddEntryDiffBtn(eCard.transform, AIDifficulty.Easy,   "Easy",   new Vector2(-355f, -230f), new Vector2(158f, 54f));
            AddEntryDiffBtn(eCard.transform, AIDifficulty.Normal, "Normal", new Vector2(-188f, -230f), new Vector2(158f, 54f));
            AddEntryDiffBtn(eCard.transform, AIDifficulty.Hard,   "Hard",   new Vector2(-21f,  -230f), new Vector2(158f, 54f));

            DiscoUiKit.CreateLabel(eCard.transform, "LblLen", "MATCH LENGTH", new Vector2(360f, -188f), new Vector2(220f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateBadge(eCard.transform, "BadgeFixed5Min", "5 MIN   FIXED", new Vector2(545f, -230f), new Vector2(580f, 54f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 18f);

            // Compact 4-Skill Selector row
            DiscoUiKit.CreateLabel(eCard.transform, "LblSkill", "PLAYER #7 SKILL [E / RMB]:", new Vector2(-725f, -314f), new Vector2(280f, 26f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < SkillChoices.Length; i++)
            {
                string sid = SkillChoices[i].Id;
                DiscoUiKit.CreatePillButton(eCard.transform, $"LSkill_{sid}", SkillChoices[i].Short, new Vector2(-475f + i * 164f, -314f), new Vector2(152f, 42f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15f, () =>
                {
                    _playClick?.Invoke();
                    SelectedSkillId = sid;
                    RefreshEntryVisuals();
                }, out Image f, out Image b, out TMP_Text t, fullPill: false);
                _skillBtns.Add((sid, f, b, t));
            }

            DiscoUiKit.CreateRoundedBox(eCard.transform, "DivBot", new Vector2(0f, -384f), new Vector2(1700f, 2f), DiscoUiKit.BorderSubtle, Color.clear);
            DiscoUiKit.CreateLabel(eCard.transform, "EntryFooter", "Play a full season: 14 matches, every nation twice (home and away). Win 3 pts - Draw 1 pt - Loss 0 pts. Every match lasts 5 minutes.", new Vector2(-280f, -438f), new Vector2(1180f, 34f), 16.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);
            DiscoUiKit.CreatePillButton(eCard.transform, "BtnStartSeason", "START THE SEASON ->", new Vector2(692f, -438f), new Vector2(310f, 64f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 21f, () =>
            {
                _playClick?.Invoke();
                onStartSeason?.Invoke();
            }, fullPill: true);

            // ==================== SUB-SCREEN B: LEAGUE STANDINGS HUB (MOCKUP 4) ====================
            HubRoot = DiscoUiKit.CreateFullOverlay(parent, "Screen_LeagueHub", DiscoUiKit.BgDark, withBackdrop: true);
            GameObject hCard = DiscoUiKit.CreateRoundedBox(HubRoot.transform, "LeagueHubCard", Vector2.zero, new Vector2(1790f, 990f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle);

            DiscoUiKit.CreatePillButton(hCard.transform, "HubMenuBtn", "<- MAIN MENU", new Vector2(-775f, 444f), new Vector2(175f, 46f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () => { _playClick?.Invoke(); onMainMenu?.Invoke(); });
            DiscoUiKit.CreateBadge(hCard.transform, "BadgeStandings", "LEAGUE STANDINGS", new Vector2(620f, 444f), new Vector2(215f, 38f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15f);
            DiscoUiKit.CreateTopMiniLogo(hCard.transform, new Vector2(810f, 444f));

            _hubRoundTitle = DiscoUiKit.CreateLabel(hCard.transform, "RoundHdr", "ROUND 1 OF 14", new Vector2(-545f, 374f), new Vector2(650f, 54f), 44f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            _hubSubtitle = DiscoUiKit.CreateLabel(hCard.transform, "RoundSub", "FIRST HALF - Brazil - Easy - 3 vs 3 - 5 min matches", new Vector2(-415f, 334f), new Vector2(910f, 28f), 17f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

            // Next Match Banner (Glowing Cyan/Lime border)
            GameObject banner = DiscoUiKit.CreateRoundedBox(hCard.transform, "NextMatchBanner", new Vector2(0f, 250f), new Vector2(1700f, 114f), DiscoUiKit.CardFillDark, DiscoUiKit.AccentCyan, isPill: false);
            _bannerRoundTag = DiscoUiKit.CreateLabel(banner.transform, "Tag", "NEXT MATCH - ROUND 1", new Vector2(-650f, 34f), new Vector2(360f, 22f), 14f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);
            _bannerHomeFlag = DiscoUiKit.CreateImage(banner.transform, "HomeFlag", null, new Vector2(-780f, -8f), new Vector2(68f, 46f));
            _bannerHomeName = DiscoUiKit.CreateLabel(banner.transform, "HomeName", "Brazil", new Vector2(-595f, 0f), new Vector2(280f, 38f), 28f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateBadge(banner.transform, "HomeTag", "1 PLAYER PUCK", new Vector2(-435f, 0f), new Vector2(150f, 30f), new Color(0.10f, 0.24f, 0.44f, 0.95f), DiscoUiKit.AccentCyan, 13f);

            DiscoUiKit.CreateLabel(banner.transform, "VsTxt", "VS", new Vector2(0f, 12f), new Vector2(120f, 48f), 38f, DiscoUiKit.AccentMagenta, TextAlignmentOptions.Center, FontStyles.Bold);
            _bannerArenaTxt = DiscoUiKit.CreateLabel(banner.transform, "ArenaTxt", "Arena: Classic Grass (Random Map)", new Vector2(0f, -32f), new Vector2(520f, 26f), 15.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Center);

            DiscoUiKit.CreateBadge(banner.transform, "AwayTag", "AI OPPONENT", new Vector2(435f, 0f), new Vector2(145f, 30f), new Color(0.38f, 0.12f, 0.18f, 0.95f), DiscoUiKit.AccentRed, 13f);
            _bannerAwayName = DiscoUiKit.CreateLabel(banner.transform, "AwayName", "France", new Vector2(600f, 0f), new Vector2(260f, 38f), 28f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Right, FontStyles.Bold);
            _bannerAwayFlag = DiscoUiKit.CreateImage(banner.transform, "AwayFlag", null, new Vector2(780f, -8f), new Vector2(68f, 46f));

            // 3 Hub Tabs: TABLE | ROUNDS | TOP SCORERS
            AddHubTab(hCard.transform, 0, "TABLE",       new Vector2(-775f, 152f), new Vector2(130f, 42f));
            AddHubTab(hCard.transform, 1, "ROUNDS",      new Vector2(-635f, 152f), new Vector2(138f, 42f));
            AddHubTab(hCard.transform, 2, "TOP SCORERS", new Vector2(-470f, 152f), new Vector2(175f, 42f));

            // Main content area frame
            GameObject tabArea = DiscoUiKit.CreateRoundedBox(hCard.transform, "TabContentFrame", new Vector2(0f, -124f), new Vector2(1700f, 496f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, isPill: false);

            // Tab 0: TABLE (8 rows + 3-1-0 Tie-Breakers card)
            _tabTablePane = new GameObject("Tab_Table", typeof(RectTransform));
            _tabTablePane.transform.SetParent(tabArea.transform, false);
            DiscoUiKit.StretchFull(_tabTablePane.GetComponent<RectTransform>());
            BuildStandingsTable(_tabTablePane.transform);

            // Tab 1: ROUNDS
            _tabRoundsPane = new GameObject("Tab_Rounds", typeof(RectTransform));
            _tabRoundsPane.transform.SetParent(tabArea.transform, false);
            DiscoUiKit.StretchFull(_tabRoundsPane.GetComponent<RectTransform>());
            DiscoUiKit.CreatePillButton(_tabRoundsPane.transform, "BtnPrevR", "< PREV", new Vector2(-680f, 206f), new Vector2(120f, 38f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 14.5f, () =>
            {
                _playClick?.Invoke();
                _viewingRound = Mathf.Max(1, _viewingRound - 1);
                RefreshRoundsTab();
            });
            _roundsHeaderTxt = DiscoUiKit.CreateLabel(_tabRoundsPane.transform, "RoundsHdr", "ROUND 1 FIXTURES", new Vector2(0f, 206f), new Vector2(720f, 36f), 22f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);
            DiscoUiKit.CreatePillButton(_tabRoundsPane.transform, "BtnNextR", "NEXT >", new Vector2(680f, 206f), new Vector2(120f, 38f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 14.5f, () =>
            {
                _playClick?.Invoke();
                _viewingRound = Mathf.Min(LeagueSeasonManager.TotalRounds, _viewingRound + 1);
                RefreshRoundsTab();
            });
            _roundsBodyTxt = DiscoUiKit.CreateLabel(_tabRoundsPane.transform, "RoundsBody", "", new Vector2(0f, -24f), new Vector2(1580f, 380f), 21f, DiscoUiKit.TextPrimary, TextAlignmentOptions.TopLeft);

            // Tab 2: TOP SCORERS
            _tabScorersPane = new GameObject("Tab_Scorers", typeof(RectTransform));
            _tabScorersPane.transform.SetParent(tabArea.transform, false);
            DiscoUiKit.StretchFull(_tabScorersPane.GetComponent<RectTransform>());
            DiscoUiKit.CreateLabel(_tabScorersPane.transform, "ScorersHdr", "GOLDEN BOOT RACE - TOP SCORERS", new Vector2(0f, 206f), new Vector2(900f, 36f), 22f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);
            _scorersBodyTxt = DiscoUiKit.CreateLabel(_tabScorersPane.transform, "ScorersBody", "", new Vector2(0f, -24f), new Vector2(1500f, 380f), 21f, DiscoUiKit.TextPrimary, TextAlignmentOptions.TopLeft);

            // Footer Bar
            DiscoUiKit.CreatePillButton(hCard.transform, "BtnExitMenu", "EXIT TO MAIN MENU", new Vector2(-735f, -432f), new Vector2(230f, 54f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () => { _playClick?.Invoke(); onMainMenu?.Invoke(); });
            DiscoUiKit.CreatePillButton(hCard.transform, "BtnNewLeague", "NEW LEAGUE", new Vector2(-10f, -432f), new Vector2(180f, 54f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () => { _playClick?.Invoke(); onNewLeague?.Invoke(); });
            DiscoUiKit.CreatePillButton(hCard.transform, "BtnPlayRound", "PLAY ROUND 1 ->", new Vector2(692f, -432f), new Vector2(305f, 64f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 22f, () => { _playClick?.Invoke(); onPlayRound?.Invoke(); }, out _, out _, out _playRoundBtnTxt, fullPill: true);

            RefreshEntryVisuals();
            SwitchHubTab(0);
        }

        private void BuildStandingsTable(Transform parent)
        {
            // Column headers
            DiscoUiKit.CreateLabel(parent, "ColNation", "NATION", new Vector2(-660f, 218f), new Vector2(320f, 26f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(parent, "ColStats", "P          W          D          L          GF         GA         GD", new Vector2(230f, 218f), new Vector2(820f, 26f), 14.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Right, FontStyles.Bold);
            DiscoUiKit.CreateLabel(parent, "ColPts", "PTS", new Vector2(745f, 218f), new Vector2(90f, 26f), 14.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Right, FontStyles.Bold);

            for (int i = 0; i < 8; i++)
            {
                float y = 178f - i * 40f;
                GameObject row = DiscoUiKit.CreateRoundedBox(parent, $"Row_{i}", new Vector2(0f, y), new Vector2(1656f, 36f), i % 2 == 0 ? new Color(0.08f, 0.11f, 0.18f, 0.55f) : Color.clear, Color.clear, out Image bg, out Image border, isPill: false);

                TMP_Text rank = DiscoUiKit.CreateLabel(row.transform, "Rank", (i + 1).ToString(), new Vector2(-800f, 0f), new Vector2(36f, 28f), 16.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
                Image flag = DiscoUiKit.CreateImage(row.transform, "Flag", null, new Vector2(-750f, 0f), new Vector2(36f, 24f));
                TMP_Text nation = DiscoUiKit.CreateLabel(row.transform, "Nation", "Nation", new Vector2(-590f, 0f), new Vector2(250f, 28f), 17.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
                GameObject you = DiscoUiKit.CreateBadge(row.transform, "YouBadge", "YOU", new Vector2(-430f, 0f), new Vector2(62f, 24f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 13f);
                you.SetActive(false);
                TMP_Text stats = DiscoUiKit.CreateLabel(row.transform, "Stats", "0          0          0          0          0          0          0", new Vector2(230f, 0f), new Vector2(820f, 28f), 16.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Right);
                TMP_Text pts = DiscoUiKit.CreateLabel(row.transform, "Pts", "0", new Vector2(745f, 0f), new Vector2(90f, 28f), 18.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Right, FontStyles.Bold);

                _standingRows.Add(new StandingRowUi { Bg = bg, Border = border, Rank = rank, Flag = flag, Nation = nation, YouBadge = you, StatsCols = stats, Pts = pts });
            }

            // 3-1-0 Points and Tie-Breakers card (exact match to Mockup 4)
            GameObject tb = DiscoUiKit.CreateRoundedBox(parent, "TieBreakersBox", new Vector2(0f, -184f), new Vector2(1656f, 88f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, isPill: false);
            DiscoUiKit.CreateLabel(tb.transform, "TbHdr", "3-1-0  POINTS AND TIE-BREAKERS", new Vector2(-600f, 24f), new Vector2(420f, 24f), 14.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(tb.transform, "TbSub", "Win 3 pts - Draw 1 pt - Loss 0 pts. When teams finish level, the order is decided by:", new Vector2(-340f, 2f), new Vector2(940f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);
            DiscoUiKit.CreateLabel(tb.transform, "TbList", "[1] Points    [2] Wins    [3] Goal difference    [4] Goals scored    [5] Head-to-head points between tied teams    [6] Draw of lots", new Vector2(-10f, -24f), new Vector2(1600f, 24f), 14.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);
        }

        private void AddEntryTeamBtn(Transform p, int val, string lbl, Vector2 pos, Vector2 size)
        {
            DiscoUiKit.CreatePillButton(p, $"LTeam_{val}", lbl, pos, size, DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 18f, () =>
            {
                _playClick?.Invoke();
                SelectedTeamSize = val;
                RefreshEntryVisuals();
            }, out Image f, out Image b, out TMP_Text t, fullPill: false);
            _teamBtns.Add((val, f, b, t));
        }

        private void AddEntryDiffBtn(Transform p, AIDifficulty val, string lbl, Vector2 pos, Vector2 size)
        {
            DiscoUiKit.CreatePillButton(p, $"LDiff_{val}", lbl, pos, size, DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 17.5f, () =>
            {
                _playClick?.Invoke();
                SelectedDifficulty = val;
                RefreshEntryVisuals();
            }, out Image f, out Image b, out TMP_Text t, fullPill: false);
            _diffBtns.Add((val, f, b, t));
        }

        private void AddHubTab(Transform p, int idx, string lbl, Vector2 pos, Vector2 size)
        {
            DiscoUiKit.CreatePillButton(p, $"HubTab_{idx}", lbl, pos, size, DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () =>
            {
                _playClick?.Invoke();
                SwitchHubTab(idx);
            }, out Image f, out Image b, out TMP_Text t, fullPill: false);
            _hubTabBtns.Add((idx, f, b, t));
        }

        public void SwitchHubTab(int tabIdx)
        {
            _activeHubTab = tabIdx;
            if (_tabTablePane != null) _tabTablePane.SetActive(tabIdx == 0);
            if (_tabRoundsPane != null) _tabRoundsPane.SetActive(tabIdx == 1);
            if (_tabScorersPane != null) _tabScorersPane.SetActive(tabIdx == 2);

            foreach (var tb in _hubTabBtns)
            {
                bool active = tb.Tab == tabIdx;
                tb.Fill.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
                tb.Border.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
                tb.Txt.color = active ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextPrimary;
            }
        }

        public void RefreshEntryVisuals()
        {
            NationInfo n = NationCatalog.GetById(SelectedNationId);
            if (_entryNationHdr != null) _entryNationHdr.text = n.DisplayName;
            if (_entryNationFlag != null) _entryNationFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(n.Id);

            foreach (var tile in _entryNations) DiscoUiKit.SetNationTileSelected(tile, tile.NationId == SelectedNationId);
            foreach (var x in _teamBtns) ApplyToggle(x.Fill, x.Border, x.Txt, x.Val == SelectedTeamSize);
            foreach (var x in _diffBtns) ApplyToggle(x.Fill, x.Border, x.Txt, x.Val == SelectedDifficulty);
            foreach (var x in _skillBtns) ApplyToggle(x.Fill, x.Border, x.Txt, x.Val == SelectedSkillId);
        }

        public void RefreshHub(LeagueSeasonManager league)
        {
            _boundLeague = league;
            if (league == null) return;

            _viewingRound = Mathf.Clamp(league.CurrentRound, 1, LeagueSeasonManager.TotalRounds);
            NationInfo playerN = NationCatalog.GetById(league.PlayerNationId);
            string halfLabel = league.CurrentRound <= 7 ? "FIRST HALF" : "SECOND HALF";

            if (_hubRoundTitle != null)
                _hubRoundTitle.text = league.IsSeasonFinished ? "SEASON COMPLETE (14 OF 14)" : $"ROUND {league.CurrentRound} OF {LeagueSeasonManager.TotalRounds}";

            if (_hubSubtitle != null)
                _hubSubtitle.text = $"{halfLabel}  -  {playerN.DisplayName}  -  {league.Difficulty}  -  {league.TeamSize} vs {league.TeamSize}  -  {league.MatchDurationSeconds / 60} min matches";

            LeagueFixture next = league.GetCurrentPlayerFixture();
            if (next != null)
            {
                NationInfo oppN = NationCatalog.GetById(next.GetOpponentOf(league.PlayerNationId));
                if (_bannerRoundTag != null) _bannerRoundTag.text = $"NEXT MATCH - ROUND {next.roundNumber}";
                if (_bannerHomeFlag != null) _bannerHomeFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(playerN.Id);
                if (_bannerHomeName != null) _bannerHomeName.text = playerN.DisplayName;
                if (_bannerAwayFlag != null) _bannerAwayFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(oppN.Id);
                if (_bannerAwayName != null) _bannerAwayName.text = oppN.DisplayName;
                if (_bannerArenaTxt != null) _bannerArenaTxt.text = $"Arena: {next.arenaId} (Random Map)";
                if (_playRoundBtnTxt != null) _playRoundBtnTxt.text = $"PLAY ROUND {next.roundNumber} ->";
            }
            else
            {
                if (_bannerRoundTag != null) _bannerRoundTag.text = "ALL 14 ROUNDS COMPLETED";
                if (_bannerHomeFlag != null) _bannerHomeFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(playerN.Id);
                if (_bannerHomeName != null) _bannerHomeName.text = playerN.DisplayName;
                if (_bannerAwayName != null) _bannerAwayName.text = "SEASON END";
                if (_bannerArenaTxt != null) _bannerArenaTxt.text = "Start a New League anytime!";
                if (_playRoundBtnTxt != null) _playRoundBtnTxt.text = "START NEW LEAGUE ->";
            }

            // Populate TABLE
            List<LeagueStandingRow> standings = league.ComputeStandings();
            for (int i = 0; i < _standingRows.Count && i < standings.Count; i++)
            {
                LeagueStandingRow r = standings[i];
                StandingRowUi ui = _standingRows[i];
                ui.Rank.text = (i + 1).ToString();
                ui.Flag.sprite = ResourceSpriteCatalog.LoadNationFlag(r.NationId);
                ui.Nation.text = r.DisplayName;
                ui.YouBadge.SetActive(r.IsPlayer);
                ui.StatsCols.text = $"{r.Played,2}         {r.Wins,2}         {r.Draws,2}         {r.Losses,2}         {r.GoalsFor,2}         {r.GoalsAgainst,2}        {r.GoalDifference,3}";
                ui.Pts.text = r.Points.ToString();

                ui.Bg.color = r.IsPlayer ? DiscoUiKit.CardSelectedLime : (i % 2 == 0 ? new Color(0.08f, 0.11f, 0.18f, 0.55f) : Color.clear);
                ui.Border.color = r.IsPlayer ? DiscoUiKit.NeonLime : Color.clear;
            }

            RefreshRoundsTab();
            RefreshScorersTab();
        }

        private void RefreshRoundsTab()
        {
            if (_boundLeague == null) return;
            List<LeagueFixture> fixtures = _boundLeague.GetRoundFixtures(_viewingRound);
            string arenaName = fixtures.Count > 0 ? fixtures[0].arenaId : "Classic";
            if (_roundsHeaderTxt != null)
                _roundsHeaderTxt.text = $"ROUND {_viewingRound} OF {LeagueSeasonManager.TotalRounds}   |   ARENA: {arenaName} (RANDOM MAP)";

            var sb = new StringBuilder();
            for (int i = 0; i < fixtures.Count; i++)
            {
                LeagueFixture f = fixtures[i];
                string h = NationCatalog.GetById(f.homeNationId).DisplayName;
                string a = NationCatalog.GetById(f.awayNationId).DisplayName;
                string youTag = f.Involves(_boundLeague.PlayerNationId) ? "  [YOUR MATCH]" : "";
                string score = f.isPlayed ? $"  {f.homeGoals}  -  {f.awayGoals}  " : "   vs   ";
                sb.AppendLine($"   Match {i + 1}:   {h,-16}{score}{a,-16}{youTag}\n");
            }
            if (_roundsBodyTxt != null) _roundsBodyTxt.text = sb.ToString();
        }

        private void RefreshScorersTab()
        {
            if (_boundLeague == null || _scorersBodyTxt == null) return;
            List<TopScorerEntry> top = _boundLeague.GetTopScorers(10);
            if (top.Count == 0)
            {
                _scorersBodyTxt.text = "\n   No goals scored yet this season. Play Round 1 to open the Golden Boot race!";
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("   RANK   |   PLAYER                 |   NATION            |   GOALS");
            sb.AppendLine("   -------------------------------------------------------------------------");
            for (int i = 0; i < top.Count; i++)
            {
                var s = top[i];
                string nat = NationCatalog.GetById(s.nationId).DisplayName;
                sb.AppendLine($"   #{i + 1,-5} |   {s.playerName,-18} #{s.jerseyNumber,-2} |   {nat,-17} |   {s.goals} goals");
            }
            _scorersBodyTxt.text = sb.ToString();
        }

        private static void ApplyToggle(Image fill, Image border, TMP_Text txt, bool active)
        {
            fill.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
            border.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
            txt.color = active ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextPrimary;
        }
    }
}
