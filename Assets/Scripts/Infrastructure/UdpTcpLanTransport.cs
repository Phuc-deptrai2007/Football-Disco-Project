using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using UnityEngine;

namespace DiscoFootball.Infrastructure
{
    /// <summary>
    /// [Infrastructure - Pure .NET Standard 2.1 TCP + UDP LAN Transport]
    /// Cài đặt ILanTransport bằng System.Net.Sockets chuẩn (0 external packages -> Clean-room build <= 3 phút):
    /// - TCP (NoDelay=true, newline-framed UTF-8) cho đồng bộ Lobby + Input/Snapshot 60Hz tin cậy, hỗ trợ cả LAN Wi-Fi và 127.0.0.1 trên 1 máy.
    /// - UDP Broadcast + Loopback Beacon cho tính năng quét phòng LAN tự động (Auto-Discovery).
    /// </summary>
    public sealed class UdpTcpLanTransport : ILanTransport
    {
        private readonly ConcurrentQueue<string> _incomingMessages = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<(string SenderIp, string Message)> _discoveryQueue = new ConcurrentQueue<(string, string)>();
        private readonly ConcurrentQueue<string> _errorQueue = new ConcurrentQueue<string>();
        private readonly object _peerLock = new object();
        private readonly object _writeLock = new object();

        private CancellationTokenSource _sessionCts;
        private CancellationTokenSource _discoveryCts;
        private TcpListener _listener;
        private TcpClient _peerClient;
        private StreamWriter _peerWriter;
        private UdpClient _discoverySender;
        private UdpClient _discoveryReceiver;
        private volatile bool _isConnected;
        private volatile bool _isListening;
        private volatile int _activePort;
        private string _remoteEndPoint = string.Empty;
        private string _cachedLocalIp;

        public bool IsConnected => _isConnected;
        public bool IsListening => _isListening;
        public int ActivePort => _activePort;
        public string RemoteEndPoint => _remoteEndPoint;

