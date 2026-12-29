using System;
using System.Collections.Generic;
using NUnit.Framework;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Tests
{
    /// <summary>
    /// [Unit Tests cho LAN Multiplayer (DIP ILanTransport) & Phân loại sự kiện âm thanh mới]
    /// Chạy 100% Headless không cần socket thật bằng LoopbackLanTransport in-memory.
    /// </summary>
    public class LanNetworkingTests
    {
        private sealed class LoopbackLanBus
        {
            public readonly List<LoopbackLanTransport> DiscoveryListeners = new List<LoopbackLanTransport>();
            public LoopbackLanTransport ListeningHost;
        }

        private sealed class LoopbackLanTransport : ILanTransport
        {
            private readonly LoopbackLanBus _bus;
            private readonly Queue<string> _incoming = new Queue<string>();
            private readonly Queue<(string Ip, string Msg)> _discoveries = new Queue<(string, string)>();
            private readonly Queue<string> _errors = new Queue<string>();
            private LoopbackLanTransport _peer;

            public bool IsConnected { get; private set; }
            public bool IsListening { get; private set; }
            public string LocalIpAddress { get; }
            public string RemoteEndPoint { get; private set; } = string.Empty;
            public int ActivePort { get; private set; }

            public LoopbackLanTransport(LoopbackLanBus bus, string localIp)
            {
                _bus = bus;
                LocalIpAddress = localIp;
            }

            public void StartHost(int tcpPort, int discoveryPort)
            {
                StopAll();
                IsListening = true;
                ActivePort = tcpPort;
                _bus.ListeningHost = this;
            }

            public void StartDiscoveryListener(int discoveryPort)
            {
                if (!_bus.DiscoveryListeners.Contains(this))
                    _bus.DiscoveryListeners.Add(this);
            }

            public void ConnectClient(string hostIp, int tcpPort)
            {
                StopAll();
                ActivePort = tcpPort;
                if (_bus.ListeningHost != null && _bus.ListeningHost.IsListening && _bus.ListeningHost.ActivePort == tcpPort)
                {
                    _peer = _bus.ListeningHost;
                    _peer._peer = this;
                    IsConnected = true;
                    _peer.IsConnected = true;
                    RemoteEndPoint = $"{hostIp}:{tcpPort}";
                    _peer.RemoteEndPoint = $"{LocalIpAddress}:54321";
                }
                else
                {
                    _errors.Enqueue($"Connection refused to {hostIp}:{tcpPort}");
                }
            }

            public void SendReliable(string message)
            {
                if (!IsConnected || _peer == null) return;
                _peer._incoming.Enqueue(message);
            }

            public void BroadcastDiscovery(string beaconMessage, int discoveryPort)
            {
                for (int i = 0; i < _bus.DiscoveryListeners.Count; i++)
                {
                    _bus.DiscoveryListeners[i]._discoveries.Enqueue((LocalIpAddress, beaconMessage));
                }
            }

            public bool TryDequeueMessage(out string message)
            {
                if (_incoming.Count > 0)
                {
                    message = _incoming.Dequeue();
                    return true;
                }
                message = null;
                return false;
            }

            public bool TryDequeueDiscovery(out string senderIp, out string beaconMessage)
            {
                if (_discoveries.Count > 0)
                {
                    var item = _discoveries.Dequeue();
                    senderIp = item.Ip;
                    beaconMessage = item.Msg;
                    return true;
                }
                senderIp = null;
                beaconMessage = null;
                return false;
            }

            public bool TryDequeueError(out string errorMessage)
            {
                if (_errors.Count > 0)
                {
                    errorMessage = _errors.Dequeue();
                    return true;
                }
                errorMessage = null;
                return false;
            }

            public void SimulateHardDrop()
            {
                if (_peer != null)
                {
                    _peer.IsConnected = false;
                    _peer._peer = null;
                    _peer = null;
                }
                IsConnected = false;
            }

            public void StopAll()
            {
                SimulateHardDrop();
                if (ReferenceEquals(_bus.ListeningHost, this)) _bus.ListeningHost = null;
                _bus.DiscoveryListeners.Remove(this);
                IsListening = false;
                _incoming.Clear();
                _discoveries.Clear();
                _errors.Clear();
            }

            public void Dispose() => StopAll();
        }

        [Test]
        public void LAN01_WireCodec_RoundTripAndNanRejection_ShouldPreserveExactStateAndGuardCorruption()
        {
            var snap = new LanMatchSnapshotPacket
            {
                Tick = 42,
                BallPosX = 1.25f,
                BallPosY = -0.75f,
                BallVelX = 5.5f,
                BallVelY = -2.25f,
                BallSpin = 1.8f,
                BlueScore = 2,
                RedScore = 1,
                TimeRemaining = 143.5f,
                State = MatchState.Playing,
                IsGoldenGoal = true,
                LeftGoalElapsed = 3.2f,
                RightGoalElapsed = 3.2f,
                ActiveBlueIndex = 0,
                ActiveRedIndex = 3,
                SoundFlags = LanSoundFlags.Kick | LanSoundFlags.PostClang | LanSoundFlags.EmoteBlue,
                EmoteText = "NICE|SHOT",
                Discs = new List<LanDiscNetState>
                {
                    new LanDiscNetState { PosX = -2.5f, PosY = 0.5f, VelX = 1.2f, VelY = -0.4f, Stamina = 88.5f, Cooldown = 1.25f, DynamicRole = 1 },
                    new LanDiscNetState { PosX = 2.5f, PosY = -0.5f, VelX = -1.1f, VelY = 0.3f, Stamina = 72.0f, Cooldown = 0f, DynamicRole = 2 }
                }
            };

            string wire = LanWireCodec.EncodeSnapshot(snap);
            LanMatchSnapshotPacket decoded = LanWireCodec.DecodeSnapshot(wire.Split('|'));

            Assert.That(decoded.Tick, Is.EqualTo(42));
            Assert.That(decoded.BallPosX, Is.EqualTo(1.25f).Within(1e-3f));
            Assert.That(decoded.BallVelY, Is.EqualTo(-2.25f).Within(1e-3f));
            Assert.That(decoded.BlueScore, Is.EqualTo(2));
            Assert.That(decoded.RedScore, Is.EqualTo(1));
            Assert.That(decoded.IsGoldenGoal, Is.True);
            Assert.That(decoded.SoundFlags, Is.EqualTo(LanSoundFlags.Kick | LanSoundFlags.PostClang | LanSoundFlags.EmoteBlue));
            Assert.That(decoded.EmoteText, Is.EqualTo("NICE SHOT")); // Ký tự '|' đã được làm sạch an toàn
            Assert.That(decoded.Discs.Count, Is.EqualTo(2));
            Assert.That(decoded.Discs[0].PosX, Is.EqualTo(-2.5f).Within(1e-3f));

            // Kiểm tra chặn NaN/Infinity khi mã hóa và giải mã
            var badInput = new LanClientInputPacket { MoveX = float.NaN, MoveY = 0f };
            Assert.Throws<NetworkConnectionException>(() => LanWireCodec.EncodeClientInput(badInput));
            Assert.Throws<NetworkConnectionException>(() => LanWireCodec.DecodeClientInput("INP|1|NaN|0|0|0|0".Split('|')));
            Assert.Throws<NetworkConnectionException>(() => LanWireCodec.DecodeSnapshot("SNAP|1|Infinity|0".Split('|')));
        }

        [Test]
        public void LAN02_UdpDiscovery_ShouldAdvertiseRoomsAndExpireStaleEntries()
        {
            var bus = new LoopbackLanBus();
            using var host = new LanMatchCoordinator(new LoopbackLanTransport(bus, "192.168.1.10"));
            using var client = new LanMatchCoordinator(new LoopbackLanTransport(bus, "192.168.1.20"));

            client.StartDiscovery(7778);
            host.StartHost("HUST Disco Room", 7777, 7778, new LanLobbyConfig
            {
                HostNationId = "Brazil",
                ArenaId = "NeonDisco",
                TeamSize = 3,
                MatchMinutes = 4
            });

            host.Tick(0.1f);   // Gửi UDP beacon đầu tiên
            client.Tick(0.1f); // Nhận beacon

            Assert.That(client.DiscoveredRooms.Count, Is.EqualTo(1));
            Assert.That(client.DiscoveredRooms[0].HostIp, Is.EqualTo("192.168.1.10"));
            Assert.That(client.DiscoveredRooms[0].RoomName, Is.EqualTo("HUST Disco Room"));
            Assert.That(client.DiscoveredRooms[0].ArenaId, Is.EqualTo("NeonDisco"));

            // Host đóng phòng -> sau > 4.5s danh sách tự dọn phòng cũ
            host.Disconnect();
            client.Tick(5.0f);
            Assert.That(client.DiscoveredRooms.Count, Is.EqualTo(0));
        }

        [Test]
        public void LAN03_LobbyHandshakeAndReadyGuard_ShouldSyncSettingsAndLaunchMatch()
        {
            var bus = new LoopbackLanBus();
            using var host = new LanMatchCoordinator(new LoopbackLanTransport(bus, "192.168.1.10"));
            using var client = new LanMatchCoordinator(new LoopbackLanTransport(bus, "192.168.1.20"));

            LanLobbyConfig clientStartReceived = null;
            client.OnMatchStartReceived += cfg => clientStartReceived = cfg;

            host.StartHost("Final Match", 7777, 7778, new LanLobbyConfig
            {
                HostNationId = "Argentina",
                ArenaId = "Random",
                TeamSize = 4,
                MatchMinutes = 6,
                HostSkillId = "Screamer"
            });

            client.ConnectToHost("192.168.1.10", 7777, "Spain", "AccelerationBurst");

            // Bơm vài tick trao đổi bắt tay TCP
            for (int i = 0; i < 4; i++)
            {
                host.Tick(0.05f);
                client.Tick(0.05f);
            }

            Assert.That(host.Lobby.ClientConnected, Is.True);
            Assert.That(host.Lobby.ClientNationId, Is.EqualTo("Spain"));
            Assert.That(client.Lobby.HostNationId, Is.EqualTo("Argentina"));
            Assert.That(client.Lobby.TeamSize, Is.EqualTo(4));

            // Host không được bắt đầu khi Client chưa Ready
            Assert.Throws<NetworkConnectionException>(() => host.StartMatchAsHost("Ice", 999UL));

            // Client nhấn Ready -> Host bấm Start -> cả 2 đồng bộ sang InMatch với sân Ice & seed 999
            client.UpdateClientSelection("Spain", "MagneticShield", ready: true);
            host.Tick(0.05f);
            client.Tick(0.05f);

            Assert.That(host.Lobby.ClientReady, Is.True);
            Assert.That(host.Lobby.ClientSkillId, Is.EqualTo("MagneticShield"));

            host.StartMatchAsHost("Ice", 999UL);
            client.Tick(0.05f);

            Assert.That(host.State, Is.EqualTo(LanSessionState.InMatch));
            Assert.That(client.State, Is.EqualTo(LanSessionState.InMatch));
            Assert.That(clientStartReceived, Is.Not.Null);
            Assert.That(clientStartReceived.ResolvedArenaId, Is.EqualTo("Ice"));
            Assert.That(clientStartReceived.MatchSeed, Is.EqualTo(999UL));
        }

        [Test]
        public void LAN04_HostAuthoritativeInputAndSnapshot_ShouldSynchronizePhysicsExactly()
        {
            var bus = new LoopbackLanBus();
            using var host = new LanMatchCoordinator(new LoopbackLanTransport(bus, "127.0.0.1"));
            using var client = new LanMatchCoordinator(new LoopbackLanTransport(bus, "127.0.0.1"));

            host.StartHost("SyncTest", 7777, 7778);
            client.ConnectToHost("127.0.0.1", 7777, "France", "Screamer");
            host.Tick(0.05f);
            client.Tick(0.05f);
            client.UpdateClientSelection("France", "Screamer", true);
            host.Tick(0.05f);
            host.StartMatchAsHost("Classic", 2026UL);
            client.Tick(0.05f);

            // Tạo 2 MatchSimulationRunner độc lập cho Host và Client
            var factory = new EntityFactory(new ArenaDatabase(), new BalancingDatabase());
            var hostBus = new MatchEventBus();
            var clientBus = new MatchEventBus();
            var hostRunner = new MatchSimulationRunner(new RungeKutta4Solver(), new CollisionResolver(), new PotentialFieldPlanner(), hostBus, new XorShiftRng(2026UL));
            var clientRunner = new MatchSimulationRunner(new RungeKutta4Solver(), new CollisionResolver(), new PotentialFieldPlanner(), clientBus, new XorShiftRng(2026UL));
            hostRunner.LoadSetup(factory.CreateMatchSetup(GameMode.LocalPvP, "Classic", 2, "Screamer"));
            clientRunner.LoadSetup(factory.CreateMatchSetup(GameMode.LocalPvP, "Classic", 2, "Screamer"));

            LanMatchSnapshotPacket latestClientSnap = null;
            client.OnSnapshotReceived += snap =>
            {
                latestClientSnap = snap;
                LanMatchCoordinator.ApplySnapshotToRunner(clientRunner, snap);
            };

            // Client gửi Input di chuyển sang trái + Sút
            client.SendClientInput(new LanClientInputPacket
            {
                MoveX = -1f,
                MoveY = 0f,
                KickPressed = true,
                KickChargeRatio = 0.8f
            });
            host.Tick(0.016f);

            bool gotInput = host.ConsumeLatestClientInput(out LanClientInputPacket receivedInput);
            Assert.That(gotInput, Is.True);
            Assert.That(receivedInput.MoveX, Is.EqualTo(-1f).Within(1e-3f));
            Assert.That(receivedInput.KickPressed, Is.True);

            // Host đẩy bóng + chạy mô phỏng + gửi Snapshot
            hostRunner.Ball.Velocity = new Vector2D(6.4f, 1.2f);
            hostRunner.Step(0.016f);
            host.SendHostSnapshot(LanMatchCoordinator.CaptureSnapshot(hostRunner, 0, 2, LanSoundFlags.Kick));
            client.Tick(0.016f);

            Assert.That(latestClientSnap, Is.Not.Null);
            Assert.That(clientRunner.Ball.Position.X, Is.EqualTo(hostRunner.Ball.Position.X).Within(2e-3f));
            Assert.That(clientRunner.Ball.Position.Y, Is.EqualTo(hostRunner.Ball.Position.Y).Within(2e-3f));
            Assert.That(clientRunner.Ball.Velocity.X, Is.EqualTo(hostRunner.Ball.Velocity.X).Within(2e-3f));
            Assert.That(clientRunner.StateMachine.TimeRemaining, Is.EqualTo(hostRunner.StateMachine.TimeRemaining).Within(2e-2f));
        }

        [Test]
        public void LAN05_DisconnectAndInvalidPort_ShouldTriggerRecoveryAndDomainException()
        {
            var bus = new LoopbackLanBus();
            var hostTransport = new LoopbackLanTransport(bus, "192.168.1.10");
            var clientTransport = new LoopbackLanTransport(bus, "192.168.1.20");
            using var host = new LanMatchCoordinator(hostTransport);
            using var client = new LanMatchCoordinator(clientTransport);

            Assert.Throws<OutOfDomainParameterException>(() => host.StartHost("BadPort", 80, 7778));

            string disconnectReason = null;
            host.OnDisconnected += r => disconnectReason = r;

            host.StartHost("DropRoom", 7777, 7778);
            client.ConnectToHost("192.168.1.10", 7777, "England", "Screamer");
            host.Tick(0.05f);
            client.Tick(0.05f);
            client.UpdateClientSelection("England", "Screamer", true);
            host.Tick(0.05f);
            host.StartMatchAsHost("Classic", 123UL);
            client.Tick(0.05f);

            // Giả lập đứt mạng đột ngột giữa trận
            clientTransport.SimulateHardDrop();
            host.Tick(0.05f);

            Assert.That(host.State, Is.EqualTo(LanSessionState.Disconnected));
            Assert.That(disconnectReason, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void LAN06_CollisionResolver_ShouldDistinguishGoalPostFromRegularWall()
        {
            var resolver = new CollisionResolver();
            var bounds = new ArenaBounds(8.0f, 4.6f, 1.2f, 0.7f);
            var leftGoal = new GoalFrame(Team.Blue, -8.0f, 1.2f);
            var rightGoal = new GoalFrame(Team.Red, 8.0f, 1.2f);

            // 1. Đập cột dọc khung thành phải (8.0, 1.2)
            var ballPost = new BallEntity(new Vector2D(7.72f, 1.2f)) { Velocity = new Vector2D(6f, 0f) };
            bool hit1 = resolver.ResolveBallWallCollision(ballPost, bounds, leftGoal, rightGoal, 0.8f);
            Assert.That(hit1, Is.True);
            Assert.That(resolver.LastWallHitWasGoalPost, Is.True);

            // 2. Đập tường trên ở giữa sân (0, 4.55) -> không phải cột khung thành
            var ballWall = new BallEntity(new Vector2D(0f, 4.55f)) { Velocity = new Vector2D(0f, 5f) };
            bool hit2 = resolver.ResolveBallWallCollision(ballWall, bounds, leftGoal, rightGoal, 0.8f);
            Assert.That(hit2, Is.True);
            Assert.That(resolver.LastWallHitWasGoalPost, Is.False);
        }

        [Test]
        public void LAN07_PassBallCommand_ShouldEmitDistinctPassAudioEvent()
        {
            var eventBus = new MatchEventBus();
            string lastCollisionType = null;
            eventBus.OnCollisionOccurred += (t, _) => lastCollisionType = t;

            var passer = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(0f, 0f) };
            var mate = new PlayerDisc(new ScreamerSkill(), team: Team.Blue) { Position = new Vector2D(3.2f, 0.8f) };
            var ball = new BallEntity(new Vector2D(0.42f, 0f));

            var passCmd = new PassBallCommand(passer, ball, new[] { passer, mate }, 7.6f, 0.44f, eventBus);
            passCmd.Execute();

            Assert.That(passCmd.DidPassBall, Is.True);
            Assert.That(lastCollisionType, Is.EqualTo("Pass"));
        }
    }
}
