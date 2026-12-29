using System;
using System.Collections.Generic;
using System.Globalization;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Core LAN Coordinator - Kiến trúc Host-Authoritative]
    /// 100% Pure C# (0 UnityEngine, 0 System.Net.Sockets) thông qua DIP ILanTransport:
    /// - Host giữ toàn bộ chân lý vật lý (MatchSimulationRunner) & gửi Snapshot 60Hz.
    /// - Client gửi InputPacket (WASD/Kick/Pass/Skill/Switch/Emote) và áp Snapshot.
    /// - Quản lý phòng chờ LAN, UDP Auto-Discovery, Ping/Pong RTT và phục hồi khi mất kết nối.
    /// </summary>
    public sealed class LanMatchCoordinator : IDisposable
    {
        private readonly ILanTransport _transport;
        private readonly List<LanDiscoveredRoom> _discoveredRooms = new List<LanDiscoveredRoom>();

        private int _discoveryPort = 7778;
        private float _beaconAccumulator;
        private float _pingAccumulator;
        private float _secondsSinceLastPeerPacket;
        private bool _wasTransportConnected;
        private int _clientInputSeq;

        private LanClientInputPacket _bufferedClientInput;
        private bool _hasBufferedClientInput;

        public LanRole Role { get; private set; } = LanRole.None;
        public LanSessionState State { get; private set; } = LanSessionState.Idle;
        public LanLobbyConfig Lobby { get; private set; } = new LanLobbyConfig();
        public IReadOnlyList<LanDiscoveredRoom> DiscoveredRooms => _discoveredRooms;
        public int PingMs { get; private set; }
        public string LocalIpAddress => _transport.LocalIpAddress;
        public int ActivePort => _transport.ActivePort;
        public string RemoteEndPoint => _transport.RemoteEndPoint;
        public string LastStatusMessage { get; private set; } = "Ready for LAN Multiplayer.";
        public string LastErrorMessage { get; private set; } = string.Empty;
        public bool IsActiveMatch => State == LanSessionState.InMatch;
        public bool IsConnected => _transport.IsConnected;

        public event Action<LanLobbyConfig> OnLobbyUpdated;
        public event Action<LanLobbyConfig> OnMatchStartReceived;
        public event Action<LanMatchSnapshotPacket> OnSnapshotReceived;
        public event Action<string> OnDisconnected;
        public event Action<string> OnPeerEventNotice;

        public LanMatchCoordinator(ILanTransport transport)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        public void StartHost(string roomName, int tcpPort, int discoveryPort, LanLobbyConfig initialConfig = null)
        {
            ValidatePort(tcpPort, nameof(tcpPort));
            ValidatePort(discoveryPort, nameof(discoveryPort));

            StopInternal();
            _discoveryPort = discoveryPort;
            Lobby = initialConfig != null ? initialConfig.Clone() : new LanLobbyConfig();
            Lobby.RoomName = LanWireCodec.SanitizeToken(roomName, "Disco Arena LAN");
            Lobby.ClientConnected = false;
            Lobby.ClientReady = false;

            _transport.StartHost(tcpPort, discoveryPort);
            Role = LanRole.Host;
            State = LanSessionState.HostingLobby;
            _wasTransportConnected = false;
            _beaconAccumulator = 1.0f; // Broadcast ngay lập tức ở tick đầu tiên
            _pingAccumulator = 0f;
            _secondsSinceLastPeerPacket = 0f;
            PingMs = 0;
            LastErrorMessage = string.Empty;
            LastStatusMessage = $"Hosting '{Lobby.RoomName}' on {LocalIpAddress}:{tcpPort} (waiting for Client)...";
            OnLobbyUpdated?.Invoke(Lobby.Clone());
        }

        public void StartDiscovery(int discoveryPort)
        {
            ValidatePort(discoveryPort, nameof(discoveryPort));
            _discoveryPort = discoveryPort;
            _discoveredRooms.Clear();
            _transport.StartDiscoveryListener(discoveryPort);
            LastStatusMessage = $"Scanning LAN on UDP port {discoveryPort}...";
        }

        public void ConnectToHost(string hostIp, int tcpPort, string clientNationId, string clientSkillId)
        {
            if (string.IsNullOrWhiteSpace(hostIp))
                throw new NetworkConnectionException("EmptyIP", "Host IP address cannot be empty.");
            ValidatePort(tcpPort, nameof(tcpPort));

            StopInternal();
            Lobby = new LanLobbyConfig
            {
                ClientNationId = LanWireCodec.SanitizeToken(clientNationId, "France"),
                ClientSkillId = LanWireCodec.SanitizeToken(clientSkillId, "Screamer"),
                ClientConnected = false,
                ClientReady = false
            };

            Role = LanRole.Client;
            State = LanSessionState.Connecting;
            _wasTransportConnected = false;
            _pingAccumulator = 0f;
            _secondsSinceLastPeerPacket = 0f;
            PingMs = 0;
            LastErrorMessage = string.Empty;
            LastStatusMessage = $"Connecting to {hostIp.Trim()}:{tcpPort}...";
            _transport.ConnectClient(hostIp.Trim(), tcpPort);
        }

        public void UpdateHostLobbyConfig(LanLobbyConfig updated)
        {
            if (Role != LanRole.Host || updated == null) return;
            bool clientConn = Lobby.ClientConnected;
            bool clientReady = Lobby.ClientReady;
            string clientNation = Lobby.ClientNationId;
            string clientSkill = Lobby.ClientSkillId;

            Lobby = updated.Clone();
            Lobby.ClientConnected = clientConn;
            Lobby.ClientReady = clientReady;
            Lobby.ClientNationId = clientNation;
            Lobby.ClientSkillId = clientSkill;

            if (_transport.IsConnected)
            {
                _transport.SendReliable(LanWireCodec.EncodeLobby(Lobby));
            }
            OnLobbyUpdated?.Invoke(Lobby.Clone());
        }

        public void UpdateClientSelection(string nationId, string skillId, bool ready)
        {
            if (Role != LanRole.Client) return;
            Lobby.ClientNationId = LanWireCodec.SanitizeToken(nationId, Lobby.ClientNationId);
            Lobby.ClientSkillId = LanWireCodec.SanitizeToken(skillId, Lobby.ClientSkillId);
            Lobby.ClientReady = ready;

            if (_transport.IsConnected)
            {
                _transport.SendReliable(LanWireCodec.EncodeClientHello(Lobby.ClientNationId, Lobby.ClientSkillId, Lobby.ClientReady));
            }
            OnLobbyUpdated?.Invoke(Lobby.Clone());
        }

        public void StartMatchAsHost(string resolvedArenaId, ulong matchSeed)
        {
            if (Role != LanRole.Host || !_transport.IsConnected)
                throw new NetworkConnectionException("Host", "Chưa có Client kết nối để bắt đầu trận đấu LAN.");
            if (!Lobby.ClientReady)
                throw new NetworkConnectionException("Host", "Client chưa nhấn Ready trong phòng chờ LAN.");

            Lobby.ResolvedArenaId = LanWireCodec.SanitizeToken(resolvedArenaId, "Classic");
            Lobby.MatchSeed = matchSeed;
            State = LanSessionState.InMatch;
            _bufferedClientInput = default;
            _hasBufferedClientInput = false;

            _transport.SendReliable(LanWireCodec.EncodeMatchStart(Lobby));
            LastStatusMessage = $"LAN Match LIVE ({Lobby.HostNationId} vs {Lobby.ClientNationId} @ {Lobby.ResolvedArenaId})";
            OnMatchStartReceived?.Invoke(Lobby.Clone());
        }

        public void ReturnToLobbyAfterMatch()
        {
            if (Role == LanRole.None) return;
            if (_transport.IsConnected)
            {
                State = Role == LanRole.Host ? LanSessionState.HostingLobby : LanSessionState.ConnectedLobby;
                Lobby.ClientReady = false;
                if (Role == LanRole.Host)
                    _transport.SendReliable(LanWireCodec.EncodeLobby(Lobby));
                else
                    _transport.SendReliable(LanWireCodec.EncodeClientHello(Lobby.ClientNationId, Lobby.ClientSkillId, false));
                OnLobbyUpdated?.Invoke(Lobby.Clone());
            }
            else
            {
                State = LanSessionState.Disconnected;
            }
        }

        public void SendClientInput(LanClientInputPacket input)
        {
            if (Role != LanRole.Client || State != LanSessionState.InMatch || !_transport.IsConnected) return;
            input.Sequence = ++_clientInputSeq;
            _transport.SendReliable(LanWireCodec.EncodeClientInput(input));
        }

        public bool ConsumeLatestClientInput(out LanClientInputPacket input)
        {
            input = _bufferedClientInput;
            if (!_hasBufferedClientInput) return false;

            // Xóa cờ kích hoạt 1 lần (edge-triggered) sau khi Host đã tiêu thụ, giữ nguyên hướng di chuyển mượt
            _bufferedClientInput.KickPressed = false;
            _bufferedClientInput.PassPressed = false;
            _bufferedClientInput.SkillPressed = false;
            _bufferedClientInput.SwitchDiscPressed = false;
            _bufferedClientInput.EmotePressed = false;
            return true;
        }

        public void SendHostSnapshot(LanMatchSnapshotPacket snapshot)
        {
            if (Role != LanRole.Host || State != LanSessionState.InMatch || !_transport.IsConnected || snapshot == null) return;
            _transport.SendReliable(LanWireCodec.EncodeSnapshot(snapshot));
        }

        public void Disconnect(string reason = "Closed by user")
        {
            if (_transport.IsConnected)
            {
                try
                {
                    _transport.SendReliable(LanWireCodec.EncodeBye(reason));
                }
                catch (NetworkConnectionException ex)
                {
                    LastErrorMessage = ex.Message;
                }
            }
            StopInternal();
            LastStatusMessage = $"Disconnected ({reason}).";
        }

        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f) return;

            PollTransportErrors();
            PollDiscoveryBeacons(deltaTime);

            if (Role == LanRole.None) return;

            // 1. Theo dõi sự kiện kết nối mới / rớt mạng TCP
            bool nowConnected = _transport.IsConnected;
            if (nowConnected && !_wasTransportConnected)
            {
                _wasTransportConnected = true;
                _secondsSinceLastPeerPacket = 0f;
                HandlePeerConnected();
            }
            else if (!nowConnected && _wasTransportConnected)
            {
                _wasTransportConnected = false;
                HandlePeerLost("Mất kết nối TCP với đối thủ LAN.");
                return;
            }

            // 2. Host phát UDP Auto-Discovery beacon định kỳ khi đang đợi Client
            if (Role == LanRole.Host && State == LanSessionState.HostingLobby && !nowConnected)
            {
                _beaconAccumulator += deltaTime;
                if (_beaconAccumulator >= 1.0f)
                {
                    _beaconAccumulator = 0f;
                    _transport.BroadcastDiscovery(LanWireCodec.EncodeDiscoveryBeacon(_transport.ActivePort, Lobby), _discoveryPort);
                }
            }

            // 3. Xử lý toàn bộ thông điệp đến
            while (_transport.TryDequeueMessage(out string msg))
            {
                _secondsSinceLastPeerPacket = 0f;
                ProcessIncomingMessage(msg);
            }

            // 4. Gửi PING giữ kết nối & đo độ trễ RTT (ms)
            if (nowConnected)
            {
                _pingAccumulator += deltaTime;
                if (_pingAccumulator >= 1.0f)
                {
                    _pingAccumulator = 0f;
                    long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _transport.SendReliable(LanWireCodec.EncodePing(nowMs));
                }

                _secondsSinceLastPeerPacket += deltaTime;
                if (_secondsSinceLastPeerPacket > 7.5f)
                {
                    HandlePeerLost("Kết nối LAN quá hạn phản hồi (timeout > 7.5s).");
                }
            }
        }

        private void HandlePeerConnected()
        {
            if (Role == LanRole.Host)
            {
                Lobby.ClientConnected = true;
                Lobby.ClientReady = false;
                LastStatusMessage = $"Client connected from {RemoteEndPoint}!";
                _transport.SendReliable(LanWireCodec.EncodeLobby(Lobby));
                OnLobbyUpdated?.Invoke(Lobby.Clone());
                OnPeerEventNotice?.Invoke("Client joined LAN room!");
            }
            else if (Role == LanRole.Client)
            {
                State = LanSessionState.ConnectedLobby;
                Lobby.ClientConnected = true;
                LastStatusMessage = $"Connected to Host ({RemoteEndPoint})!";
                _transport.SendReliable(LanWireCodec.EncodeClientHello(Lobby.ClientNationId, Lobby.ClientSkillId, Lobby.ClientReady));
                OnLobbyUpdated?.Invoke(Lobby.Clone());
                OnPeerEventNotice?.Invoke("Connected to LAN Host!");
            }
        }

        private void HandlePeerLost(string reason)
        {
            if (Role == LanRole.Host && State == LanSessionState.HostingLobby)
            {
                Lobby.ClientConnected = false;
                Lobby.ClientReady = false;
                LastStatusMessage = $"Client left room. Still hosting on {LocalIpAddress}:{ActivePort}...";
                OnLobbyUpdated?.Invoke(Lobby.Clone());
                OnPeerEventNotice?.Invoke("Client disconnected from lobby.");
                return;
            }

            State = LanSessionState.Disconnected;
            Lobby.ClientConnected = false;
            Lobby.ClientReady = false;
            LastErrorMessage = reason;
            LastStatusMessage = reason;
            _transport.StopAll();
            OnDisconnected?.Invoke(reason);
        }

        private void ProcessIncomingMessage(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string[] parts = raw.Split('|');
            if (parts.Length == 0) return;

            try
            {
                switch (parts[0])
                {
                    case "PING":
                        if (parts.Length >= 2)
                            _transport.SendReliable($"PONG|{parts[1]}");
                        break;

                    case "PONG":
                        if (parts.Length >= 2 && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long sentMs))
                        {
                            long rtt = Math.Max(0L, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - sentMs);
                            PingMs = (int)Math.Min(999L, rtt);
                        }
                        break;

                    case "HELLO":
                        if (Role == LanRole.Host)
                        {
                            bool prevReady = Lobby.ClientReady;
                            LanWireCodec.DecodeClientHello(parts, out string nationId, out string skillId, out bool ready);
                            Lobby.ClientConnected = true;
                            Lobby.ClientNationId = nationId;
                            Lobby.ClientSkillId = skillId;
                            Lobby.ClientReady = ready;
                            _transport.SendReliable(LanWireCodec.EncodeLobby(Lobby));
                            OnLobbyUpdated?.Invoke(Lobby.Clone());
                            if (ready && !prevReady)
                                OnPeerEventNotice?.Invoke("Client is READY!");
                        }
                        break;

                    case "LOBBY":
                        if (Role == LanRole.Client)
                        {
                            LanLobbyConfig remoteCfg = LanWireCodec.DecodeLobby(parts);
                            Lobby = remoteCfg;
                            if (State == LanSessionState.Connecting) State = LanSessionState.ConnectedLobby;
                            OnLobbyUpdated?.Invoke(Lobby.Clone());
                        }
                        break;

                    case "START":
                        if (Role == LanRole.Client)
                        {
                            LanLobbyConfig startCfg = LanWireCodec.DecodeMatchStart(parts);
                            Lobby.ResolvedArenaId = startCfg.ResolvedArenaId;
                            Lobby.ArenaId = startCfg.ResolvedArenaId;
                            Lobby.MatchSeed = startCfg.MatchSeed;
                            Lobby.HostNationId = startCfg.HostNationId;
                            Lobby.ClientNationId = startCfg.ClientNationId;
                            Lobby.TeamSize = startCfg.TeamSize;
                            Lobby.MatchMinutes = startCfg.MatchMinutes;
                            Lobby.HostSkillId = startCfg.HostSkillId;
                            Lobby.ClientSkillId = startCfg.ClientSkillId;
                            Lobby.EnableGoldenGoal = startCfg.EnableGoldenGoal;
                            State = LanSessionState.InMatch;
                            LastStatusMessage = $"Match started on {Lobby.ResolvedArenaId}!";
                            OnMatchStartReceived?.Invoke(Lobby.Clone());
                        }
                        break;

                    case "INP":
                        if (Role == LanRole.Host && State == LanSessionState.InMatch)
                        {
                            LanClientInputPacket incoming = LanWireCodec.DecodeClientInput(parts);
                            MergeClientInput(incoming);
                        }
                        break;

                    case "SNAP":
                        if (Role == LanRole.Client && State == LanSessionState.InMatch)
                        {
                            LanMatchSnapshotPacket snap = LanWireCodec.DecodeSnapshot(parts);
                            OnSnapshotReceived?.Invoke(snap);
                        }
                        break;

                    case "BYE":
                        string reason = parts.Length >= 2 ? parts[1] : "Peer left session.";
                        HandlePeerLost($"Đối thủ đã rời phòng ({reason}).");
                        break;
                }
            }
            catch (NetworkConnectionException ex)
            {
                LastErrorMessage = ex.Message;
            }
        }

        private void MergeClientInput(LanClientInputPacket incoming)
        {
            if (!_hasBufferedClientInput)
            {
                _bufferedClientInput = incoming;
                _hasBufferedClientInput = true;
                return;
            }

            // Giữ lại các phím bấm dạng xung (OR) cho đến khi Host tiêu thụ trong FixedStep
            _bufferedClientInput.Sequence = incoming.Sequence;
            _bufferedClientInput.MoveX = incoming.MoveX;
            _bufferedClientInput.MoveY = incoming.MoveY;
            _bufferedClientInput.KickChargeRatio = incoming.KickChargeRatio;
            if (incoming.KickPressed) _bufferedClientInput.KickPressed = true;
            if (incoming.PassPressed) _bufferedClientInput.PassPressed = true;
            if (incoming.SkillPressed) _bufferedClientInput.SkillPressed = true;
            if (incoming.SwitchDiscPressed) _bufferedClientInput.SwitchDiscPressed = true;
            if (incoming.EmotePressed)
            {
                _bufferedClientInput.EmotePressed = true;
                _bufferedClientInput.EmoteIndex = incoming.EmoteIndex;
            }
        }

        private void PollDiscoveryBeacons(float dt)
        {
            for (int i = _discoveredRooms.Count - 1; i >= 0; i--)
            {
                _discoveredRooms[i].SecondsSinceLastSeen += dt;
                if (_discoveredRooms[i].SecondsSinceLastSeen > 4.5f)
                    _discoveredRooms.RemoveAt(i);
            }

            while (_transport.TryDequeueDiscovery(out string senderIp, out string beacon))
            {
                if (!LanWireCodec.TryDecodeDiscoveryBeacon(beacon, senderIp, out LanDiscoveredRoom parsed))
                    continue;

                int existingIdx = -1;
                for (int i = 0; i < _discoveredRooms.Count; i++)
                {
                    if (string.Equals(_discoveredRooms[i].HostIp, parsed.HostIp, StringComparison.OrdinalIgnoreCase) &&
                        _discoveredRooms[i].TcpPort == parsed.TcpPort)
                    {
                        existingIdx = i;
                        break;
                    }
                }

                if (existingIdx >= 0) _discoveredRooms[existingIdx] = parsed;
                else _discoveredRooms.Add(parsed);
            }
        }

        private void PollTransportErrors()
        {
            while (_transport.TryDequeueError(out string err))
            {
                if (string.IsNullOrWhiteSpace(err)) continue;
                LastErrorMessage = err;
                if (State == LanSessionState.Connecting)
                {
                    State = LanSessionState.Disconnected;
                    LastStatusMessage = err;
                    OnDisconnected?.Invoke(err);
                }
            }
        }

        public static LanMatchSnapshotPacket CaptureSnapshot(
            MatchSimulationRunner runner,
            int activeBlueIndex,
            int activeRedIndex,
            LanSoundFlags soundFlags,
            string emoteText = "")
        {
            if (runner == null) throw new ArgumentNullException(nameof(runner));
            var snap = new LanMatchSnapshotPacket
            {
                Tick = runner.StepCount,
                BallPosX = runner.Ball.Position.X,
                BallPosY = runner.Ball.Position.Y,
                BallVelX = runner.Ball.Velocity.X,
                BallVelY = runner.Ball.Velocity.Y,
                BallSpin = runner.Ball.Spin,
                BlueScore = runner.StateMachine.BlueScore,
                RedScore = runner.StateMachine.RedScore,
                TimeRemaining = runner.StateMachine.TimeRemaining,
                State = runner.StateMachine.CurrentState,
                IsGoldenGoal = runner.StateMachine.IsGoldenGoalOvertime,
                LeftGoalElapsed = runner.LeftGoal != null ? runner.LeftGoal.ElapsedTime : 0f,
                RightGoalElapsed = runner.RightGoal != null ? runner.RightGoal.ElapsedTime : 0f,
                ActiveBlueIndex = activeBlueIndex,
                ActiveRedIndex = activeRedIndex,
                SoundFlags = soundFlags,
                EmoteText = emoteText ?? string.Empty,
                Discs = new List<LanDiscNetState>(runner.AllDiscs.Count)
            };

            for (int i = 0; i < runner.AllDiscs.Count; i++)
            {
                PlayerDisc d = runner.AllDiscs[i];
                snap.Discs.Add(new LanDiscNetState
                {
                    PosX = d.Position.X,
                    PosY = d.Position.Y,
                    VelX = d.Velocity.X,
                    VelY = d.Velocity.Y,
                    Stamina = d.Stamina,
                    Cooldown = d.Cooldown.Remaining,
                    DynamicRole = (int)d.AssignedDynamicRole
                });
            }
            return snap;
        }

        public static void ApplySnapshotToRunner(MatchSimulationRunner runner, LanMatchSnapshotPacket snap)
        {
            if (runner == null) throw new ArgumentNullException(nameof(runner));
            if (snap == null) throw new ArgumentNullException(nameof(snap));

            runner.Ball.Position = new Vector2D(snap.BallPosX, snap.BallPosY);
            runner.Ball.Velocity = new Vector2D(snap.BallVelX, snap.BallVelY);
            runner.Ball.Spin = snap.BallSpin;

            runner.LeftGoal?.RestoreMotion(snap.LeftGoalElapsed);
            runner.RightGoal?.RestoreMotion(snap.RightGoalElapsed);

            int count = Math.Min(runner.AllDiscs.Count, snap.Discs.Count);
            for (int i = 0; i < count; i++)
            {
                LanDiscNetState ds = snap.Discs[i];
                runner.AllDiscs[i].ApplyNetworkState(
                    new Vector2D(ds.PosX, ds.PosY),
                    new Vector2D(ds.VelX, ds.VelY),
                    ds.Stamina,
                    ds.Cooldown,
                    (DynamicTacticalRole)Math.Clamp(ds.DynamicRole, 0, 3));
            }

            runner.StateMachine.RestoreState(snap.BlueScore, snap.RedScore, snap.TimeRemaining, snap.State, snap.IsGoldenGoal);
        }

        private void StopInternal()
        {
            _transport.StopAll();
            Role = LanRole.None;
            State = LanSessionState.Idle;
            _wasTransportConnected = false;
            _hasBufferedClientInput = false;
            _bufferedClientInput = default;
            PingMs = 0;
        }

        private static void ValidatePort(int port, string paramName)
        {
            if (port < 1024 || port > 65535)
                throw new OutOfDomainParameterException(paramName, port, "[1024, 65535]");
        }

        public void Dispose()
        {
            StopInternal();
            _transport.Dispose();
        }
    }
}
