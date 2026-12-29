using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// [Composition Root - Điểm lắp ráp Dependency Injection duy nhất]
    /// Lắp ráp các phân hệ Core (TV1 & TV2), Infrastructure (ISaveStorage, IPlayerInput, IAudioService, ISimulationExporter)
    /// và Presentation (IVfxService, ArenaViewController, DragFlickController, UIFlowManager).
    /// Toàn bộ luật chơi (Thắng/Hòa/Thua, Bàn Thắng Vàng, Sút bóng, Kỹ năng, Giao bóng lại) đều ủy quyền 100% về tầng Core.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrapper : MonoBehaviour
    {
        public static GameBootstrapper Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance()
        {
            Instance = null;
        }

        [Header("Cấu hình trận đấu (Giữ tương thích MatchScene)")]
        [SerializeField] private float matchDurationSeconds = 180f;
        [SerializeField] private float resetDelayAfterGoal = 1.2f;

        [Header("Các đối tượng gốc trên sân (Templates)")]
        [SerializeField] private Rigidbody2D playerBlue;
        [SerializeField] private Rigidbody2D playerRed;
        [SerializeField] private Rigidbody2D ball;
        [SerializeField] private UIFlowManager uiFlow;

        [Header("Tâm sân giao bóng")]
        [SerializeField] private Vector2 ballStartPos = Vector2.zero;

        public IMatchEventBus EventBus { get; private set; }
        public MatchSimulationRunner Runner { get; private set; }
        public MatchStateMachine StateMachine => Runner.StateMachine;
        public ISaveStorage Storage { get; private set; }
        public IAudioService Audio { get; private set; }
        public IVfxService Vfx { get; private set; }
        public SimulationExporter Exporter { get; private set; }
        public EntityFactory Factory { get; private set; }
        public AppConfigData AppConfig { get; private set; }
        public IReadOnlyList<SimulationPreset> Presets => _presets;

        public ControlScheme ActiveControlScheme { get; private set; } = ControlScheme.Hybrid;
        public GameMode CurrentGameMode { get; private set; } = GameMode.Campaign;
        public AIDifficulty CurrentDifficulty { get; private set; } = AIDifficulty.Easy;
        public NationInfo CurrentBlueNation { get; private set; } = NationCatalog.GetById("Brazil");
        public NationInfo CurrentRedNation { get; private set; } = NationCatalog.GetById("France");
        public string CurrentArenaId { get; private set; } = "Classic";
        public string CurrentSkillId { get; private set; } = "Screamer";
        public int CurrentTeamSize { get; private set; } = 3;
        public float CurrentMatchDurationSeconds { get; private set; } = 240f;
        public bool CurrentEnableGoldenGoal { get; private set; } = true;
        public bool IsLeagueMatchActive { get; private set; }
        public bool IsWideCamera { get; private set; }
        public bool IsLocalPvP => CurrentGameMode == GameMode.LocalPvP && !IsLanMatchActive;
        public bool IsLanMatchActive => LanCoordinator != null && LanCoordinator.IsActiveMatch;
        public LanRole ActiveLanRole => LanCoordinator != null ? LanCoordinator.Role : LanRole.None;
        public bool IsRedHumanControlled => IsLocalPvP || IsLanMatchActive;
        public LanMatchCoordinator LanCoordinator { get; private set; }
        public float SimulationSpeed { get; private set; } = 1.0f;
        public float StepDeltaTime { get; private set; } = 0.0166667f;

        public LeagueSeasonManager LeagueManager { get; private set; }
        public bool HasActiveLeagueSeason => LeagueManager != null && LeagueManager.AllFixtures.Count > 0;

        public PlayerDisc ActiveBlueDisc { get; private set; }
        public PlayerDisc ActiveRedDisc { get; private set; }

        private static readonly string[] AllArenaIds = { "Classic", "Ice", "NeonDisco", "Street", "NarrowTurbo" };
        private static readonly string[] TacticalEmotes = { "NICE!", "PASS!", "GREAT SHOT!", "GG!" };
        private int _emoteCycleIndex;

        private List<SimulationPreset> _presets = new List<SimulationPreset>();
        private readonly List<DiscView> _spawnedDiscViews = new List<DiscView>();
        private ArenaViewController _arenaView;
        private DragFlickController _dragFlick;
        private IPlayerInput _p1Input;
        private IPlayerInput _p2Input;
        private SpriteRenderer _ballRenderer;

        private Coroutine _goalResetCoroutine;
        private bool _matchEndedHandled;
        private float _simAccumulator;
        private float _lanSyncAccumulator;
        private int _lastCountdownSecond = -1;
        private LanSoundFlags _lanPendingSounds;
        private string _lanPendingEmote = string.Empty;
        private LanClientInputPacket _clientPendingInput;
        private bool _hasClientPendingEdge;
        private const float LanTickInterval = 1f / 60f;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;

            Storage = new JsonSaveStorage();
            Audio = AudioManager.EnsureInstance(Storage);
            Vfx = VfxManager.EnsureInstance();
            Exporter = new SimulationExporter();

            AppConfig = LoadAppConfigSafe();
            ArenaDatabase arenas = LoadArenasSafe(AppConfig.dataFolder);
            BalancingDatabase balancing = LoadBalancingSafe(AppConfig.dataFolder);

            _presets = JsonConfigLoader.LoadPresets(AppConfig.presetsFolder);
            Factory = new EntityFactory(arenas, balancing);

            StepDeltaTime = Mathf.Clamp(AppConfig.fixedTimeStep, 0.004f, 0.05f);
            CurrentArenaId = string.IsNullOrWhiteSpace(AppConfig.defaultArena) ? "Classic" : AppConfig.defaultArena;
            CurrentSkillId = string.IsNullOrWhiteSpace(AppConfig.defaultSkill) ? "Screamer" : AppConfig.defaultSkill;
            CurrentTeamSize = Mathf.Clamp(AppConfig.teamSize, 1, 4);
            CurrentMatchDurationSeconds = AppConfig.matchDurationSeconds > 10f ? AppConfig.matchDurationSeconds : matchDurationSeconds;
            ActiveControlScheme = ParseControlScheme(AppConfig.defaultControlScheme);
            IsWideCamera = Audio != null && Audio.Config != null && Audio.Config.wideCamera;

            LeagueManager = new LeagueSeasonManager(new XorShiftRng(AppConfig.defaultSeed + 14UL));
            LeagueSaveData savedLeague = Storage.LoadLeague();
            if (savedLeague != null && savedLeague.fixtures != null && savedLeague.fixtures.Count > 0)
            {
                try { LeagueManager.RestoreFromSaveData(savedLeague); }
                catch (SaveCorruptedException ex) { Debug.LogWarning($"[League] Bỏ qua file mùa giải hỏng: {ex.Message}"); }
            }

            EventBus = new MatchEventBus();
            IRng rng = new XorShiftRng(AppConfig.defaultSeed);
            IPhysicsSolver solver = Factory.CreatePhysicsSolver(AppConfig.defaultSolver);
            ITacticalPlanner planner = Factory.CreateTacticalPlanner(AppConfig.defaultPlanner);
            ICollisionEngine collision = new CollisionResolver();
            IRoleAssigner roleAssigner = new DynamicRoleAssigner();

            Runner = new MatchSimulationRunner(
                solver,
                collision,
                planner,
                EventBus,
                rng,
                CurrentMatchDurationSeconds,
                roleAssigner);

            EventBus.OnGoalScored += HandleCoreGoalScored;
            EventBus.OnCollisionOccurred += HandleCoreCollision;
            EventBus.OnSkillActivated += HandleCoreSkillActivated;
            EventBus.OnEmojiSent += HandleCoreEmojiSent;
            EventBus.OnGoldenGoalStarted += HandleCoreGoldenGoalStarted;

            LanCoordinator = new LanMatchCoordinator(new UdpTcpLanTransport());
            LanCoordinator.OnMatchStartReceived += HandleLanMatchStartReceived;
            LanCoordinator.OnSnapshotReceived += HandleLanSnapshotReceived;
            LanCoordinator.OnDisconnected += HandleLanDisconnected;
            LanCoordinator.OnPeerEventNotice += HandleLanPeerEventNotice;

            SetupSceneAdapters();
            ApplyCameraZoom();
            BuildAndSpawnMatch(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId);
            StateMachine.SetPaused(true);
        }

        private void OnDestroy()
        {
            if (EventBus != null)
            {
                EventBus.OnGoalScored -= HandleCoreGoalScored;
                EventBus.OnCollisionOccurred -= HandleCoreCollision;
                EventBus.OnSkillActivated -= HandleCoreSkillActivated;
                EventBus.OnEmojiSent -= HandleCoreEmojiSent;
                EventBus.OnGoldenGoalStarted -= HandleCoreGoldenGoalStarted;
            }
            if (LanCoordinator != null)
            {
                LanCoordinator.OnMatchStartReceived -= HandleLanMatchStartReceived;
                LanCoordinator.OnSnapshotReceived -= HandleLanSnapshotReceived;
                LanCoordinator.OnDisconnected -= HandleLanDisconnected;
                LanCoordinator.OnPeerEventNotice -= HandleLanPeerEventNotice;
                LanCoordinator.Dispose();
                LanCoordinator = null;
            }
            if (Instance == this) Instance = null;
        }

        private static AppConfigData LoadAppConfigSafe()
        {
            try { return JsonConfigLoader.LoadAppConfig(); }
            catch (ConfigLoadException ex)
            {
                Debug.LogWarning($"[Bootstrap] ConfigLoadException ({ex.Message}) -> dùng AppConfig mặc định.");
                return new AppConfigData();
            }
        }

        private static ArenaDatabase LoadArenasSafe(string folder)
        {
            try { return JsonConfigLoader.LoadArenas(folder); }
            catch (ConfigLoadException ex)
            {
                Debug.LogWarning($"[Bootstrap] ConfigLoadException ({ex.Message}) -> dùng Arena mặc định.");
                return CreateFallbackArenas();
            }
        }

        private static BalancingDatabase LoadBalancingSafe(string folder)
        {
            try { return JsonConfigLoader.LoadBalancing(folder); }
            catch (ConfigLoadException ex)
            {
                Debug.LogWarning($"[Bootstrap] ConfigLoadException ({ex.Message}) -> dùng Balancing mặc định.");
                return new BalancingDatabase();
            }
        }

        private void SetupSceneAdapters()
        {
            GameObject pitchObj = GameObject.Find("Stadium_Pitch");
            if (pitchObj != null)
            {
                foreach (var col in pitchObj.GetComponentsInChildren<Collider2D>(true))
                {
                    col.enabled = false;
                }
            }

            _arenaView = gameObject.GetComponent<ArenaViewController>();
            if (_arenaView == null) _arenaView = gameObject.AddComponent<ArenaViewController>();
            _arenaView.Initialize();

            _dragFlick = gameObject.GetComponent<DragFlickController>();
            if (_dragFlick == null) _dragFlick = gameObject.AddComponent<DragFlickController>();
            _dragFlick.BindDependencies(this, Audio);

            var p1Go = new GameObject("Player1_InputAdapter");
            p1Go.transform.SetParent(transform, false);
            var p1Adapter = p1Go.AddComponent<UnityInputAdapter>();
            p1Adapter.PlayerIndex = 1;
            _p1Input = p1Adapter;

            var p2Go = new GameObject("Player2_InputAdapter");
            p2Go.transform.SetParent(transform, false);
            var p2Adapter = p2Go.AddComponent<UnityInputAdapter>();
            p2Adapter.PlayerIndex = 2;
            _p2Input = p2Adapter;

            ConfigureBallVisual();

            if (playerBlue != null) playerBlue.gameObject.SetActive(false);
            if (playerRed != null) playerRed.gameObject.SetActive(false);

            if (uiFlow == null) uiFlow = FindAnyObjectByType<UIFlowManager>(FindObjectsInactive.Include);
            if (uiFlow != null)
            {
                if (!uiFlow.gameObject.activeSelf) uiFlow.gameObject.SetActive(true);
                uiFlow.enabled = true;
                uiFlow.BindDependencies(this, Audio);
                var canvasComp = uiFlow.GetComponent<Canvas>();
                if (canvasComp != null) canvasComp.enabled = true;
                var raycaster = uiFlow.GetComponent<UnityEngine.UI.GraphicRaycaster>();
                if (raycaster != null) raycaster.enabled = true;
            }
        }

        private void ConfigureBallVisual()
        {
            if (ball == null) return;
            ball.gameObject.SetActive(true);
            ball.bodyType = RigidbodyType2D.Kinematic;
            ball.linearVelocity = Vector2.zero;
            var ballCol = ball.GetComponent<Collider2D>();
            if (ballCol != null) ballCol.enabled = false;
            _ballRenderer = ball.GetComponent<SpriteRenderer>();
            Sprite classicBall = ResourceSpriteCatalog.LoadBallSprite(false);
            if (_ballRenderer != null && classicBall != null)
            {
                _ballRenderer.sprite = classicBall;
                _ballRenderer.sortingOrder = 6;
                float targetBallDiam = (Runner != null && Runner.Ball != null ? Runner.Ball.Radius * 2f : 0.42f);
                float spriteDiam = Mathf.Max(0.05f, classicBall.bounds.size.x);
                float bScale = targetBallDiam / spriteDiam;
                ball.transform.localScale = new Vector3(bScale, bScale, 1f);
            }
        }

        private void Update()
        {
            LanCoordinator?.Tick(Time.unscaledDeltaTime);

            if (Runner == null) return;

            if (IsLanMatchActive)
            {
                UpdateLanMatchFrame();
                return;
            }

            if (StateMachine.CurrentState == MatchState.Playing)
            {
                ProcessKeyboardControls();

                // Giới hạn _simAccumulator tối đa 8 bước h để không tích lũy vô hạn khi khung hình giật
                float maxAcc = StepDeltaTime * 8f;
                _simAccumulator = Mathf.Min(_simAccumulator + Time.deltaTime * SimulationSpeed, maxAcc);

                int subSteps = 0;
                while (_simAccumulator >= StepDeltaTime && subSteps < 8)
                {
                    Runner.Step(StepDeltaTime);
                    _simAccumulator -= StepDeltaTime;
                    subSteps++;
                }

                CheckFinalCountdownBeep();
                SyncAllSceneViews();

                if (StateMachine.CurrentState == MatchState.Ended && !_matchEndedHandled)
                {
                    FinishMatch();
                }
            }
        }

        private void UpdateLanMatchFrame()
        {
            if (ActiveLanRole == LanRole.Client)
            {
                CaptureAndSendClientLanInput();
                SyncAllSceneViews();
                if (StateMachine.CurrentState == MatchState.Ended && !_matchEndedHandled)
                {
                    FinishMatch();
                }
                return;
            }

            if (ActiveLanRole == LanRole.Host)
            {
                if (StateMachine.CurrentState == MatchState.Playing)
                {
                    ProcessHostLanControls();

                    float maxAcc = StepDeltaTime * 8f;
                    _simAccumulator = Mathf.Min(_simAccumulator + Time.deltaTime, maxAcc);

                    int subSteps = 0;
                    while (_simAccumulator >= StepDeltaTime && subSteps < 8)
                    {
                        Runner.Step(StepDeltaTime);
                        _simAccumulator -= StepDeltaTime;
                        subSteps++;
                    }

                    CheckFinalCountdownBeep();
                }

                SyncAllSceneViews();

                _lanSyncAccumulator += Time.unscaledDeltaTime;
                if (_lanSyncAccumulator >= LanTickInterval || _lanPendingSounds != LanSoundFlags.None)
                {
                    _lanSyncAccumulator = 0f;
                    SendCurrentHostSnapshot();
                }

                if (StateMachine.CurrentState == MatchState.Ended && !_matchEndedHandled)
                {
                    SendCurrentHostSnapshot();
                    FinishMatch();
                }
            }
        }

        private void ProcessHostLanControls()
        {
            // Đội Xanh (Host local P1)
            if (_p1Input != null && _p1Input.SwitchDiscPressed) CycleTeamSelection(Team.Blue);
            if (_p1Input != null && _p1Input.PassPressed) TryPassBallFromDisc(ActiveBlueDisc);
            if (_p1Input != null && _p1Input.SkillPressed) TryActivateHumanSkill(ActiveBlueDisc);
            if (_p1Input != null && _p1Input.EmojiPressed) SendPlayerEmote(ActiveBlueDisc);

            if (ActiveControlScheme == ControlScheme.DragFlick)
            {
                if (ActiveBlueDisc != null) ActiveBlueDisc.DriveAcceleration = Vector2D.Zero;
            }
            else
            {
                ApplyHumanKeyboardToDisc(_p1Input, ActiveBlueDisc);
            }

            // Đội Đỏ (Remote LAN Client)
            if (LanCoordinator.ConsumeLatestClientInput(out LanClientInputPacket remote) && ActiveRedDisc != null)
            {
                if (remote.SwitchDiscPressed) CycleTeamSelection(Team.Red);
                if (remote.PassPressed) TryPassBallFromDisc(ActiveRedDisc);
                if (remote.SkillPressed) TryActivateHumanSkill(ActiveRedDisc);
                if (remote.EmotePressed) SendPlayerEmoteByIndex(ActiveRedDisc, remote.EmoteIndex);

                Vector2D moveDir = remote.MoveDirection;
                if (moveDir.SqrMagnitude > 0.01f)
                {
                    Vector2D desired = moveDir * ActiveRedDisc.EffectiveMoveSpeed;
                    float gamma = SemiImplicitEulerSolver.ComputeDiscLinearDamping(ActiveRedDisc, Runner.Material, 1f);
                    ActiveRedDisc.DriveAcceleration = desired * Mathf.Max(3.5f, gamma);
                }
                else
                {
                    ActiveRedDisc.DriveAcceleration = Vector2D.Zero;
                }

                if (remote.KickPressed)
                {
                    MatchTuningConfig tuning = Runner.Tuning;
                    float kickSpeed = Mathf.Lerp(tuning.minHumanKickSpeed, tuning.maxHumanKickSpeed, remote.KickChargeRatio);
                    Runner.ExecuteCommand(new KickBallCommand(ActiveRedDisc, Runner.Ball, kickSpeed, tuning.humanKickReachBuffer, tuning.maxBallSpeed, EventBus));
                }
            }
        }

        private void CaptureAndSendClientLanInput()
        {
            if (_p1Input == null || LanCoordinator == null) return;

            Vector2D move = _p1Input.MoveDirection;
            _clientPendingInput.MoveX = move.X;
            _clientPendingInput.MoveY = move.Y;

            if (_p1Input.KickReleased)
            {
                _clientPendingInput.KickPressed = true;
                _clientPendingInput.KickChargeRatio = _p1Input.ChargeRatio;
                _p1Input.ConsumeCharge();
                _hasClientPendingEdge = true;
            }
            if (_p1Input.PassPressed) { _clientPendingInput.PassPressed = true; _hasClientPendingEdge = true; }
            if (_p1Input.SkillPressed) { _clientPendingInput.SkillPressed = true; _hasClientPendingEdge = true; }
            if (_p1Input.SwitchDiscPressed) { _clientPendingInput.SwitchDiscPressed = true; _hasClientPendingEdge = true; }
            if (_p1Input.EmojiPressed)
            {
                _clientPendingInput.EmotePressed = true;
                _clientPendingInput.EmoteIndex = _emoteCycleIndex % TacticalEmotes.Length;
                _emoteCycleIndex++;
                _hasClientPendingEdge = true;
            }

            _lanSyncAccumulator += Time.unscaledDeltaTime;
            if (_lanSyncAccumulator >= LanTickInterval || _hasClientPendingEdge)
            {
                _lanSyncAccumulator = 0f;
                LanCoordinator.SendClientInput(_clientPendingInput);
                _clientPendingInput.KickPressed = false;
                _clientPendingInput.PassPressed = false;
                _clientPendingInput.SkillPressed = false;
                _clientPendingInput.SwitchDiscPressed = false;
                _clientPendingInput.EmotePressed = false;
                _hasClientPendingEdge = false;
            }
        }

        private void SendCurrentHostSnapshot()
        {
            if (Runner == null || LanCoordinator == null) return;
            int blueIdx = FindDiscIndex(ActiveBlueDisc);
            int redIdx = FindDiscIndex(ActiveRedDisc);
            LanMatchSnapshotPacket snap = LanMatchCoordinator.CaptureSnapshot(
                Runner,
                blueIdx,
                redIdx,
                _lanPendingSounds,
                _lanPendingEmote);
            LanCoordinator.SendHostSnapshot(snap);
            _lanPendingSounds = LanSoundFlags.None;
            _lanPendingEmote = string.Empty;
        }

        private int FindDiscIndex(PlayerDisc target)
        {
            if (target == null || Runner == null) return -1;
            for (int i = 0; i < Runner.AllDiscs.Count; i++)
            {
                if (ReferenceEquals(Runner.AllDiscs[i], target)) return i;
            }
            return -1;
        }

        private void CheckFinalCountdownBeep()
        {
            if (StateMachine == null || StateMachine.IsGoldenGoalOvertime) return;
            float rem = StateMachine.TimeRemaining;
            if (rem > 0.01f && rem <= 5.05f)
            {
                int sec = Mathf.CeilToInt(rem);
                if (sec != _lastCountdownSecond && sec >= 1 && sec <= 5)
                {
                    _lastCountdownSecond = sec;
                    Audio?.PlayCountdownBeep();
                    _lanPendingSounds |= LanSoundFlags.Countdown;
                }
            }
        }

        private void ProcessKeyboardControls()
        {
            if (_p1Input != null && _p1Input.SwitchDiscPressed)
                CycleTeamSelection(Team.Blue);

            if (IsLocalPvP && _p2Input != null && _p2Input.SwitchDiscPressed)
                CycleTeamSelection(Team.Red);

            if (_p1Input != null && _p1Input.PassPressed)
                TryPassBallFromDisc(ActiveBlueDisc);

            if (IsLocalPvP && _p2Input != null && _p2Input.PassPressed)
                TryPassBallFromDisc(ActiveRedDisc);

            if (_p1Input != null && _p1Input.SkillPressed)
                TryActivateHumanSkill(ActiveBlueDisc);

            if (IsLocalPvP && _p2Input != null && _p2Input.SkillPressed)
                TryActivateHumanSkill(ActiveRedDisc);

            if (_p1Input != null && _p1Input.EmojiPressed)
                SendPlayerEmote(ActiveBlueDisc);

            if (IsLocalPvP && _p2Input != null && _p2Input.EmojiPressed)
                SendPlayerEmote(ActiveRedDisc);

            if (ActiveControlScheme == ControlScheme.DragFlick)
            {
                if (ActiveBlueDisc != null) ActiveBlueDisc.DriveAcceleration = Vector2D.Zero;
                if (IsLocalPvP && ActiveRedDisc != null) ActiveRedDisc.DriveAcceleration = Vector2D.Zero;
                return;
            }

            ApplyHumanKeyboardToDisc(_p1Input, ActiveBlueDisc);
            if (IsLocalPvP)
                ApplyHumanKeyboardToDisc(_p2Input, ActiveRedDisc);
        }

        private void ApplyHumanKeyboardToDisc(IPlayerInput input, PlayerDisc disc)
        {
            if (input == null || disc == null) return;

            if (input.MoveDirection.SqrMagnitude > 0.01f)
            {
                Vector2D desired = input.MoveDirection * disc.EffectiveMoveSpeed;
                float gamma = SemiImplicitEulerSolver.ComputeDiscLinearDamping(disc, Runner.Material, 1f);
                disc.DriveAcceleration = desired * Mathf.Max(3.5f, gamma);
            }
            else
            {
                disc.DriveAcceleration = Vector2D.Zero;
            }

            if (input.KickReleased)
            {
                MatchTuningConfig tuning = Runner.Tuning;
                float kickSpeed = Mathf.Lerp(tuning.minHumanKickSpeed, tuning.maxHumanKickSpeed, input.ChargeRatio);
                Runner.ExecuteCommand(new KickBallCommand(disc, Runner.Ball, kickSpeed, tuning.humanKickReachBuffer, tuning.maxBallSpeed, EventBus));
                input.ConsumeCharge();
            }
        }

        public bool TryPassBallFromDisc(PlayerDisc disc)
        {
            if (disc == null || Runner == null || StateMachine.CurrentState != MatchState.Playing)
                return false;

            var cmd = new PassBallCommand(disc, Runner.Ball, Runner.AllDiscs, 7.6f, 0.44f, EventBus);
            Runner.ExecuteCommand(cmd);
            return cmd.DidPassBall;
        }

        public void SendPlayerEmote(PlayerDisc disc)
        {
            if (disc == null || EventBus == null) return;
            SendPlayerEmoteByIndex(disc, _emoteCycleIndex);
            _emoteCycleIndex++;
        }

        private void SendPlayerEmoteByIndex(PlayerDisc disc, int index)
        {
            if (disc == null || EventBus == null) return;
            int safeIdx = Math.Abs(index) % TacticalEmotes.Length;
            string emote = TacticalEmotes[safeIdx];
            EventBus.PublishEmojiSent(disc, emote);
            Audio?.PlayLanNotify();
            _lanPendingEmote = emote;
            _lanPendingSounds |= disc.Team == Team.Blue ? LanSoundFlags.EmoteBlue : LanSoundFlags.EmoteRed;
        }

        // ============================================================
        //  LAN MULTIPLAYER & LOCAL PVP API
        // ============================================================
        public void StartLanHost(string roomName, int tcpPort, LanLobbyConfig initialConfig)
        {
            int discPort = AppConfig != null ? AppConfig.lanDiscoveryPort : 7778;
            LanCoordinator.StartHost(roomName, tcpPort, discPort, initialConfig);
            Audio?.PlayLanNotify();
        }

        public void StartLanDiscovery()
        {
            int discPort = AppConfig != null ? AppConfig.lanDiscoveryPort : 7778;
            LanCoordinator.StartDiscovery(discPort);
        }

        public void ConnectLanClient(string hostIp, int tcpPort, string clientNationId, string clientSkillId)
        {
            LanCoordinator.ConnectToHost(hostIp, tcpPort, clientNationId, clientSkillId);
        }

        public void UpdateLanHostLobby(LanLobbyConfig updated)
        {
            LanCoordinator?.UpdateHostLobbyConfig(updated);
        }

        public void UpdateLanClientSelection(string nationId, string skillId, bool ready)
        {
            LanCoordinator?.UpdateClientSelection(nationId, skillId, ready);
            Audio?.PlayLanNotify();
        }

        public void LaunchLanMatchAsHost()
        {
            if (LanCoordinator == null) return;
            string requestedArena = LanCoordinator.Lobby != null ? LanCoordinator.Lobby.ArenaId : "Random";
            string resolvedArena = string.Equals(requestedArena, "Random", StringComparison.OrdinalIgnoreCase)
                ? PickRandomArenaId()
                : requestedArena;
            ulong seed = (ulong)DateTime.UtcNow.Ticks ^ (AppConfig != null ? AppConfig.defaultSeed : 202604090UL);
            LanCoordinator.StartMatchAsHost(resolvedArena, seed);
        }

        public void DisconnectLan(string reason = "Left LAN session")
        {
            LanCoordinator?.Disconnect(reason);
        }

        public void StartLocalPvPMatch(
            string blueNationId,
            string redNationId,
            string arenaSelection,
            string blueSkillId,
            string redSkillId,
            int teamSize,
            int matchDurationSec,
            bool enableGoldenGoal = true)
        {
            if (LanCoordinator != null && LanCoordinator.Role != LanRole.None)
                DisconnectLan("Switched to Local PvP");

            IsLeagueMatchActive = false;
            CurrentBlueNation = NationCatalog.GetById(blueNationId);
            CurrentRedNation = NationCatalog.GetById(redNationId);
            CurrentDifficulty = AIDifficulty.Normal;
            CurrentMatchDurationSeconds = Math.Max(60, matchDurationSec);
            CurrentEnableGoldenGoal = enableGoldenGoal;
            CurrentGameMode = GameMode.LocalPvP;

            string resolvedArena = string.Equals(arenaSelection, "Random", StringComparison.OrdinalIgnoreCase)
                ? PickRandomArenaId()
                : arenaSelection;

            CurrentArenaId = string.IsNullOrWhiteSpace(resolvedArena) ? "Classic" : resolvedArena;
            CurrentSkillId = string.IsNullOrWhiteSpace(blueSkillId) ? "Screamer" : blueSkillId;
            CurrentTeamSize = Mathf.Clamp(teamSize, 1, 4);
            ActiveControlScheme = ControlScheme.Hybrid;

            BuildAndSpawnMatch(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId, redSkillId);
            StateMachine.SetPaused(false);
            Time.timeScale = 1f;
            Audio?.StartBgmIfReady();
            Audio?.PlayKickoffWhistle();
        }

        private void HandleLanMatchStartReceived(LanLobbyConfig cfg)
        {
            if (cfg == null) return;
            IsLeagueMatchActive = false;
            CurrentGameMode = GameMode.LocalPvP;
            CurrentBlueNation = NationCatalog.GetById(cfg.HostNationId);
            CurrentRedNation = NationCatalog.GetById(cfg.ClientNationId);
            CurrentArenaId = string.IsNullOrWhiteSpace(cfg.ResolvedArenaId) ? "Classic" : cfg.ResolvedArenaId;
            CurrentSkillId = string.IsNullOrWhiteSpace(cfg.HostSkillId) ? "Screamer" : cfg.HostSkillId;
            CurrentTeamSize = Mathf.Clamp(cfg.TeamSize, 1, 4);
            CurrentMatchDurationSeconds = Math.Max(60, cfg.MatchMinutes * 60);
            CurrentEnableGoldenGoal = cfg.EnableGoldenGoal;
            ActiveControlScheme = ControlScheme.Hybrid;

            Runner.Rng.ResetSeed(cfg.MatchSeed);
            BuildAndSpawnMatch(GameMode.LocalPvP, CurrentArenaId, CurrentTeamSize, cfg.HostSkillId, cfg.ClientSkillId);
            StateMachine.SetPaused(false);
            Time.timeScale = 1f;
            _lanSyncAccumulator = 0f;
            _lanPendingSounds = LanSoundFlags.None;
            _lanPendingEmote = string.Empty;
            _clientPendingInput = default;
            _hasClientPendingEdge = false;

            Audio?.StartBgmIfReady();
            Audio?.PlayKickoffWhistle();
            uiFlow?.ShowInMatchHudFromLan();
        }

        private void HandleLanSnapshotReceived(LanMatchSnapshotPacket snap)
        {
            if (snap == null || Runner == null) return;
            LanMatchCoordinator.ApplySnapshotToRunner(Runner, snap);

            if (snap.ActiveBlueIndex >= 0 && snap.ActiveBlueIndex < Runner.AllDiscs.Count)
                ActiveBlueDisc = Runner.AllDiscs[snap.ActiveBlueIndex];
            if (snap.ActiveRedIndex >= 0 && snap.ActiveRedIndex < Runner.AllDiscs.Count)
                ActiveRedDisc = Runner.AllDiscs[snap.ActiveRedIndex];
            RefreshSelectionHighlights();

            ApplyRemoteLanSoundAndVfx(snap);
            SyncAllSceneViews();

            if (snap.State == MatchState.Ended && !_matchEndedHandled)
            {
                FinishMatch();
            }
        }

        private void ApplyRemoteLanSoundAndVfx(LanMatchSnapshotPacket snap)
        {
            LanSoundFlags f = snap.SoundFlags;
            if (f == LanSoundFlags.None) return;

            Vector2D ballPos = Runner.Ball.Position;
            if ((f & LanSoundFlags.Kick) != 0)
            {
                Audio?.PlayKick();
                Vfx?.SpawnCollisionRipple(ballPos);
            }
            if ((f & LanSoundFlags.Pass) != 0) Audio?.PlayPass();
            if ((f & LanSoundFlags.PostClang) != 0)
            {
                Audio?.PlayPostClang();
                Vfx?.SpawnCollisionRipple(ballPos);
            }
            if ((f & LanSoundFlags.BumperBounce) != 0)
            {
                Audio?.PlayBumperBounce();
                Vfx?.SpawnCollisionRipple(ballPos);
            }
            if ((f & LanSoundFlags.Wall) != 0) Audio?.PlayCollision();
            if ((f & LanSoundFlags.Skill) != 0)
            {
                Audio?.PlaySkill();
                Vfx?.SpawnSkillAura(ballPos, "LANSkill");
            }
            if ((f & LanSoundFlags.Goal) != 0)
            {
                Audio?.PlayGoalWhistle();
                Audio?.PlayCrowdCheer();
                Vfx?.SpawnGoalCelebration(ballPos);
            }
            if ((f & LanSoundFlags.Countdown) != 0) Audio?.PlayCountdownBeep();

            if ((f & LanSoundFlags.EmoteBlue) != 0 && ActiveBlueDisc != null && !string.IsNullOrEmpty(snap.EmoteText))
            {
                HandleCoreEmojiSent(ActiveBlueDisc, snap.EmoteText);
                Audio?.PlayLanNotify();
            }
            if ((f & LanSoundFlags.EmoteRed) != 0 && ActiveRedDisc != null && !string.IsNullOrEmpty(snap.EmoteText))
            {
                HandleCoreEmojiSent(ActiveRedDisc, snap.EmoteText);
                Audio?.PlayLanNotify();
            }
        }

        private void HandleLanDisconnected(string reason)
        {
            Audio?.PlayLanNotify();
            if (StateMachine != null && StateMachine.CurrentState == MatchState.Playing)
            {
                StateMachine.SetPaused(true);
            }
            uiFlow?.HandleLanDisconnected(reason);
        }

        private void HandleLanPeerEventNotice(string notice)
        {
            Audio?.PlayLanNotify();
            uiFlow?.NotifyLanEvent(notice);
        }

        public void SetWideCamera(bool wide)
        {
            IsWideCamera = wide;
            if (Audio != null && Audio.Config != null)
            {
                Audio.Config.wideCamera = wide;
                Storage?.SaveAudioConfig(Audio.Config);
            }
            ApplyCameraZoom();
        }

        public void SetSoundEnabled(bool enabled)
        {
            if (Audio == null || Audio.Config == null) return;
            if (Audio.Config.isMuted == enabled)
            {
                Audio.ToggleMute();
            }
        }

        private void ApplyCameraZoom()
        {
            Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (cam != null && cam.orthographic)
            {
                cam.orthographicSize = IsWideCamera ? 6.15f : 5.35f;
            }
        }

        public void StartFriendlyMatch(
            string blueNationId,
            string redNationId,
            string arenaSelection,
            string skillId,
            int teamSize,
            AIDifficulty difficulty,
            int matchDurationSec,
            string controlStr = "Hybrid",
            bool enableGoldenGoal = true)
        {
            if (LanCoordinator != null && LanCoordinator.Role != LanRole.None)
                DisconnectLan("Switched to Friendly Match");

            IsLeagueMatchActive = false;
            CurrentBlueNation = NationCatalog.GetById(blueNationId);
            CurrentRedNation = NationCatalog.GetById(redNationId);
            CurrentDifficulty = difficulty;
            CurrentMatchDurationSeconds = Math.Max(60, matchDurationSec);
            CurrentEnableGoldenGoal = enableGoldenGoal;
            CurrentGameMode = GameMode.Campaign;

            string resolvedArena = string.Equals(arenaSelection, "Random", StringComparison.OrdinalIgnoreCase)
                ? PickRandomArenaId()
                : arenaSelection;

            CurrentArenaId = string.IsNullOrWhiteSpace(resolvedArena) ? "Classic" : resolvedArena;
            CurrentSkillId = string.IsNullOrWhiteSpace(skillId) ? "Screamer" : skillId;
            CurrentTeamSize = Mathf.Clamp(teamSize, 1, 4);
            ActiveControlScheme = ParseControlScheme(controlStr);

            BuildAndSpawnMatch(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId);
            StateMachine.SetPaused(false);
            Time.timeScale = 1f;
            Audio?.StartBgmIfReady();
            Audio?.PlayKickoffWhistle();
        }

        public void StartNewLeagueSeason(string playerNationId, int teamSize, AIDifficulty difficulty, string skillId)
        {
            LeagueManager = new LeagueSeasonManager(new XorShiftRng((ulong)DateTime.UtcNow.Ticks ^ AppConfig.defaultSeed));
            LeagueManager.StartNewSeason(playerNationId, teamSize, difficulty, skillId, LeagueSeasonManager.FixedLeagueMatchSeconds, AllArenaIds);
            Storage?.SaveLeague(LeagueManager.ExportSaveData());
        }

        public void ResetLeagueSeason()
        {
            Storage?.ClearSavedLeague();
            LeagueManager = new LeagueSeasonManager(new XorShiftRng(AppConfig.defaultSeed + 14UL));
            IsLeagueMatchActive = false;
        }

        public bool StartCurrentLeagueRound()
        {
            if (LeagueManager == null || LeagueManager.IsSeasonFinished) return false;
            LeagueFixture fixture = LeagueManager.GetCurrentPlayerFixture();
            if (fixture == null) return false;

            if (LanCoordinator != null && LanCoordinator.Role != LanRole.None)
                DisconnectLan("Switched to League Match");

            IsLeagueMatchActive = true;
            CurrentBlueNation = NationCatalog.GetById(LeagueManager.PlayerNationId);
            CurrentRedNation = NationCatalog.GetById(fixture.GetOpponentOf(LeagueManager.PlayerNationId));
            CurrentArenaId = fixture.arenaId;
            CurrentDifficulty = LeagueManager.Difficulty;
            CurrentSkillId = LeagueManager.SelectedSkillId;
            CurrentTeamSize = Mathf.Clamp(LeagueManager.TeamSize, 3, 4);
            CurrentMatchDurationSeconds = LeagueManager.MatchDurationSeconds;
            CurrentEnableGoldenGoal = false; // Giải League tính Hòa 1 điểm (3-1-0)
            CurrentGameMode = GameMode.Campaign;

            BuildAndSpawnMatch(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId);
            StateMachine.SetPaused(false);
            Time.timeScale = 1f;
            Audio?.StartBgmIfReady();
            Audio?.PlayKickoffWhistle();
            return true;
        }

        private string PickRandomArenaId()
        {
            int idx = Mathf.Clamp((int)(Runner.Rng.NextFloat() * AllArenaIds.Length), 0, AllArenaIds.Length - 1);
            return AllArenaIds[idx];
        }

        public bool TryActivateHumanSkill(PlayerDisc disc)
        {
            if (disc == null || Runner == null || StateMachine.CurrentState != MatchState.Playing)
                return false;

            MatchTuningConfig tuning = Runner.Tuning;
            var cmd = new ActivateSkillCommand(disc, Runner.Ball, tuning.maxHumanKickSpeed, tuning.skillActivationRange, null, EventBus);
            Runner.ExecuteCommand(cmd);
            return cmd.WasTriggered;
        }

        public void StartConfiguredMatch(
            string modeStr,
            string arenaId,
            string skillId = "Screamer",
            int teamSize = 3,
            string controlStr = "Hybrid",
            string solverStr = null,
            string plannerStr = null,
            ulong? customSeed = null)
        {
            if (LanCoordinator != null && LanCoordinator.Role != LanRole.None)
                DisconnectLan("Switched to Scientific Match");

            IsLeagueMatchActive = false;
            CurrentGameMode = ParseGameMode(modeStr);
            CurrentArenaId = string.IsNullOrWhiteSpace(arenaId) ? "Classic" : arenaId;
            CurrentSkillId = string.IsNullOrWhiteSpace(skillId) ? "Screamer" : skillId;
            CurrentTeamSize = Mathf.Clamp(teamSize, 1, 4);
            ActiveControlScheme = ParseControlScheme(controlStr);

            if (!string.IsNullOrWhiteSpace(solverStr))
                Runner.SetPhysicsSolver(Factory.CreatePhysicsSolver(solverStr));
            if (!string.IsNullOrWhiteSpace(plannerStr))
                Runner.SetTacticalPlanner(Factory.CreateTacticalPlanner(plannerStr));
            if (customSeed.HasValue)
                Runner.Rng.ResetSeed(customSeed.Value);
            else
                Runner.Rng.ResetSeed(AppConfig.defaultSeed);

            BuildAndSpawnMatch(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId);
            StateMachine.SetPaused(false);
            Time.timeScale = 1f;
            Audio?.StartBgmIfReady();
            Audio?.PlayKickoffWhistle();
        }

        public void LoadSimulationPreset(SimulationPreset preset)
        {
            if (preset == null) return;

            if (_goalResetCoroutine != null) { StopCoroutine(_goalResetCoroutine); _goalResetCoroutine = null; }
            _matchEndedHandled = false;
            _simAccumulator = 0f;

            CurrentGameMode = ParseGameMode(preset.gameMode);
            CurrentArenaId = preset.arenaId;
            CurrentTeamSize = Mathf.Clamp(preset.teamSize, 1, 3);
            StepDeltaTime = Mathf.Clamp(preset.stepSizeH, 0.002f, 0.1f);

            Runner.Rng.ResetSeed(preset.seed);
            Runner.SetPhysicsSolver(Factory.CreatePhysicsSolver(preset.solverName));
            Runner.SetTacticalPlanner(Factory.CreateTacticalPlanner(preset.plannerName));

            var bundle = Factory.CreateMatchSetup(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId);

            for (int i = 0; i < preset.extraDummyDiscs; i++)
            {
                Team t = (i % 2 == 0) ? Team.Blue : Team.Red;
                PlayerDisc extra = (i % 3 == 0)
                    ? new SpeedsterDisc(Factory.CreateSkill("AccelerationBurst"), t)
                    : new PlayerDisc(Factory.CreateSkill("Screamer"), team: t);
                extra.DiscId = $"Player_{i}";
                extra.SetInitialSpawn(Runner.Rng.NextInsideCircle(5.6f));
                extra.Velocity = Runner.Rng.NextInsideCircle(2.5f);
                if (t == Team.Blue) bundle.BlueTeam.Add((extra, Factory.CreateAI("Interceptor")));
                else bundle.EnemyTeam.Add((extra, Factory.CreateAI("Striker")));
            }

            if (preset.category == "GroundTruth")
            {
                foreach (var (d, _) in bundle.BlueTeam) d.SetInitialSpawn(new Vector2D(-7.1f, -3.8f));
                foreach (var (d, _) in bundle.EnemyTeam) d.SetInitialSpawn(new Vector2D(7.1f, 3.8f));
            }

            var customBall = new BallEntity(new Vector2D(preset.ballStartX, preset.ballStartY))
            {
                Velocity = new Vector2D(preset.ballVelX, preset.ballVelY),
                Spin = preset.ballSpin
            };

            Runner.LoadSetup(bundle, customBall);
            ConfigureBallVisual();
            SpawnSceneVisualsFromRunner();
            Runner.RecordTelemetry();
            SyncAllSceneViews();

            StateMachine.SetPaused(false);
            Time.timeScale = 1f;
        }

        private void BuildAndSpawnMatch(GameMode mode, string arenaId, int teamSize, string primarySkillId, string redTeamSkillId = null)
        {
            if (_goalResetCoroutine != null) { StopCoroutine(_goalResetCoroutine); _goalResetCoroutine = null; }
            _matchEndedHandled = false;
            _simAccumulator = 0f;
            _lastCountdownSecond = -1;
            Vfx?.ClearAll();

            MatchSetupBundle bundle = Factory.CreateMatchSetup(
                mode,
                arenaId,
                teamSize,
                primarySkillId,
                CurrentDifficulty,
                CurrentMatchDurationSeconds,
                CurrentEnableGoldenGoal);

            if (!string.IsNullOrWhiteSpace(redTeamSkillId))
            {
                for (int i = 0; i < bundle.EnemyTeam.Count; i++)
                {
                    bundle.EnemyTeam[i].Disc.SetSkill(Factory.CreateSkill(redTeamSkillId));
                }
            }

            Runner.LoadSetup(bundle, new BallEntity(new Vector2D(ballStartPos.x, ballStartPos.y)));
            ConfigureBallVisual();
            SpawnSceneVisualsFromRunner();
            Runner.RecordTelemetry();
            SyncAllSceneViews();
        }

        private void SpawnSceneVisualsFromRunner()
        {
            for (int i = 0; i < _spawnedDiscViews.Count; i++)
            {
                if (_spawnedDiscViews[i] != null) Destroy(_spawnedDiscViews[i].gameObject);
            }
            _spawnedDiscViews.Clear();

            _arenaView.RenderArena(CurrentArenaId, Runner.Obstacles, Runner.LeftGoal, Runner.RightGoal);

            ActiveBlueDisc = null;
            ActiveRedDisc = null;

            for (int i = 0; i < Runner.AllDiscs.Count; i++)
            {
                PlayerDisc disc = Runner.AllDiscs[i];
                Rigidbody2D template = disc.Team == Team.Blue ? playerBlue : playerRed;
                GameObject go;

                if (template != null)
                {
                    go = Instantiate(template.gameObject, transform);
                    go.SetActive(true);
                    var legacyInput = go.GetComponent<UnityInputAdapter>();
                    if (legacyInput != null) Destroy(legacyInput);
                    var legacyGk = go.GetComponent<GoalkeeperAI>();
                    if (legacyGk != null) Destroy(legacyGk);
                    var col = go.GetComponent<Collider2D>();
                    if (col != null) col.enabled = false;
                }
                else
                {
                    go = new GameObject();
                    go.transform.SetParent(transform, false);
                    go.AddComponent<SpriteRenderer>();
                }

                go.name = $"Player_{disc.DiscId}";
                var view = go.GetComponent<DiscView>();
                if (view == null) view = go.AddComponent<DiscView>();

                bool selectThis = false;
                if (disc.Team == Team.Blue && ActiveBlueDisc == null)
                {
                    ActiveBlueDisc = disc;
                    Runner.SetHumanControlled(disc, true);
                    selectThis = true;
                }
                else if (disc.Team == Team.Red && IsRedHumanControlled && ActiveRedDisc == null)
                {
                    ActiveRedDisc = disc;
                    Runner.SetHumanControlled(disc, true);
                    selectThis = true;
                }

                view.BindModel(disc, selectThis);
                _spawnedDiscViews.Add(view);
            }
        }

        public PlayerDisc PickControllableDiscNear(Vector2 worldPos, float maxDist)
        {
            // LAN Client không trực tiếp chạy lực cục bộ mà gửi InputPacket về Host
            if (IsLanMatchActive && ActiveLanRole == LanRole.Client) return null;

            var pt = new Vector2D(worldPos.x, worldPos.y);
            PlayerDisc best = null;
            float bestD = maxDist;

            for (int i = 0; i < Runner.AllDiscs.Count; i++)
            {
                PlayerDisc d = Runner.AllDiscs[i];
                bool controllable = d.Team == Team.Blue || (IsLocalPvP && d.Team == Team.Red);
                if (!controllable) continue;

                float dist = Vector2D.Distance(d.Position, pt);
                if (dist <= bestD)
                {
                    bestD = dist;
                    best = d;
                }
            }
            return best;
        }

        public void SelectHumanDisc(PlayerDisc chosen)
        {
            if (chosen == null) return;
            if (chosen.Team == Team.Blue)
            {
                if (ActiveBlueDisc != null) Runner.SetHumanControlled(ActiveBlueDisc, false);
                ActiveBlueDisc = chosen;
                Runner.SetHumanControlled(ActiveBlueDisc, true);
            }
            else if (IsRedHumanControlled && chosen.Team == Team.Red)
            {
                if (ActiveRedDisc != null) Runner.SetHumanControlled(ActiveRedDisc, false);
                ActiveRedDisc = chosen;
                Runner.SetHumanControlled(ActiveRedDisc, true);
            }
            RefreshSelectionHighlights();
        }

        public void CycleTeamSelection(Team team)
        {
            var teamList = new List<PlayerDisc>();
            for (int i = 0; i < Runner.AllDiscs.Count; i++)
            {
                if (Runner.AllDiscs[i].Team == team) teamList.Add(Runner.AllDiscs[i]);
            }
            if (teamList.Count <= 1) return;

            PlayerDisc current = team == Team.Blue ? ActiveBlueDisc : ActiveRedDisc;
            int idx = teamList.IndexOf(current);
            int nextIdx = (idx + 1) % teamList.Count;
            SelectHumanDisc(teamList[nextIdx]);
            Audio?.PlayUiClick();
        }

        private void RefreshSelectionHighlights()
        {
            for (int i = 0; i < _spawnedDiscViews.Count; i++)
            {
                var v = _spawnedDiscViews[i];
                if (v == null || v.Model == null) continue;
                bool selected = ReferenceEquals(v.Model, ActiveBlueDisc) || (IsRedHumanControlled && ReferenceEquals(v.Model, ActiveRedDisc));
                v.SetSelectedHuman(selected);
            }
        }

        public SimulationTelemetryStep StepSingleFrame(float? overrideStepH = null)
        {
            float dt = overrideStepH ?? StepDeltaTime;
            SolverGuard.ValidateTimeStep(dt);

            if (StateMachine.CurrentState == MatchState.Playing)
                StateMachine.SetPaused(true);

            SimulationTelemetryStep step = Runner.Step(dt, allowWhenPaused: true);
            SyncAllSceneViews();
            return step;
        }

        public void SwapSolverRuntime(string solverName)
        {
            var newSolver = Factory.CreatePhysicsSolver(solverName);
            Runner.ExecuteCommand(new SwapSolverCommand(Runner, newSolver));
        }

        public void SwapPlannerRuntime(string plannerName)
        {
            Runner.SetTacticalPlanner(Factory.CreateTacticalPlanner(plannerName));
        }

        public void SetSimulationSpeed(float speed)
        {
            SimulationSpeed = Mathf.Clamp(speed, 0.1f, 3.0f);
        }

        public void SetCustomStepSize(float h)
        {
            SolverGuard.ValidateTimeStep(h);
            StepDeltaTime = h;
        }

        public Task<List<BenchmarkResultRow>> RunBenchmarkAsync()
        {
            int[] sizes = (AppConfig != null && AppConfig.benchmarkSizesN != null && AppConfig.benchmarkSizesN.Length >= 4)
                ? AppConfig.benchmarkSizesN
                : new int[] { 4, 16, 64, 256 };
            ulong seed = Runner.Rng.Seed;
            float dt = StepDeltaTime;

            return Task.Run(() => SimulationBenchmarkSuite.RunCrossBenchmark(sizes, 100, dt, seed));
        }

        private void HandleCoreGoalScored(Team scoringTeam, int blueScore, int redScore)
        {
            Audio?.PlayGoalWhistle();
            Audio?.PlayCrowdCheer();
            Vfx?.SpawnGoalCelebration(Runner.Ball.Position);
            _lanPendingSounds |= LanSoundFlags.Goal;

            // Luật SuddenDeath đã được thực thi trực tiếp trong Core (MatchSimulationRunner -> MatchRulesEngine)
            if (StateMachine.CurrentState == MatchState.Ended)
            {
                FinishMatch();
                return;
            }

            if (_goalResetCoroutine != null) StopCoroutine(_goalResetCoroutine);
            _goalResetCoroutine = StartCoroutine(ResetAfterGoalRoutine());
        }

        private void HandleCoreGoldenGoalStarted()
        {
            Audio?.PlayCountdownBeep();
            _lanPendingSounds |= LanSoundFlags.Countdown;
        }

        private void HandleCoreCollision(string type, Vector2D pos)
        {
            switch (type)
            {
                case "DiscBall":
                    Audio?.PlayKick();
                    Vfx?.SpawnCollisionRipple(pos);
                    _lanPendingSounds |= LanSoundFlags.Kick;
                    break;
                case "Pass":
                    Audio?.PlayPass();
                    _lanPendingSounds |= LanSoundFlags.Pass;
                    break;
                case "GoalPost":
                    Audio?.PlayPostClang();
                    Vfx?.SpawnCollisionRipple(pos);
                    _lanPendingSounds |= LanSoundFlags.PostClang;
                    break;
                case "PinballBumper":
                case "SpeedPad":
                    Audio?.PlayBumperBounce();
                    Vfx?.SpawnCollisionRipple(pos);
                    _lanPendingSounds |= LanSoundFlags.BumperBounce;
                    break;
                default:
                    Audio?.PlayCollision();
                    if (type != "Wall") Vfx?.SpawnCollisionRipple(pos);
                    _lanPendingSounds |= LanSoundFlags.Wall;
                    break;
            }
        }

        private void HandleCoreSkillActivated(PlayerDisc owner, string skillName)
        {
            Audio?.PlaySkill();
            if (owner != null) Vfx?.SpawnSkillAura(owner.Position, skillName);
            _lanPendingSounds |= LanSoundFlags.Skill;
        }

        private void HandleCoreEmojiSent(PlayerDisc sender, string emoteText)
        {
            if (sender == null) return;
            for (int i = 0; i < _spawnedDiscViews.Count; i++)
            {
                if (_spawnedDiscViews[i] != null && ReferenceEquals(_spawnedDiscViews[i].Model, sender))
                {
                    _spawnedDiscViews[i].ShowEmote(emoteText);
                    break;
                }
            }
        }

        public void TogglePause()
        {
            if (StateMachine.CurrentState == MatchState.Ended) return;
            if (IsLanMatchActive && ActiveLanRole == LanRole.Client) return;
            StateMachine.TogglePause();
            Time.timeScale = 1f;
        }

        public void ReplayMatch()
        {
            if (IsLanMatchActive)
            {
                if (ActiveLanRole == LanRole.Host)
                    LaunchLanMatchAsHost();
                return;
            }

            Runner.Rng.ResetSeed(AppConfig.defaultSeed);
            BuildAndSpawnMatch(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId);
            StateMachine.SetPaused(false);
            Time.timeScale = 1f;
            Audio?.PlayKickoffWhistle();
        }

        public void SaveCurrentMatch()
        {
            if (IsLanMatchActive && ActiveLanRole == LanRole.Client)
                throw new InvalidMatchStateException("LAN Client không thể lưu cục bộ trận đấu đang đồng bộ từ Host.");

            SaveGameData data = MatchSnapshotService.CaptureSnapshot(
                Runner,
                CurrentGameMode,
                CurrentArenaId,
                ActiveControlScheme,
                CurrentTeamSize,
                CurrentSkillId,
                ActiveBlueDisc,
                ActiveRedDisc,
                _simAccumulator,
                CurrentBlueNation != null ? CurrentBlueNation.Id : "Brazil",
                CurrentRedNation != null ? CurrentRedNation.Id : "France");

            Storage.SaveGame(data);
        }

        public void LoadSavedMatch()
        {
            if (LanCoordinator != null && LanCoordinator.Role != LanRole.None)
                DisconnectLan("Loaded offline save");

            SaveGameData data = Storage.LoadGame();

            IsLeagueMatchActive = false;
            CurrentGameMode = ParseGameMode(data.gameMode);
            CurrentArenaId = string.IsNullOrWhiteSpace(data.arenaId) ? "Classic" : data.arenaId;
            CurrentBlueNation = NationCatalog.GetById(data.blueNationId);
            CurrentRedNation = NationCatalog.GetById(data.redNationId);
            CurrentDifficulty = Enum.TryParse(data.difficulty, true, out AIDifficulty diff) ? diff : AIDifficulty.Easy;
            CurrentEnableGoldenGoal = data.enableGoldenGoalOvertime;
            CurrentSkillId = string.IsNullOrWhiteSpace(data.selectedSkillId) ? "Screamer" : data.selectedSkillId;
            CurrentTeamSize = data.teamSize > 0 ? Mathf.Clamp(data.teamSize, 1, 4) : 3;
            ActiveControlScheme = ParseControlScheme(data.controlScheme);

            Runner.SetPhysicsSolver(Factory.CreatePhysicsSolver(data.activeSolverName));
            Runner.SetTacticalPlanner(Factory.CreateTacticalPlanner(data.activePlannerName));

            BuildAndSpawnMatch(CurrentGameMode, CurrentArenaId, CurrentTeamSize, CurrentSkillId);
            _simAccumulator = Mathf.Clamp(data.simAccumulator, 0f, StepDeltaTime * 4f);

            MatchSnapshotService.RestoreSnapshotIntoRunner(Runner, Factory, data, resumePlayingOnLoad: true);
            SyncAllSceneViews();
            Time.timeScale = 1f;
        }

        private void FinishMatch()
        {
            if (_matchEndedHandled) return;
            _matchEndedHandled = true;
            Audio?.PlayKickoffWhistle();

            int localScore = (IsLanMatchActive && ActiveLanRole == LanRole.Client)
                ? StateMachine.RedScore
                : StateMachine.BlueScore;
            int oppScore = (IsLanMatchActive && ActiveLanRole == LanRole.Client)
                ? StateMachine.BlueScore
                : StateMachine.RedScore;

            if (localScore > oppScore) Audio?.PlayVictoryFanfare();
            else if (localScore < oppScore) Audio?.PlayDefeatTone();

            HighScoreEntry record = MatchRulesEngine.CreateMatchRecord(
                DateTime.Now.ToString("dd/MM HH:mm"),
                CurrentGameMode,
                CurrentArenaId,
                StateMachine.BlueScore,
                StateMachine.RedScore);
            Storage.RecordMatchResult(record);

            if (IsLeagueMatchActive && LeagueManager != null && !LeagueManager.IsSeasonFinished)
            {
                LeagueManager.RecordPlayerRoundResult(StateMachine.BlueScore, StateMachine.RedScore);
                Storage.SaveLeague(LeagueManager.ExportSaveData());
            }

            uiFlow?.ShowResultScreen(StateMachine.BlueScore, StateMachine.RedScore);
        }

        private IEnumerator ResetAfterGoalRoutine()
        {
            yield return new WaitForSeconds(resetDelayAfterGoal);
            if (StateMachine.CurrentState == MatchState.GoalCelebration)
            {
                MatchRulesEngine.ResetEntitiesToKickoff(Runner, new Vector2D(ballStartPos.x, ballStartPos.y));
                for (int i = 0; i < _spawnedDiscViews.Count; i++)
                {
                    _spawnedDiscViews[i]?.ResetFacingForKickoff();
                }
                SyncAllSceneViews();
                StateMachine.ResumeAfterGoal();
                Audio?.PlayKickoffWhistle();
            }
            _goalResetCoroutine = null;
        }

        private void SyncAllSceneViews()
        {
            if (ball != null && Runner?.Ball != null)
            {
                Vector3 bp = new Vector3(Runner.Ball.Position.X, Runner.Ball.Position.Y, 0f);
                ball.transform.position = bp;
                ball.position = new Vector2(bp.x, bp.y);
                ball.transform.Rotate(0f, 0f, Runner.Ball.Spin * Mathf.Rad2Deg * Time.deltaTime);
            }

            for (int i = 0; i < _spawnedDiscViews.Count; i++)
            {
                _spawnedDiscViews[i]?.SyncFromModel();
            }

            _arenaView?.SyncGoalPosts(Runner.LeftGoal, Runner.RightGoal);
        }

        private static GameMode ParseGameMode(string raw) => raw switch
        {
            "SuddenDeath" => GameMode.SuddenDeath,
            "SkillChallenge" => GameMode.SkillChallenge,
            "LocalPvP" => GameMode.LocalPvP,
            _ => GameMode.Campaign
        };

        private static ControlScheme ParseControlScheme(string raw) => raw switch
        {
            "DragFlick" => ControlScheme.DragFlick,
            "WasdRealTime" => ControlScheme.WasdRealTime,
            _ => ControlScheme.Hybrid
        };

        private static ArenaDatabase CreateFallbackArenas()
        {
            var db = new ArenaDatabase();
            db.arenas.Add(new ArenaConfig { id = "Classic", friction = 0.95f, wallBounciness = 0.72f, goalWidth = 2.4f });
            return db;
        }
    }
}
