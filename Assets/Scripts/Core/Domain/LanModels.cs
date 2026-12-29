using System;
using System.Collections.Generic;

namespace DiscoFootball.Core.Domain
{
    public enum LanRole
    {
        None = 0,
        Host = 1,
        Client = 2
    }

    public enum LanSessionState
    {
        Idle = 0,
        HostingLobby = 1,
        Connecting = 2,
        ConnectedLobby = 3,
        InMatch = 4,
        Disconnected = 5
    }

    [Flags]
    public enum LanSoundFlags
    {
        None = 0,
        Kick = 1 << 0,
        Pass = 1 << 1,
        PostClang = 1 << 2,
        BumperBounce = 1 << 3,
        Skill = 1 << 4,
        Goal = 1 << 5,
        Countdown = 1 << 6,
        EmoteBlue = 1 << 7,
        EmoteRed = 1 << 8,
        Wall = 1 << 9
    }

    /// <summary>
    /// [Value Object] Phòng LAN được phát hiện tự động qua gói tin UDP Broadcast Discovery.
    /// </summary>
    public sealed class LanDiscoveredRoom
    {
        public string HostIp { get; set; }
        public int TcpPort { get; set; }
        public string RoomName { get; set; }
        public string HostNationId { get; set; }
        public string ArenaId { get; set; }
        public int TeamSize { get; set; }
        public int MatchMinutes { get; set; }
        public float SecondsSinceLastSeen { get; set; }
    }

    /// <summary>
    /// [Domain Model] Cấu hình phòng chờ LAN (đồng bộ realtime giữa Host và Client).
    /// </summary>
    [Serializable]
    public sealed class LanLobbyConfig
    {
        public string RoomName = "Disco Arena LAN";
        public string HostNationId = "Brazil";
        public string ClientNationId = "France";
        public string ArenaId = "Random";
        public int TeamSize = 3;
        public int MatchMinutes = 4;
        public string HostSkillId = "Screamer";
        public string ClientSkillId = "Screamer";
        public bool EnableGoldenGoal = true;
        public bool ClientConnected;
        public bool ClientReady;
        public string ResolvedArenaId = "Classic";
        public ulong MatchSeed = 202604090UL;

        public LanLobbyConfig Clone() => (LanLobbyConfig)MemberwiseClone();
    }

    /// <summary>
    /// [Domain Packet] Đầu vào điều khiển do Client gửi lên Host mỗi bước (Host-Authoritative).
    /// </summary>
    public struct LanClientInputPacket
    {
        public int Sequence;
        public float MoveX;
        public float MoveY;
        public bool KickPressed;
        public float KickChargeRatio;
        public bool PassPressed;
        public bool SkillPressed;
        public bool SwitchDiscPressed;
        public bool EmotePressed;
        public int EmoteIndex;

        public Vector2D MoveDirection
        {
            get
            {
                // gói tin lỗi thì coi như không bấm gì, không để host ném exception
                if (float.IsNaN(MoveX) || float.IsInfinity(MoveX) || float.IsNaN(MoveY) || float.IsInfinity(MoveY))
                    return Vector2D.Zero;
                var v = new Vector2D(MoveX, MoveY);
                return v.Magnitude > 1f ? v.Normalized : v;
            }
        }
    }

    /// <summary>
    /// [Domain Packet] Trạng thái động học của 1 đĩa cầu thủ trong gói Snapshot mạng.
    /// </summary>
    public struct LanDiscNetState
    {
        public float PosX;
        public float PosY;
        public float VelX;
        public float VelY;
        public float Stamina;
        public float Cooldown;
        public int DynamicRole;
    }

    /// <summary>
    /// [Domain Packet] Toàn bộ ảnh chụp trạng thái trận đấu từ Host truyền sang Client ở 60Hz.
    /// </summary>
    public sealed class LanMatchSnapshotPacket
    {
        public int Tick;
        public float BallPosX;
        public float BallPosY;
        public float BallVelX;
        public float BallVelY;
        public float BallSpin;
        public int BlueScore;
        public int RedScore;
        public float TimeRemaining;
        public MatchState State;
        public bool IsGoldenGoal;
        public float LeftGoalElapsed;
        public float RightGoalElapsed;
        public int ActiveBlueIndex;
        public int ActiveRedIndex;
        public LanSoundFlags SoundFlags;
        public string EmoteText = string.Empty;
        public List<LanDiscNetState> Discs = new List<LanDiscNetState>();
    }
}