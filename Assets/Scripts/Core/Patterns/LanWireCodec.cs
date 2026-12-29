using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [Core Protocol Codec] Tuần tự hóa / Giải tuần tự gói tin mạng LAN theo định dạng nhẹ, không phụ thuộc Culture,
    /// kèm lớp khiên kiểm tra NaN/Infinity và ném NetworkConnectionException khi gói tin bị hỏng.
    /// </summary>
    public static class LanWireCodec
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string SanitizeToken(string value, string fallback = "")
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            string cleaned = value.Replace("|", " ").Replace("\r", "").Replace("\n", "").Trim();
            return cleaned.Length > 42 ? cleaned.Substring(0, 42) : cleaned;
        }

        public static string EncodeDiscoveryBeacon(int tcpPort, LanLobbyConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return string.Format(
                Inv,
                "DISC|{0}|{1}|{2}|{3}|{4}|{5}",
                tcpPort,
                SanitizeToken(cfg.RoomName, "Disco Room"),
                SanitizeToken(cfg.HostNationId, "Brazil"),
                SanitizeToken(cfg.ArenaId, "Random"),
                Math.Clamp(cfg.TeamSize, 1, 4),
                Math.Clamp(cfg.MatchMinutes, 1, 15));
        }

        public static bool TryDecodeDiscoveryBeacon(string raw, string senderIp, out LanDiscoveredRoom room)
        {
            room = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string[] parts = raw.Split('|');
            if (parts.Length < 7 || parts[0] != "DISC") return false;

            if (!int.TryParse(parts[1], NumberStyles.Integer, Inv, out int tcpPort) || tcpPort < 1024 || tcpPort > 65535)
                return false;
            if (!int.TryParse(parts[5], NumberStyles.Integer, Inv, out int teamSize))
                return false;
            if (!int.TryParse(parts[6], NumberStyles.Integer, Inv, out int matchMinutes))
                return false;

            room = new LanDiscoveredRoom
            {
                HostIp = string.IsNullOrWhiteSpace(senderIp) ? "127.0.0.1" : senderIp.Trim(),
                TcpPort = tcpPort,
                RoomName = SanitizeToken(parts[2], "Disco Room"),
                HostNationId = SanitizeToken(parts[3], "Brazil"),
                ArenaId = SanitizeToken(parts[4], "Random"),
                TeamSize = Math.Clamp(teamSize, 1, 4),
                MatchMinutes = Math.Clamp(matchMinutes, 1, 15),
                SecondsSinceLastSeen = 0f
            };
            return true;
        }

        public static string EncodeLobby(LanLobbyConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return string.Format(
                Inv,
                "LOBBY|{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}|{10}",
                SanitizeToken(cfg.RoomName, "Disco Room"),
                SanitizeToken(cfg.HostNationId, "Brazil"),
                SanitizeToken(cfg.ClientNationId, "France"),
                SanitizeToken(cfg.ArenaId, "Random"),
                Math.Clamp(cfg.TeamSize, 1, 4),
                Math.Clamp(cfg.MatchMinutes, 1, 15),
                SanitizeToken(cfg.HostSkillId, "Screamer"),
                SanitizeToken(cfg.ClientSkillId, "Screamer"),
                cfg.EnableGoldenGoal ? 1 : 0,
                cfg.ClientConnected ? 1 : 0,
                cfg.ClientReady ? 1 : 0);
        }

        public static LanLobbyConfig DecodeLobby(string[] parts)
        {
            if (parts == null || parts.Length < 12 || parts[0] != "LOBBY")
                throw new NetworkConnectionException("LAN", "Invalid LOBBY packet structure.");

            return new LanLobbyConfig
            {
                RoomName = SanitizeToken(parts[1], "Disco Room"),
                HostNationId = SanitizeToken(parts[2], "Brazil"),
                ClientNationId = SanitizeToken(parts[3], "France"),
                ArenaId = SanitizeToken(parts[4], "Random"),
                TeamSize = Math.Clamp(ParseInt(parts[5], "TeamSize"), 1, 4),
                MatchMinutes = Math.Clamp(ParseInt(parts[6], "MatchMinutes"), 1, 15),
                HostSkillId = SanitizeToken(parts[7], "Screamer"),
                ClientSkillId = SanitizeToken(parts[8], "Screamer"),
                EnableGoldenGoal = ParseInt(parts[9], "EnableGoldenGoal") != 0,
                ClientConnected = ParseInt(parts[10], "ClientConnected") != 0,
                ClientReady = ParseInt(parts[11], "ClientReady") != 0
            };
        }

        public static string EncodeClientHello(string clientNationId, string clientSkillId, bool ready)
        {
            return string.Format(
                Inv,
                "HELLO|{0}|{1}|{2}",
                SanitizeToken(clientNationId, "France"),
                SanitizeToken(clientSkillId, "Screamer"),
                ready ? 1 : 0);
        }

        public static void DecodeClientHello(string[] parts, out string nationId, out string skillId, out bool ready)
        {
            if (parts == null || parts.Length < 4 || parts[0] != "HELLO")
                throw new NetworkConnectionException("LAN", "Invalid HELLO packet structure.");

            nationId = SanitizeToken(parts[1], "France");
            skillId = SanitizeToken(parts[2], "Screamer");
            ready = ParseInt(parts[3], "Ready") != 0;
        }

        public static string EncodeMatchStart(LanLobbyConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return string.Format(
                Inv,
                "START|{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}",
                SanitizeToken(cfg.ResolvedArenaId, "Classic"),
                cfg.MatchSeed,
                SanitizeToken(cfg.HostNationId, "Brazil"),
                SanitizeToken(cfg.ClientNationId, "France"),
                Math.Clamp(cfg.TeamSize, 1, 4),
                Math.Clamp(cfg.MatchMinutes, 1, 15),
                SanitizeToken(cfg.HostSkillId, "Screamer"),
                SanitizeToken(cfg.ClientSkillId, "Screamer"),
                cfg.EnableGoldenGoal ? 1 : 0);
        }

        public static LanLobbyConfig DecodeMatchStart(string[] parts)
        {
            if (parts == null || parts.Length < 10 || parts[0] != "START")
                throw new NetworkConnectionException("LAN", "Invalid START packet structure.");

            if (!ulong.TryParse(parts[2], NumberStyles.Integer, Inv, out ulong seed))
                throw new NetworkConnectionException("LAN", "Invalid START seed.");

            return new LanLobbyConfig
            {
                ResolvedArenaId = SanitizeToken(parts[1], "Classic"),
                ArenaId = SanitizeToken(parts[1], "Classic"),
                MatchSeed = seed,
                HostNationId = SanitizeToken(parts[3], "Brazil"),
                ClientNationId = SanitizeToken(parts[4], "France"),
                TeamSize = Math.Clamp(ParseInt(parts[5], "TeamSize"), 1, 4),
                MatchMinutes = Math.Clamp(ParseInt(parts[6], "MatchMinutes"), 1, 15),
                HostSkillId = SanitizeToken(parts[7], "Screamer"),
                ClientSkillId = SanitizeToken(parts[8], "Screamer"),
                EnableGoldenGoal = ParseInt(parts[9], "EnableGoldenGoal") != 0,
                ClientConnected = true,
                ClientReady = true
            };
        }

        public static string EncodeClientInput(LanClientInputPacket inp)
        {
            ValidateFinite(inp.MoveX, "MoveX");
            ValidateFinite(inp.MoveY, "MoveY");
            ValidateFinite(inp.KickChargeRatio, "KickChargeRatio");

            int flags = 0;
            if (inp.KickPressed) flags |= 1;
            if (inp.PassPressed) flags |= 2;
            if (inp.SkillPressed) flags |= 4;
            if (inp.SwitchDiscPressed) flags |= 8;
            if (inp.EmotePressed) flags |= 16;

            return string.Format(
                Inv,
                "INP|{0}|{1:F3}|{2:F3}|{3}|{4:F2}|{5}",
                inp.Sequence,
                Math.Clamp(inp.MoveX, -1f, 1f),
                Math.Clamp(inp.MoveY, -1f, 1f),
                flags,
                Math.Clamp(inp.KickChargeRatio, 0f, 1f),
                Math.Clamp(inp.EmoteIndex, 0, 16));
        }

        public static LanClientInputPacket DecodeClientInput(string[] parts)
        {
            if (parts == null || parts.Length < 7 || parts[0] != "INP")
                throw new NetworkConnectionException("LAN", "Invalid INP packet structure.");

            int flags = ParseInt(parts[4], "InputFlags");
            return new LanClientInputPacket
            {
                Sequence = ParseInt(parts[1], "Sequence"),
                MoveX = Math.Clamp(ParseFiniteFloat(parts[2], "MoveX"), -1f, 1f),
                MoveY = Math.Clamp(ParseFiniteFloat(parts[3], "MoveY"), -1f, 1f),
                KickPressed = (flags & 1) != 0,
                PassPressed = (flags & 2) != 0,
                SkillPressed = (flags & 4) != 0,
                SwitchDiscPressed = (flags & 8) != 0,
                EmotePressed = (flags & 16) != 0,
                KickChargeRatio = Math.Clamp(ParseFiniteFloat(parts[5], "KickChargeRatio"), 0f, 1f),
                EmoteIndex = Math.Clamp(ParseInt(parts[6], "EmoteIndex"), 0, 16)
            };
        }

        public static string EncodeSnapshot(LanMatchSnapshotPacket snap)
        {
            if (snap == null) throw new ArgumentNullException(nameof(snap));
            ValidateFinite(snap.BallPosX, "BallPosX");
            ValidateFinite(snap.BallPosY, "BallPosY");
            ValidateFinite(snap.BallVelX, "BallVelX");
            ValidateFinite(snap.BallVelY, "BallVelY");
            ValidateFinite(snap.BallSpin, "BallSpin");
            ValidateFinite(snap.TimeRemaining, "TimeRemaining");

            int discCount = snap.Discs != null ? snap.Discs.Count : 0;
            var sb = new StringBuilder(256 + discCount * 48);
            sb.Append("SNAP|")
              .Append(snap.Tick.ToString(Inv)).Append('|')
              .Append(snap.BallPosX.ToString("F3", Inv)).Append('|')
              .Append(snap.BallPosY.ToString("F3", Inv)).Append('|')
              .Append(snap.BallVelX.ToString("F3", Inv)).Append('|')
              .Append(snap.BallVelY.ToString("F3", Inv)).Append('|')
              .Append(snap.BallSpin.ToString("F3", Inv)).Append('|')
              .Append(snap.BlueScore.ToString(Inv)).Append('|')
              .Append(snap.RedScore.ToString(Inv)).Append('|')
              .Append(snap.TimeRemaining.ToString("F2", Inv)).Append('|')
              .Append(((int)snap.State).ToString(Inv)).Append('|')
              .Append(snap.IsGoldenGoal ? '1' : '0').Append('|')
              .Append(snap.LeftGoalElapsed.ToString("F3", Inv)).Append('|')
              .Append(snap.RightGoalElapsed.ToString("F3", Inv)).Append('|')
              .Append(snap.ActiveBlueIndex.ToString(Inv)).Append('|')
              .Append(snap.ActiveRedIndex.ToString(Inv)).Append('|')
              .Append(((int)snap.SoundFlags).ToString(Inv)).Append('|')
              .Append(SanitizeToken(snap.EmoteText, "")).Append('|')
              .Append(discCount.ToString(Inv));

            for (int i = 0; i < discCount; i++)
            {
                LanDiscNetState d = snap.Discs[i];
                ValidateFinite(d.PosX, "Disc.PosX");
                ValidateFinite(d.PosY, "Disc.PosY");
                ValidateFinite(d.VelX, "Disc.VelX");
                ValidateFinite(d.VelY, "Disc.VelY");
                sb.Append('|')
                  .Append(d.PosX.ToString("F3", Inv)).Append('|')
                  .Append(d.PosY.ToString("F3", Inv)).Append('|')
                  .Append(d.VelX.ToString("F3", Inv)).Append('|')
                  .Append(d.VelY.ToString("F3", Inv)).Append('|')
                  .Append(d.Stamina.ToString("F1", Inv)).Append('|')
                  .Append(d.Cooldown.ToString("F2", Inv)).Append('|')
                  .Append(d.DynamicRole.ToString(Inv));
            }

            return sb.ToString();
        }

        public static LanMatchSnapshotPacket DecodeSnapshot(string[] parts)
        {
            if (parts == null || parts.Length < 19 || parts[0] != "SNAP")
                throw new NetworkConnectionException("LAN", "Invalid SNAP header.");

            int discCount = ParseInt(parts[18], "DiscCount");
            if (discCount < 0 || discCount > 32)
                throw new NetworkConnectionException("LAN", $"Invalid SNAP disc count: {discCount}");

            int expectedLen = 19 + discCount * 7;
            if (parts.Length < expectedLen)
                throw new NetworkConnectionException("LAN", $"Truncated SNAP payload ({parts.Length} < {expectedLen}).");

            var snap = new LanMatchSnapshotPacket
            {
                Tick = ParseInt(parts[1], "Tick"),
                BallPosX = ParseFiniteFloat(parts[2], "BallPosX"),
                BallPosY = ParseFiniteFloat(parts[3], "BallPosY"),
                BallVelX = ParseFiniteFloat(parts[4], "BallVelX"),
                BallVelY = ParseFiniteFloat(parts[5], "BallVelY"),
                BallSpin = ParseFiniteFloat(parts[6], "BallSpin"),
                BlueScore = Math.Max(0, ParseInt(parts[7], "BlueScore")),
                RedScore = Math.Max(0, ParseInt(parts[8], "RedScore")),
                TimeRemaining = Math.Max(0f, ParseFiniteFloat(parts[9], "TimeRemaining")),
                State = (MatchState)Math.Clamp(ParseInt(parts[10], "MatchState"), 0, 3),
                IsGoldenGoal = ParseInt(parts[11], "IsGoldenGoal") != 0,
                LeftGoalElapsed = Math.Max(0f, ParseFiniteFloat(parts[12], "LeftGoalElapsed")),
                RightGoalElapsed = Math.Max(0f, ParseFiniteFloat(parts[13], "RightGoalElapsed")),
                ActiveBlueIndex = ParseInt(parts[14], "ActiveBlueIndex"),
                ActiveRedIndex = ParseInt(parts[15], "ActiveRedIndex"),
                SoundFlags = (LanSoundFlags)ParseInt(parts[16], "SoundFlags"),
                EmoteText = SanitizeToken(parts[17], ""),
                Discs = new List<LanDiscNetState>(discCount)
            };

            int idx = 19;
            for (int i = 0; i < discCount; i++)
            {
                snap.Discs.Add(new LanDiscNetState
                {
                    PosX = ParseFiniteFloat(parts[idx++], "Disc.PosX"),
                    PosY = ParseFiniteFloat(parts[idx++], "Disc.PosY"),
                    VelX = ParseFiniteFloat(parts[idx++], "Disc.VelX"),
                    VelY = ParseFiniteFloat(parts[idx++], "Disc.VelY"),
                    Stamina = ParseFiniteFloat(parts[idx++], "Disc.Stamina"),
                    Cooldown = ParseFiniteFloat(parts[idx++], "Disc.Cooldown"),
                    DynamicRole = ParseInt(parts[idx++], "Disc.DynamicRole")
                });
            }

            return snap;
        }

        public static string EncodePing(long utcMs) => $"PING|{utcMs.ToString(Inv)}";
        public static string EncodePong(long utcMs) => $"PONG|{utcMs.ToString(Inv)}";
        public static string EncodeBye(string reason) => $"BYE|{SanitizeToken(reason, "Disconnected")}";

        private static int ParseInt(string token, string fieldName)
        {
            if (!int.TryParse(token, NumberStyles.Integer, Inv, out int val))
                throw new NetworkConnectionException("LAN", $"Malformed integer field '{fieldName}': '{token}'.");
            return val;
        }

        private static float ParseFiniteFloat(string token, string fieldName)
        {
            if (!float.TryParse(token, NumberStyles.Float, Inv, out float val) || float.IsNaN(val) || float.IsInfinity(val))
                throw new NetworkConnectionException("LAN", $"Non-finite or invalid float field '{fieldName}': '{token}'.");
            return val;
        }

        private static void ValidateFinite(float v, string fieldName)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                throw new NetworkConnectionException("LAN", $"Refusing to serialize NaN/Infinity field '{fieldName}'.");
        }
    }
}
