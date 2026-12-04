using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LivingPartner.Shared;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BlackGate
{
    // Yonder's relay roles, /ws, hello/pair/welcome and LAN advertisement, hosted by the
    // PC game itself. Binary data after welcome is a complete Kiroween pose or snapshot.
    public sealed class YonderSession : IDisposable
    {
        const string Product = "KIROWEEN/1";
        const int MaxFrame = 128 * 1024;
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly object sync = new object();
        readonly int port, beacon;
        readonly bool allowCable;
        readonly string hostTicket, preferred;
        readonly HashSet<string> discovered = new HashSet<string>();
        readonly SemaphoreSlim newFrame = new SemaphoreSlim(0, 1);
        TcpListener listener;
        UdpClient discovery;
        WebSocket active;
        byte[] incoming, outgoing;
        string peer, pendingCode, savedToken, issuedToken, savedAddress, label;
        bool waiting;
        long failuresSince, codeUntil;
        int failures, generation;
        public int Generation { get { lock (sync) return generation; } }
        string code;
        public int Port { get; }
        public bool Connected { get { lock (sync) return active != null; } }
        public bool NeedsPairing { get { lock (sync) return waiting; } }
        public string Status { get { lock (sync) return label; } }
        public string Address { get { lock (sync) return peer; } }
        public string PairCode { get { lock (sync) { RefreshCode(); return code; } } }

        static long Now => DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond;
        public static string NewTicket()
        {
            var raw = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(raw);
            return Convert.ToBase64String(raw);
        }
        void RefreshCode()
        {
            if (Now < codeUntil) return;
            var bytes = new byte[4];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            code = (BitConverter.ToUInt32(bytes, 0) % 1000000).ToString("D6");
            codeUntil = Now + 300;
        }

        public YonderSession(bool headset, string token, string address, int port = Proto.DefaultPort,
            int beaconPort = Proto.BeaconPort, bool allowCable = true, string bindAddress = null)
        {
            this.port = port; beacon = beaconPort; this.allowCable = allowCable;
            preferred = address ?? ""; savedToken = headset ? token ?? "" : "";
            hostTicket = headset ? "" : token;
            label = headset ? "Finding the PC over USB or Wi-Fi" : "Waiting for a headset";
            if (headset)
            {
                Port = port;
                if (beacon != 0)
                {
                    try
                    {
                        discovery = new UdpClient(AddressFamily.InterNetwork);
                        discovery.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        discovery.Client.Bind(new IPEndPoint(IPAddress.Any, beacon));
                        Task.Run(ListenForPc);
                    }
                    catch (SocketException) { discovery?.Close(); discovery = null; }
                }
                Task.Run(Connect);
            }
            else
            {
                if (string.IsNullOrEmpty(hostTicket)) throw new ArgumentException("A persistent host pairing ticket is required.");
                listener = new TcpListener(bindAddress == null ? IPAddress.Any : IPAddress.Parse(bindAddress), port);
                listener.Start(8); Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                Task.Run(Accept);
                if (beacon != 0) Task.Run(Advertise);
            }
        }

        public void SubmitPairCode(string value)
        {
            if (value == null || value.Length != 6) return;
            foreach (char c in value) if (c < '0' || c > '9') return;
            lock (sync) { if (waiting) { pendingCode = value; label = "Checking code"; } }
        }
        public bool TakeIdentity(out string token, out string address)
        {
            lock (sync)
            {
                token = issuedToken; address = savedAddress;
                issuedToken = savedAddress = null;
                return token != null || address != null;
            }
        }
        public byte[] TakeFrame() { lock (sync) { var bytes = incoming; incoming = null; return bytes; } }
        public void Send(byte[] bytes)
        {
            if (bytes == null || bytes.Length > MaxFrame) return;
            lock (sync)
            {
                if (active == null) return;
                outgoing = bytes;
                if (newFrame.CurrentCount == 0) newFrame.Release();
            }
        }

        async Task Advertise()
        {
            // The original signature and port are retained; the product suffix prevents
            // an unrelated Yonder install on the same subnet from claiming this session.
            var msg = Utf8.GetBytes(Proto.BeaconMagic + " " + Port + " " + Environment.MachineName + " " + Product);
            using (var udp = new UdpClient(AddressFamily.InterNetwork))
            {
                udp.EnableBroadcast = true;
                while (!stop.IsCancellationRequested)
                {
                    var targets = new HashSet<IPAddress> { IPAddress.Broadcast };
                    try
                    {
                        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                        {
                            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                            foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                            {
                                if (addr.Address.AddressFamily != AddressFamily.InterNetwork || addr.IPv4Mask == null) continue;
                                byte[] ip = addr.Address.GetAddressBytes(), mask = addr.IPv4Mask.GetAddressBytes();
                                for (int i = 0; i < 4; i++) ip[i] = (byte)(ip[i] | ~mask[i]);
                                targets.Add(new IPAddress(ip));
                            }
                        }
                    }
                    catch (Exception) { /* limited broadcast still works */ }
                    foreach (var target in targets) try { udp.Send(msg, msg.Length, new IPEndPoint(target, beacon)); } catch (SocketException) { }
                    await Delay(1200, stop.Token).ConfigureAwait(false);
                }
            }
        }
        async Task ListenForPc()
        {
            var udp = discovery;
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var b = await udp.ReceiveAsync().ConfigureAwait(false);
                    if (b.Buffer.Length > 256) continue;
                    var words = Encoding.ASCII.GetString(b.Buffer).Split(' ');
                    if (words.Length != 4 || words[0] != Proto.BeaconMagic || words[3] != Product ||
                        !int.TryParse(words[1], out int p) || p != port) continue;
                    lock (sync) { if (discovered.Count < 16) discovered.Add(b.RemoteEndPoint.Address.ToString()); }
                }
            }
            catch (Exception) when (stop.IsCancellationRequested) { }
            catch (SocketException) { }
        }
        async Task Connect()
        {
            int index = 0;
            while (!stop.IsCancellationRequested)
            {
                string addr;
                lock (sync)
                {
                    var routes = new List<string> { "127.0.0.1" };
                    foreach (string entry in discovered) if (!routes.Contains(entry)) routes.Add(entry);
                    if (IPAddress.TryParse(preferred, out var preferredIp) && !routes.Contains(preferredIp.ToString())) routes.Add(preferredIp.ToString());
                    addr = routes[index++ % routes.Count];
                }
                using (var socket = new ClientWebSocket())
                using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    try
                    {
                        handshake.CancelAfter(1800);
                        socket.Options.Proxy = null;
                        await socket.ConnectAsync(new UriBuilder("ws", addr, port, "/ws").Uri, handshake.Token).ConfigureAwait(false);
                        await LoginClient(socket, addr).ConfigureAwait(false);
                    }
                    catch (Exception) when (!stop.IsCancellationRequested) { }
                    catch (OperationCanceledException) { }
                    finally
                    {
                        socket.Abort();
                        lock (sync) { waiting = false; pendingCode = null; if (active == null) label = "Finding the PC over USB or Wi-Fi"; }
                    }
                }
                await Delay(400, stop.Token).ConfigureAwait(false);
            }
        }
        async Task LoginClient(ClientWebSocket socket, string addr)
        {
            using (var auth = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                auth.CancelAfter(TimeSpan.FromSeconds(120));
                await Hello(socket, auth.Token).ConfigureAwait(false);
                while (!auth.IsCancellationRequested)
                {
                    JObject msg = await ReadControl(socket, auth.Token).ConfigureAwait(false);
                    string type = (string)msg["type"]; var body = (JObject)msg["body"];
                    if (type == "welcome")
                    {
                        if ((string)body["app"] != Product) return;
                        break;
                    }
                    if (type == "pair.result" && (bool?)body["ok"] == true)
                    {
                        string ticket = (string)body["token"];
                        if (string.IsNullOrEmpty(ticket) || ticket.Length > 160) return;
                        lock (sync) { savedToken = issuedToken = ticket; waiting = false; }
                        await Hello(socket, auth.Token).ConfigureAwait(false);
                        continue;
                    }
                    if (type != "reject" && type != "pair.result") return;
                    if ((string)body["app"] != Product) return;
                    lock (sync) { waiting = true; label = type == "reject" ? "Enter the six digits shown on your PC" : "Code did not match. Try again."; }
                    string attempt = null;
                    while (attempt == null)
                    {
                        await Task.Delay(80, auth.Token).ConfigureAwait(false);
                        lock (sync) { attempt = pendingCode; pendingCode = null; }
                    }
                    await Control(socket, "pair.request", new JObject { ["code"] = attempt, ["app"] = Product }, auth.Token).ConfigureAwait(false);
                }
                auth.Token.ThrowIfCancellationRequested();
            }
            lock (sync) { waiting = false; if (!IPAddress.IsLoopback(IPAddress.Parse(addr))) savedAddress = addr; }
            await StreamGame(socket, addr).ConfigureAwait(false);
        }
        Task Hello(WebSocket socket, CancellationToken token) => Control(socket, "hello", new JObject {
            ["protocol"] = Proto.Version, ["role"] = "quest", ["app"] = Product, ["token"] = savedToken }, token);

        async Task Accept()
        {
            var slots = new SemaphoreSlim(4, 4);
            while (!stop.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                catch (Exception) when (stop.IsCancellationRequested) { break; }
                if (!slots.Wait(0)) { client.Close(); continue; }
                _ = Serve(client, slots);
            }
        }
        async Task Serve(TcpClient client, SemaphoreSlim slots)
        {
            try
            {
                using (client)
                using (var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                using (cancel.Token.Register(client.Close))
                {
                    cancel.CancelAfter(3000);
                    client.NoDelay = true;
                    var ip = ((IPEndPoint)client.Client.RemoteEndPoint).Address;
                    var stream = client.GetStream();
                    await Upgrade(stream, cancel.Token).ConfigureAwait(false);
                    using (var socket = WebSocket.CreateFromStream(stream, true, null, TimeSpan.FromSeconds(8)))
                    {
                        cancel.CancelAfter(TimeSpan.FromSeconds(125));
                        while (!cancel.IsCancellationRequested)
                        {
                            var msg = await ReadControl(socket, cancel.Token).ConfigureAwait(false);
                            var body = (JObject)msg["body"];
                            if ((string)body["app"] != Product) return;
                            string type = (string)msg["type"];
                            if (type == "hello")
                            {
                                if ((string)body["role"] != "quest" || (int?)body["protocol"] != Proto.Version) return;
                                bool authorized = (allowCable && IPAddress.IsLoopback(ip)) || (string)body["token"] == hostTicket;
                                if (!authorized)
                                {
                                    await Control(socket, "reject", new JObject { ["reason"] = "pairing-required", ["app"] = Product }, cancel.Token).ConfigureAwait(false);
                                    continue;
                                }
                                // Claim before welcome so a second client never receives gameplay.
                                lock (sync) { if (active != null) return; active = socket; }
                                try
                                {
                                    await Control(socket, "welcome", new JObject { ["app"] = Product }, cancel.Token).ConfigureAwait(false);
                                    cancel.CancelAfter(Timeout.Infinite);
                                    await StreamGame(socket, ip.ToString()).ConfigureAwait(false);
                                }
                                finally { Release(socket); }
                                return;
                            }
                            if (type != "pair.request") return;
                            bool ok;
                            lock (sync)
                            {
                                RefreshCode();
                                if (Now - failuresSince >= 60) { failuresSince = Now; failures = 0; }
                                ok = failures < 8 && (string)body["code"] == code;
                                if (ok) codeUntil = 0; else failures++;
                            }
                            var answer = new JObject { ["ok"] = ok, ["app"] = Product };
                            if (ok) answer["token"] = hostTicket;
                            await Control(socket, "pair.result", answer, cancel.Token).ConfigureAwait(false);
                        }
                    }
                }
            }
            catch (Exception) { /* a failed handshake or a disconnected headset only ends its own stream */ }
            finally { slots.Release(); }
        }

        // Use TcpListener and a managed WebSocket so Windows users don't need an
        // HTTP.sys URL reservation or admin rights to host the game.
        static async Task Upgrade(NetworkStream stream, CancellationToken ct)
        {
            var buf = new byte[2048]; int n = 0;
            while (n < buf.Length)
            {
                if (await stream.ReadAsync(buf, n, 1, ct).ConfigureAwait(false) == 0) throw new EndOfStreamException();
                n++;
                if (n >= 4 && buf[n - 4] == 13 && buf[n - 3] == 10 && buf[n - 2] == 13 && buf[n - 1] == 10) break;
            }
            string[] lines = Encoding.ASCII.GetString(buf, 0, n).Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (n >= buf.Length || lines[0] != "GET /ws HTTP/1.1") throw new InvalidDataException();
            var headers = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines)
            {
                int at = line.IndexOf(':'); if (at > 0) headers[line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim();
            }
            if (!headers.TryGetValue("Sec-WebSocket-Key", out string key) || Convert.FromBase64String(key).Length != 16 ||
                !headers.TryGetValue("Sec-WebSocket-Version", out string ver) || ver != "13" ||
                !headers.TryGetValue("Upgrade", out string up) || !string.Equals(up, "websocket", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            string accept;
            using (var sha = SHA1.Create()) accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            var response = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            await stream.WriteAsync(response, 0, response.Length, ct).ConfigureAwait(false);
        }
        static Task Control(WebSocket socket, string type, JObject body, CancellationToken ct)
        {
            string json = new JObject { ["v"] = Proto.Version, ["type"] = type, ["body"] = body }.ToString(Formatting.None);
            return socket.SendAsync(new ArraySegment<byte>(Utf8.GetBytes(json)), WebSocketMessageType.Text, true, ct);
        }
        static async Task<byte[]> Read(WebSocket socket, WebSocketMessageType kind, int max, CancellationToken ct)
        {
            var buf = new byte[4096];
            using (var data = new MemoryStream())
            {
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buf), ct).ConfigureAwait(false);
                    if (result.MessageType != kind || data.Length + result.Count > max) throw new InvalidDataException();
                    data.Write(buf, 0, result.Count);
                } while (!result.EndOfMessage);
                return data.ToArray();
            }
        }
        static async Task<JObject> ReadControl(WebSocket socket, CancellationToken ct)
        {
            var obj = JObject.Parse(Utf8.GetString(await Read(socket, WebSocketMessageType.Text, 4096, ct).ConfigureAwait(false)));
            if ((int?)obj["v"] != Proto.Version || !(obj["body"] is JObject)) throw new InvalidDataException();
            return obj;
        }
        async Task StreamGame(WebSocket socket, string remote)
        {
            lock (sync)
            {
                active = socket; peer = remote; generation++;
                label = IPAddress.IsLoopback(IPAddress.Parse(remote)) ? "USB / local link" : "Paired Wi-Fi";
                incoming = outgoing = null;
            }
            using (var done = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            using (done.Token.Register(socket.Abort))
            {
                var rx = ReceiveGame(socket, done.Token);
                var tx = WriteGame(socket, done.Token);
                try { await Task.WhenAny(rx, tx).ConfigureAwait(false); }
                finally
                {
                    done.Cancel();
                    try { await Task.WhenAll(rx, tx).ConfigureAwait(false); } catch (Exception) { }
                    Release(socket);
                }
            }
        }
        async Task ReceiveGame(WebSocket socket, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                using (var read = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    read.CancelAfter(6500);
                    var frame = await Read(socket, WebSocketMessageType.Binary, MaxFrame, read.Token).ConfigureAwait(false);
                    lock (sync) if (active == socket) incoming = frame;
                }
            }
        }
        async Task WriteGame(WebSocket socket, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await newFrame.WaitAsync(ct).ConfigureAwait(false);
                byte[] frame;
                lock (sync) { if (active != socket) return; frame = outgoing; outgoing = null; }
                if (frame != null) await socket.SendAsync(new ArraySegment<byte>(frame), WebSocketMessageType.Binary, true, ct).ConfigureAwait(false);
            }
        }
        void Release(WebSocket socket)
        {
            lock (sync)
            {
                if (active != socket) return;
                active = null; peer = null; incoming = outgoing = null;
                label = "Waiting for a headset";
            }
        }
        static async Task Delay(int ms, CancellationToken ct)
        {
            try { await Task.Delay(ms, ct).ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        public void Dispose()
        {
            stop.Cancel(); listener?.Stop(); discovery?.Close();
            lock (sync) active?.Abort();
        }
    }
}
