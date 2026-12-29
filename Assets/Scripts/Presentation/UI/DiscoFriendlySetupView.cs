using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DiscoFootball.Core.Domain;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation.UI
{
    /// <summary>
    /// [Màn hình 2: Friendly Match Setup — Bám sát bố cục ảnh mẫu DISCO SOCCER]
    /// 01 YOUR NATIONAL TEAM (8 quốc kỳ) | 02 OPPOSING TEAM (8 quốc kỳ)
    /// 03 MATCH RULES (3v3 / 4v4, Easy / Normal / Hard, 4 MIN / 6 MIN + hàng gọn chọn 4 Skill & Control)
    /// 04 CHOOSE MAP (Đủ 5 sân thật kèm ảnh preview thực tế + Random Map) -> KICK OFF!
    /// </summary>
    public sealed class DiscoFriendlySetupView
    {
        public GameObject Root { get; }

        public string SelectedBlueNation { get; private set; } = "Argentina";
        public string SelectedRedNation { get; private set; } = "Mexico";
        public int SelectedTeamSize { get; private set; } = 3;
        public AIDifficulty SelectedDifficulty { get; private set; } = AIDifficulty.Easy;
        public int SelectedMatchMinutes { get; private set; } = 4;
        public string SelectedArenaId { get; private set; } = "Classic";
        public string SelectedSkillId { get; private set; } = "Screamer";
        public string SelectedControlScheme { get; private set; } = "Hybrid";

        private static readonly (string Id, string Title, string Sub)[] MapChoices =
        {
            ("Classic",     "Classic Grass",  "Clean Turf"),
            ("Ice",         "Winter Ice",     "Ice Patches"),
            ("NeonDisco",   "Disco Futsal",   "Rebound Posts"),
            ("Street",      "Street Pitch",   "4 Bollards"),
            ("NarrowTurbo", "Gold Mini",      "Moving Goals"),
            ("Random",      "Random Map",     "Shuffle Arena")
        };

        private static readonly (string Id, string ShortLabel)[] SkillChoices =
        {
            ("Screamer",          "Screamer"),
            ("AccelerationBurst", "AccelBurst"),
            ("PhenomenalPass",    "PhenomPass"),
            ("MagneticShield",    "MagShield")
        };

        private static readonly string[] ControlChoices = { "Hybrid", "WasdRealTime", "DragFlick" };
        private static readonly string[] ControlLabels = { "Hybrid", "Keyboard", "Mouse" };

        private readonly List<DiscoUiKit.NationTileRefs> _blueTiles = new List<DiscoUiKit.NationTileRefs>();
        private readonly List<DiscoUiKit.NationTileRefs> _redTiles = new List<DiscoUiKit.NationTileRefs>();
        private readonly TMP_Text _blueHeaderNationTxt;
        private readonly Image _blueHeaderFlag;
        private readonly TMP_Text _redHeaderNationTxt;
        private readonly Image _redHeaderFlag;

        private readonly List<(int Val, Image Fill, Image Border, TMP_Text Txt)> _teamBtns = new List<(int, Image, Image, TMP_Text)>();
        private readonly List<(AIDifficulty Val, Image Fill, Image Border, TMP_Text Txt)> _diffBtns = new List<(AIDifficulty, Image, Image, TMP_Text)>();
        private readonly List<(int Val, Image Fill, Image Border, TMP_Text Txt)> _lenBtns = new List<(int, Image, Image, TMP_Text)>();
        private readonly List<(string Val, Image Fill, Image Border, TMP_Text Txt)> _skillBtns = new List<(string, Image, Image, TMP_Text)>();
        private readonly List<(string Val, Image Fill, Image Border, TMP_Text Txt)> _ctrlBtns = new List<(string, Image, Image, TMP_Text)>();
        private readonly List<(string Id, Image Fill, Image Border, GameObject Check, TMP_Text Title)> _mapCards = new List<(string, Image, Image, GameObject, TMP_Text)>();

        private readonly Action _playClick;

        public DiscoFriendlySetupView(
            Transform parent,
            Action onMainMenu,
            Action onSwitchToLeague,
            Action onKickOff,
            Action playClick)
        {
            _playClick = playClick;

            Root = DiscoUiKit.CreateFullOverlay(parent, "Screen_FriendlySetup", DiscoUiKit.BgDark, withBackdrop: true);
            GameObject card = DiscoUiKit.CreateRoundedBox(Root.transform, "FriendlyMainBoard", Vector2.zero, new Vector2(1790f, 990f), DiscoUiKit.PanelSurface, DiscoUiKit.BorderSubtle);

            // Top Nav Bar
            DiscoUiKit.CreatePillButton(card.transform, "BtnMainMenu", "<- MAIN MENU", new Vector2(-775f, 444f), new Vector2(175f, 46f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 15.5f, () => { _playClick?.Invoke(); onMainMenu?.Invoke(); });

            DiscoUiKit.CreateBadge(card.transform, "TabFriendlyActive", "FRIENDLY MATCH", new Vector2(-535f, 444f), new Vector2(205f, 44f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15.5f);
            DiscoUiKit.CreatePillButton(card.transform, "TabLeagueSwitch", "LEAGUE (Random Map)", new Vector2(-285f, 444f), new Vector2(250f, 44f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle, DiscoUiKit.TextMuted, 15f, () => { _playClick?.Invoke(); onSwitchToLeague?.Invoke(); });

            DiscoUiKit.CreateBadge(card.transform, "BadgeMatchSetup", "MATCH SETUP", new Vector2(655f, 444f), new Vector2(158f, 38f), DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 15f);
            DiscoUiKit.CreateTopMiniLogo(card.transform, new Vector2(810f, 444f));

            // Title & Subtitle
            DiscoUiKit.CreateLabel(card.transform, "Title", "FRIENDLY MATCH", new Vector2(-545f, 368f), new Vector2(640f, 58f), 46f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateLabel(card.transform, "Sub", "Choose your nations, match rules, skill, and arena.", new Vector2(-545f, 326f), new Vector2(660f, 30f), 18f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

            // Divider under header
            DiscoUiKit.CreateRoundedBox(card.transform, "DivTop", new Vector2(0f, 300f), new Vector2(1700f, 2f), DiscoUiKit.BorderSubtle, Color.clear);

            // 01 YOUR NATIONAL TEAM (Left)
            DiscoUiKit.CreateLabel(card.transform, "Sec01", "01  YOUR NATIONAL TEAM", new Vector2(-695f, 268f), new Vector2(340f, 26f), 15.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            _blueHeaderNationTxt = DiscoUiKit.CreateLabel(card.transform, "BlueNationHdr", "Argentina", new Vector2(-715f, 232f), new Vector2(290f, 36f), 28f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            _blueHeaderFlag = DiscoUiKit.CreateImage(card.transform, "BlueHdrFlag", null, new Vector2(-520f, 234f), new Vector2(44f, 30f));
            DiscoUiKit.CreateImage(card.transform, "BluePuckBadge", ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_BluePuck"), new Vector2(-60f, 234f), new Vector2(46f, 46f));

            BuildNationGrid(card.transform, startX: -764f, topY: 146f, isBlue: true);

            // Vertical divider between 01 & 02
            DiscoUiKit.CreateRoundedBox(card.transform, "DivMidV", new Vector2(0f, 130f), new Vector2(2f, 315f), DiscoUiKit.BorderSubtle, Color.clear);

            // 02 OPPOSING TEAM (Right)
            DiscoUiKit.CreateLabel(card.transform, "Sec02", "02  OPPOSING TEAM", new Vector2(195f, 268f), new Vector2(340f, 26f), 15.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            _redHeaderNationTxt = DiscoUiKit.CreateLabel(card.transform, "RedNationHdr", "Mexico", new Vector2(175f, 232f), new Vector2(290f, 36f), 28f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            _redHeaderFlag = DiscoUiKit.CreateImage(card.transform, "RedHdrFlag", null, new Vector2(370f, 234f), new Vector2(44f, 30f));
            DiscoUiKit.CreateImage(card.transform, "RedPuckBadge", ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_RedPuck"), new Vector2(822f, 234f), new Vector2(46f, 46f));

            BuildNationGrid(card.transform, startX: 118f, topY: 146f, isBlue: false);

            // Horizontal divider above 03 & 04
            DiscoUiKit.CreateRoundedBox(card.transform, "DivMidH", new Vector2(0f, -38f), new Vector2(1700f, 2f), DiscoUiKit.BorderSubtle, Color.clear);

            // 03 MATCH RULES (Bottom Left)
            DiscoUiKit.CreateLabel(card.transform, "Sec03", "03  MATCH RULES", new Vector2(-695f, -68f), new Vector2(340f, 26f), 15.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);

            // Team Size: 3 vs 3 | 4 vs 4
            DiscoUiKit.CreateLabel(card.transform, "LblTeam", "TEAM SIZE", new Vector2(-780f, -104f), new Vector2(170f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            AddTeamSizeBtn(card.transform, 3, "3 vs 3", new Vector2(-812f, -142f), new Vector2(104f, 48f));
            AddTeamSizeBtn(card.transform, 4, "4 vs 4", new Vector2(-700f, -142f), new Vector2(104f, 48f));

            // AI Difficulty: Easy | Normal | Hard
            DiscoUiKit.CreateLabel(card.transform, "LblDiff", "AI DIFFICULTY", new Vector2(-525f, -104f), new Vector2(210f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            AddDiffBtn(card.transform, AIDifficulty.Easy,   "Easy",   new Vector2(-575f, -142f), new Vector2(102f, 48f));
            AddDiffBtn(card.transform, AIDifficulty.Normal, "Normal", new Vector2(-468f, -142f), new Vector2(102f, 48f));
            AddDiffBtn(card.transform, AIDifficulty.Hard,   "Hard",   new Vector2(-361f, -142f), new Vector2(102f, 48f));

            // Match Length: 4 MIN | 6 MIN
            DiscoUiKit.CreateLabel(card.transform, "LblLen", "MATCH LENGTH", new Vector2(-180f, -104f), new Vector2(180f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            AddLenBtn(card.transform, 4, "4 MIN", new Vector2(-212f, -142f), new Vector2(106f, 48f));
            AddLenBtn(card.transform, 6, "6 MIN", new Vector2(-100f, -142f), new Vector2(106f, 48f));

            // Compact Player #7 Skill (4 Skills - Checklist 1.3) & Control Scheme row
            DiscoUiKit.CreateLabel(card.transform, "LblSkill", "PLAYER #7 SKILL [E / RMB]", new Vector2(-710f, -206f), new Vector2(310f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < SkillChoices.Length; i++)
            {
                string id = SkillChoices[i].Id;
                DiscoUiKit.CreatePillButton(card.transform, $"Skill_{id}", SkillChoices[i].ShortLabel, new Vector2(-802f + i * 124f, -246f), new Vector2(116f, 42f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 14.5f, () =>
                {
                    _playClick?.Invoke();
                    SelectedSkillId = id;
                    RefreshVisuals();
                }, out Image f, out Image b, out TMP_Text t, fullPill: false);
                _skillBtns.Add((id, f, b, t));
            }

            DiscoUiKit.CreateLabel(card.transform, "LblCtrl", "CONTROLS", new Vector2(-245f, -206f), new Vector2(190f, 22f), 14f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < ControlChoices.Length; i++)
            {
                string cid = ControlChoices[i];
                DiscoUiKit.CreatePillButton(card.transform, $"Ctrl_{cid}", ControlLabels[i], new Vector2(-282f + i * 98f, -246f), new Vector2(92f, 42f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 14f, () =>
                {
                    _playClick?.Invoke();
                    SelectedControlScheme = cid;
                    RefreshVisuals();
                }, out Image f, out Image b, out TMP_Text t, fullPill: false);
                _ctrlBtns.Add((cid, f, b, t));
            }

            // 04 CHOOSE MAP (Bottom Right — 5 Real Arenas + Random Map)
            DiscoUiKit.CreateLabel(card.transform, "Sec04", "04  CHOOSE MAP (5 ARENAS + RANDOM)", new Vector2(215f, -68f), new Vector2(380f, 26f), 15.5f, DiscoUiKit.NeonLime, TextAlignmentOptions.Left, FontStyles.Bold);
            BuildMapCards(card.transform);

            // Footer Bar
            DiscoUiKit.CreateRoundedBox(card.transform, "DivBot", new Vector2(0f, -384f), new Vector2(1700f, 2f), DiscoUiKit.BorderSubtle, Color.clear);
            DiscoUiKit.CreateLabel(card.transform, "FooterHint", "Play your way. A tied friendly match goes to golden goal.", new Vector2(-505f, -438f), new Vector2(720f, 34f), 17.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

            DiscoUiKit.CreatePillButton(card.transform, "BtnKickOff", "KICK OFF ->", new Vector2(722f, -438f), new Vector2(260f, 64f), DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, DiscoUiKit.DarkOnLime, 22f, () =>
            {
                _playClick?.Invoke();
                onKickOff?.Invoke();
            }, fullPill: true);

            RefreshVisuals();
        }

        private void BuildNationGrid(Transform parent, float startX, float topY, bool isBlue)
        {
            float tileW = 196f, tileH = 104f, gapX = 16f, gapY = 16f;
            for (int i = 0; i < NationCatalog.All.Count; i++)
            {
                NationInfo nation = NationCatalog.All[i];
                int col = i % 4;
                int row = i / 4;
                Vector2 pos = new Vector2(startX + col * (tileW + gapX), topY - row * (tileH + gapY));

                var tile = DiscoUiKit.CreateNationTile(parent, nation, pos, new Vector2(tileW, tileH), () =>
                {
                    _playClick?.Invoke();
                    if (isBlue) SelectedBlueNation = nation.Id;
                    else SelectedRedNation = nation.Id;
                    RefreshVisuals();
                });

                if (isBlue) _blueTiles.Add(tile);
                else _redTiles.Add(tile);
            }
        }

        private void BuildMapCards(Transform parent)
        {
            float cardW = 266f, cardH = 114f, gapX = 16f, gapY = 14f;
            float baseX = 162f, baseY = -152f;

            for (int i = 0; i < MapChoices.Length; i++)
            {
                var m = MapChoices[i];
                int col = i % 3;
                int row = i / 3;
                Vector2 pos = new Vector2(baseX + col * (cardW + gapX), baseY - row * (cardH + gapY));

                GameObject card = DiscoUiKit.CreateRoundedBox(parent, $"Map_{m.Id}", pos, new Vector2(cardW, cardH), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, out Image fill, out Image border, isPill: false);

                Sprite thumb = m.Id == "Random"
                    ? ResourceSpriteCatalog.LoadDiscoUiSprite("Disco_RandomMapThumb")
                    : ResourceSpriteCatalog.LoadPitchSprite(m.Id);

                var thumbImg = DiscoUiKit.CreateImage(card.transform, "Thumb", thumb, new Vector2(-62f, 0f), new Vector2(120f, 82f), preserveAspect: true);
                thumbImg.color = Color.white;

                TMP_Text titleTxt = DiscoUiKit.CreateLabel(card.transform, "MapTitle", m.Title, new Vector2(62f, 14f), new Vector2(124f, 36f), 15.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
                DiscoUiKit.CreateLabel(card.transform, "MapSub", m.Sub, new Vector2(62f, -18f), new Vector2(124f, 30f), 13.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Left);

                GameObject check = DiscoUiKit.CreateRoundedBox(card.transform, "Check", new Vector2(cardW * 0.5f - 18f, cardH * 0.5f - 18f), new Vector2(22f, 22f), DiscoUiKit.NeonLime, Color.clear, isPill: true);
                DiscoUiKit.CreateLabel(check.transform, "Tick", "v", Vector2.zero, new Vector2(20f, 20f), 13f, DiscoUiKit.DarkOnLime, TextAlignmentOptions.Center, FontStyles.Bold);

                var btn = card.AddComponent<Button>();
                btn.targetGraphic = fill;
                string capturedId = m.Id;
                btn.onClick.AddListener(() =>
                {
                    _playClick?.Invoke();
                    SelectedArenaId = capturedId;
                    RefreshVisuals();
                });

                _mapCards.Add((m.Id, fill, border, check, titleTxt));
            }
        }

        private void AddTeamSizeBtn(Transform p, int val, string lbl, Vector2 pos, Vector2 size)
        {
            DiscoUiKit.CreatePillButton(p, $"Team_{val}", lbl, pos, size, DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 17f, () =>
            {
                _playClick?.Invoke();
                SelectedTeamSize = val;
                RefreshVisuals();
            }, out Image f, out Image b, out TMP_Text t, fullPill: false);
            _teamBtns.Add((val, f, b, t));
        }

        private void AddDiffBtn(Transform p, AIDifficulty val, string lbl, Vector2 pos, Vector2 size)
        {
            DiscoUiKit.CreatePillButton(p, $"Diff_{val}", lbl, pos, size, DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 16.5f, () =>
            {
                _playClick?.Invoke();
                SelectedDifficulty = val;
                RefreshVisuals();
            }, out Image f, out Image b, out TMP_Text t, fullPill: false);
            _diffBtns.Add((val, f, b, t));
        }

        private void AddLenBtn(Transform p, int mins, string lbl, Vector2 pos, Vector2 size)
        {
            DiscoUiKit.CreatePillButton(p, $"Len_{mins}", lbl, pos, size, DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 16.5f, () =>
            {
                _playClick?.Invoke();
                SelectedMatchMinutes = mins;
                RefreshVisuals();
            }, out Image f, out Image b, out TMP_Text t, fullPill: false);
            _lenBtns.Add((mins, f, b, t));
        }

        public void RefreshVisuals()
        {
            NationInfo blueN = NationCatalog.GetById(SelectedBlueNation);
            NationInfo redN = NationCatalog.GetById(SelectedRedNation);
            if (_blueHeaderNationTxt != null) _blueHeaderNationTxt.text = blueN.DisplayName;
            if (_blueHeaderFlag != null) _blueHeaderFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(blueN.Id);
            if (_redHeaderNationTxt != null) _redHeaderNationTxt.text = redN.DisplayName;
            if (_redHeaderFlag != null) _redHeaderFlag.sprite = ResourceSpriteCatalog.LoadNationFlag(redN.Id);

            foreach (var t in _blueTiles) DiscoUiKit.SetNationTileSelected(t, t.NationId == SelectedBlueNation);
            foreach (var t in _redTiles) DiscoUiKit.SetNationTileSelected(t, t.NationId == SelectedRedNation);

            foreach (var x in _teamBtns) ApplyToggleStyle(x.Fill, x.Border, x.Txt, x.Val == SelectedTeamSize);
            foreach (var x in _diffBtns) ApplyToggleStyle(x.Fill, x.Border, x.Txt, x.Val == SelectedDifficulty);
            foreach (var x in _lenBtns) ApplyToggleStyle(x.Fill, x.Border, x.Txt, x.Val == SelectedMatchMinutes);
            foreach (var x in _skillBtns) ApplyToggleStyle(x.Fill, x.Border, x.Txt, x.Val == SelectedSkillId);
            foreach (var x in _ctrlBtns) ApplyToggleStyle(x.Fill, x.Border, x.Txt, x.Val == SelectedControlScheme);

            foreach (var mc in _mapCards)
            {
                bool active = mc.Id == SelectedArenaId;
                mc.Fill.color = active ? DiscoUiKit.CardSelectedLime : DiscoUiKit.CardFill;
                mc.Border.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
                mc.Check.SetActive(active);
                mc.Title.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.TextPrimary;
            }
        }

        private static void ApplyToggleStyle(Image fill, Image border, TMP_Text txt, bool active)
        {
            fill.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.CardFill;
            border.color = active ? DiscoUiKit.NeonLime : DiscoUiKit.BorderSubtle;
            txt.color = active ? DiscoUiKit.DarkOnLime : DiscoUiKit.TextPrimary;
        }
    }
}