        public string LocalIpAddress
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_cachedLocalIp))
                    _cachedLocalIp = DetectLocalLanIpv4();
                return _cachedLocalIp;
            }
        }

        public void StartHost(int tcpPort, int discoveryPort)
        {
            StopAll();
            _cachedLocalIp = DetectLocalLanIpv4();
            _sessionCts = new CancellationTokenSource();
            CancellationToken ct = _sessionCts.Token;

            try
            {
                _listener = new TcpListener(IPAddress.Any, tcpPort);
                _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.Start(2);
                _isListening = true;
                _activePort = tcpPort;

                _discoverySender = new UdpClient(0);
                _discoverySender.EnableBroadcast = true;

                _ = Task.Run(() => HostAcceptLoopAsync(_listener, ct), ct);
            }
            catch (SocketException ex)
            {
                StopAll();
                throw new NetworkConnectionException($"{LocalIpAddress}:{tcpPort}", $"Không thể mở cổng TCP {tcpPort}: {ex.Message}", ex);
            }
            catch (ObjectDisposedException ex)
            {
                StopAll();
                throw new NetworkConnectionException($"{LocalIpAddress}:{tcpPort}", $"Socket Host bị đóng sớm: {ex.Message}", ex);
            }
        }

        public void StartDiscoveryListener(int discoveryPort)
        {
            StopDiscoveryListenerOnly();
            _discoveryCts = new CancellationTokenSource();
            CancellationToken ct = _discoveryCts.Token;

            try
            {
                var udp = new UdpClient();
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.ExclusiveAddressUse = false;
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, discoveryPort));
                _discoveryReceiver = udp;

                _ = Task.Run(() => DiscoveryReceiveLoopAsync(udp, ct), ct);
            }
            catch (SocketException ex)
            {
                _errorQueue.Enqueue($"Quét UDP LAN cổng {discoveryPort} bị chặn ({ex.Message}). Hãy nhập trực tiếp IP Host để kết nối.");
            }
        }

        public void ConnectClient(string hostIp, int tcpPort)
        {
            StopSessionOnly();
            _sessionCts = new CancellationTokenSource();
            CancellationToken ct = _sessionCts.Token;
            _activePort = tcpPort;
            _remoteEndPoint = $"{hostIp}:{tcpPort}";

            _ = Task.Run(() => ClientConnectAndReadAsync(hostIp, tcpPort, ct), ct);
        }

        public void SendReliable(string message)
        {
            if (string.IsNullOrEmpty(message) || !_isConnected) return;
            lock (_writeLock)
            {
                if (_peerWriter == null || !_isConnected) return;
                try
                {
                    _peerWriter.WriteLine(message);
                    _peerWriter.Flush();
                }
                catch (IOException ex)
                {
                    Debug.LogWarning($"[LAN] TCP send IO error: {ex.Message}");
                    MarkPeerDisconnected();
                }
                catch (SocketException ex)
                {
                    Debug.LogWarning($"[LAN] TCP send socket error: {ex.Message}");
                    MarkPeerDisconnected();
                }
                catch (ObjectDisposedException ex)
                {
                    Debug.LogWarning($"[LAN] TCP writer disposed: {ex.Message}");
                    MarkPeerDisconnected();
                }
            }
        }

        public void BroadcastDiscovery(string beaconMessage, int discoveryPort)
        {
            if (string.IsNullOrEmpty(beaconMessage) || _discoverySender == null) return;
            byte[] payload = Encoding.UTF8.GetBytes(beaconMessage);
            try
            {
                _discoverySender.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, discoveryPort));
                _discoverySender.Send(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, discoveryPort));
            }
            catch (SocketException ex)
            {
                Debug.LogWarning($"[LAN] UDP broadcast warning: {ex.Message}");
            }
            catch (ObjectDisposedException ex)
            {
                Debug.LogWarning($"[LAN] UDP sender disposed: {ex.Message}");
            }
        }

        public bool TryDequeueMessage(out string message) => _incomingMessages.TryDequeue(out message);

        public bool TryDequeueDiscovery(out string senderIp, out string beaconMessage)
        {
            if (_discoveryQueue.TryDequeue(out var item))
            {
                senderIp = item.SenderIp;
                beaconMessage = item.Message;
                return true;
            }
            senderIp = null;
            beaconMessage = null;
            return false;
        }

        public bool TryDequeueError(out string errorMessage) => _errorQueue.TryDequeue(out errorMessage);

        public void StopAll()
        {
            StopSessionOnly();
            StopDiscoveryListenerOnly();
            while (_incomingMessages.TryDequeue(out _)) { }
            while (_discoveryQueue.TryDequeue(out _)) { }
            while (_errorQueue.TryDequeue(out _)) { }
        }

        private void StopSessionOnly()
        {
            _isListening = false;
            _isConnected = false;

            if (_sessionCts != null)
            {
                try { _sessionCts.Cancel(); }
                catch (ObjectDisposedException ex) { Debug.LogWarning($"[LAN] Session CTS already disposed: {ex.Message}"); }
                _sessionCts.Dispose();
                _sessionCts = null;
            }

            if (_listener != null)
            {
                try { _listener.Stop(); }
                catch (SocketException ex) { Debug.LogWarning($"[LAN] Listener stop warning: {ex.Message}"); }
                _listener = null;
            }

            if (_discoverySender != null)
            {
                _discoverySender.Dispose();
                _discoverySender = null;
            }

            ClosePeerClient();
        }

        private void StopDiscoveryListenerOnly()
        {
            if (_discoveryCts != null)
            {
                try { _discoveryCts.Cancel(); }
                catch (ObjectDisposedException ex) { Debug.LogWarning($"[LAN] Discovery CTS already disposed: {ex.Message}"); }
                _discoveryCts.Dispose();
                _discoveryCts = null;
            }

            if (_discoveryReceiver != null)
            {
                _discoveryReceiver.Dispose();
                _discoveryReceiver = null;
            }
        }

        private async Task HostAcceptLoopAsync(TcpListener listener, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _isListening)
            {
                try
                {
                    TcpClient incoming = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    if (ct.IsCancellationRequested)
                    {
                        incoming.Dispose();
                        break;
                    }

                    // Nếu đã có Client đang kết nối thì từ chối Client thứ 2 gọn gàng
                    if (_isConnected)
                    {
                        using (var rejectWriter = new StreamWriter(incoming.GetStream(), new UTF8Encoding(false)))
                        {
                            rejectWriter.WriteLine("BYE|Room Full");
                            rejectWriter.Flush();
                        }
                        incoming.Dispose();
                        continue;
                    }

                    AttachPeerClient(incoming);
                    await ReadPeerLoopAsync(incoming, ct).ConfigureAwait(false);
                }
                catch (ObjectDisposedException ex)
                {
                    if (!ct.IsCancellationRequested)
                        _errorQueue.Enqueue($"Host listener closed: {ex.Message}");
                    break;
                }
                catch (SocketException ex)
                {
                    if (!ct.IsCancellationRequested)
                        _errorQueue.Enqueue($"Host accept socket error: {ex.Message}");
                    break;
                }
            }
        }

        private async Task ClientConnectAndReadAsync(string hostIp, int tcpPort, CancellationToken ct)
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                client.NoDelay = true;

                Task connectTask = client.ConnectAsync(hostIp, tcpPort);
                Task timeoutTask = Task.Delay(5000, ct);
                Task completed = await Task.WhenAny(connectTask, timeoutTask).ConfigureAwait(false);

                if (completed != connectTask)
                {
                    client.Dispose();
                    if (!ct.IsCancellationRequested)
                        _errorQueue.Enqueue($"Không thể kết nối tới {hostIp}:{tcpPort} (quá hạn 5 giây). Kiểm tra IP/Port & Windows Firewall.");
                    return;
                }

                await connectTask.ConfigureAwait(false);
                if (ct.IsCancellationRequested)
                {
                    client.Dispose();
                    return;
                }

                AttachPeerClient(client);
                await ReadPeerLoopAsync(client, ct).ConfigureAwait(false);
            }
            catch (SocketException ex)
            {
                client?.Dispose();
                if (!ct.IsCancellationRequested)
                    _errorQueue.Enqueue($"Kết nối LAN tới {hostIp}:{tcpPort} thất bại: {ex.Message}");
            }
            catch (IOException ex)
            {
                client?.Dispose();
                if (!ct.IsCancellationRequested)
                    _errorQueue.Enqueue($"Luồng dữ liệu LAN tới {hostIp}:{tcpPort} bị ngắt: {ex.Message}");
            }
            catch (OperationCanceledException ex)
            {
                client?.Dispose();
                Debug.Log($"[LAN] Connect cancelled: {ex.Message}");
            }
        }

        private void AttachPeerClient(TcpClient client)
        {
            client.NoDelay = true;
            lock (_peerLock)
            {
                ClosePeerClientNoLock();
                _peerClient = client;
                _remoteEndPoint = client.Client?.RemoteEndPoint?.ToString() ?? _remoteEndPoint;
                lock (_writeLock)
                {
                    _peerWriter = new StreamWriter(client.GetStream(), new UTF8Encoding(false)) { NewLine = "\n" };
                }
                _isConnected = true;
            }
        }

        private async Task ReadPeerLoopAsync(TcpClient client, CancellationToken ct)
        {
            try
            {
                using (var reader = new StreamReader(client.GetStream(), Encoding.UTF8, false, 4096, leaveOpen: true))
                {
                    while (!ct.IsCancellationRequested && _isConnected)
                    {
                        string line = await reader.ReadLineAsync().ConfigureAwait(false);
                        if (line == null) break;
                        if (line.Length > 0)
                            _incomingMessages.Enqueue(line);
                    }
                }
            }
            catch (IOException ex)
            {
                if (!ct.IsCancellationRequested)
                    Debug.LogWarning($"[LAN] Peer read IO closed: {ex.Message}");
            }
            catch (ObjectDisposedException ex)
            {
                if (!ct.IsCancellationRequested)
                    Debug.LogWarning($"[LAN] Peer stream disposed: {ex.Message}");
            }
            finally
            {
                MarkPeerDisconnected();
            }
        }

        private async Task DiscoveryReceiveLoopAsync(UdpClient udp, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    UdpReceiveResult result = await udp.ReceiveAsync().ConfigureAwait(false);
                    if (ct.IsCancellationRequested) break;
                    string msg = Encoding.UTF8.GetString(result.Buffer);
                    string senderIp = result.RemoteEndPoint?.Address?.ToString() ?? "127.0.0.1";
                    _discoveryQueue.Enqueue((senderIp, msg));
                }
                catch (ObjectDisposedException ex)
                {
                    if (!ct.IsCancellationRequested)
                        Debug.LogWarning($"[LAN] Discovery socket disposed: {ex.Message}");
                    break;
                }
                catch (SocketException ex)
                {
                    if (!ct.IsCancellationRequested)
                        Debug.LogWarning($"[LAN] Discovery receive error: {ex.Message}");
                    break;
                }
            }
        }

        private void MarkPeerDisconnected()
        {
            _isConnected = false;
            ClosePeerClient();
        }

        private void ClosePeerClient()
        {
            lock (_peerLock)
            {
                ClosePeerClientNoLock();
            }
        }

        private void ClosePeerClientNoLock()
        {
            lock (_writeLock)
            {
                if (_peerWriter != null)
                {
                    try { _peerWriter.Dispose(); }
                    catch (IOException ex) { Debug.LogWarning($"[LAN] Writer dispose IO warning: {ex.Message}"); }
                    _peerWriter = null;
                }
            }

            if (_peerClient != null)
            {
                try { _peerClient.Dispose(); }
                catch (SocketException ex) { Debug.LogWarning($"[LAN] TcpClient dispose warning: {ex.Message}"); }
                _peerClient = null;
            }
        }

        private static string DetectLocalLanIpv4()
        {
            try
            {
                string fallbackPrivate = null;
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface ni = interfaces[i];
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        IPAddress ip = props.UnicastAddresses[j].Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip))
                            continue;

                        string ipStr = ip.ToString();
                        if (ipStr.StartsWith("169.254.")) continue; // Link-local APIPA
                        if (ipStr.StartsWith("192.168.") || ipStr.StartsWith("10."))
                            return ipStr;
                        if (fallbackPrivate == null)
                            fallbackPrivate = ipStr;
                    }
                }
                if (!string.IsNullOrEmpty(fallbackPrivate)) return fallbackPrivate;
            }
            catch (NetworkInformationException ex)
            {
                Debug.LogWarning($"[LAN] Could not query NICs: {ex.Message}");
            }
            return "127.0.0.1";
        }

        public void Dispose()
        {
            StopAll();
        }
    }
}
