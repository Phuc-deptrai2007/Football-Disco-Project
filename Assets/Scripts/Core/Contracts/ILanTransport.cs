using System;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [LAN Transport Contract - DIP]
    /// Cô lập hoàn toàn lớp mạng (TCP/UDP Socket) khỏi tầng Core để:
    /// 1) Core giữ 0 phụ thuộc System.Net.Sockets & 0 phụ thuộc UnityEngine.
    /// 2) Unit Test có thể thay bằng LoopbackLanTransport in-memory 100% deterministic.
    /// </summary>
    public interface ILanTransport : IDisposable
    {
        bool IsConnected { get; }
        bool IsListening { get; }
        string LocalIpAddress { get; }
        string RemoteEndPoint { get; }
        int ActivePort { get; }

        void StartHost(int tcpPort, int discoveryPort);
        void StartDiscoveryListener(int discoveryPort);
        void ConnectClient(string hostIp, int tcpPort);

        void SendReliable(string message);
        void BroadcastDiscovery(string beaconMessage, int discoveryPort);

        bool TryDequeueMessage(out string message);
        bool TryDequeueDiscovery(out string senderIp, out string beaconMessage);
        bool TryDequeueError(out string errorMessage);

        void StopAll();
    }
}
