using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

namespace NextGenSoftware.WebSocket.IntegrationTests
{
    /// <summary>A real WebSocket server on localhost that echoes every message and can cut its connections.</summary>
    public sealed class LocalWebSocketServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<(TcpClient Client, System.Net.WebSockets.WebSocket Socket)> _connections = new();
        private volatile bool _disposed;

        public string Url { get; }

        /// <summary>Never answer when the client asks to close.</summary>
        public bool IgnoreClose { get; set; }

        public LocalWebSocketServer()
        {
            _listener.Start();
            Url = $"ws://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
            _ = AcceptAsync();
        }

        /// <summary>
        /// Resets the TCP connections, as a crashed server or a dropped network does. This owns the sockets for that reason:
        /// aborting an HttpListener WebSocket does not always close the connection under it, so the client never heard of it.
        /// </summary>
        public void CutConnections()
        {
            lock (_connections)
            {
                foreach (var (client, _) in _connections)
                {
                    try
                    {
                        client.LingerState = new LingerOption(true, 0);
                        client.Close();
                    }
                    catch (ObjectDisposedException) { } // that connection had already ended: closing its WebSocket closes the TCP socket
                }
                _connections.Clear();
            }
        }

        private async Task AcceptAsync()
        {
            while (!_disposed)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(); }
                catch (Exception) when (_disposed) { return; }

                var stream = client.GetStream();
                await AnswerHandshakeAsync(stream);

                var socket = System.Net.WebSockets.WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true });
                lock (_connections) _connections.Add((client, socket));
                _ = EchoAsync(socket);
            }
        }

        internal static async Task AnswerHandshakeAsync(NetworkStream stream)
        {
            string key = await ReadHandshakeKeyAsync(stream);
            string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"));
        }

        private static async Task<string> ReadHandshakeKeyAsync(NetworkStream stream)
        {
            var request = new StringBuilder();
            var one = new byte[1];
            while (!request.ToString().EndsWith("\r\n\r\n"))
            {
                await stream.ReadExactlyAsync(one);
                request.Append((char)one[0]);
            }
            return request.ToString().Split("\r\n").Single(line => line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)).Split(':', 2)[1].Trim();
        }

        private async Task EchoAsync(System.Net.WebSockets.WebSocket socket)
        {
            var buffer = new byte[8192];
            try
            {
                while (socket.State == System.Net.WebSockets.WebSocketState.Open)
                {
                    var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        if (IgnoreClose) return;
                        // Answer the close handshake: the client's Close() waits for it.
                        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                        return;
                    }
                    await socket.SendAsync(new ArraySegment<byte>(buffer, 0, result.Count), result.MessageType, result.EndOfMessage, CancellationToken.None);
                }
            }
            catch (Exception e) when (e is System.Net.WebSockets.WebSocketException || e is IOException || e is ObjectDisposedException) { } // the connection was cut
        }

        public void Dispose()
        {
            _disposed = true;
            CutConnections();
            _listener.Stop();
        }
    }
}
