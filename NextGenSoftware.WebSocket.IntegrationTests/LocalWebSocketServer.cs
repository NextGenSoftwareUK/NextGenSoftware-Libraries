using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;

namespace NextGenSoftware.WebSocket.IntegrationTests
{
    /// <summary>A real WebSocket server on localhost that echoes every message and can cut its connections.</summary>
    public sealed class LocalWebSocketServer : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();
        private readonly List<System.Net.WebSockets.WebSocket> _sockets = new();

        public string Url { get; }

        /// <summary>Drop the connection when the client asks to close, instead of answering.</summary>
        public bool CutOnClose { get; set; }

        public LocalWebSocketServer()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            _listener.Prefixes.Add($"http://localhost:{port}/");
            _listener.Start();
            Url = $"ws://localhost:{port}/";
            _ = AcceptAsync();
        }

        public void CutConnections()
        {
            lock (_sockets)
            {
                foreach (var socket in _sockets) socket.Abort();
                _sockets.Clear();
            }
        }

        private async Task AcceptAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try { context = await _listener.GetContextAsync(); }
                catch (Exception) when (!_listener.IsListening) { return; }

                var socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
                lock (_sockets) _sockets.Add(socket);
                _ = EchoAsync(socket);
            }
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
                        if (CutOnClose) { socket.Abort(); return; }
                        // Answer the close handshake: the client's Close() waits for it.
                        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                        return;
                    }
                    await socket.SendAsync(new ArraySegment<byte>(buffer, 0, result.Count), result.MessageType, result.EndOfMessage, CancellationToken.None);
                }
            }
            catch (System.Net.WebSockets.WebSocketException) { } // the connection was cut
        }

        public void Dispose()
        {
            CutConnections();
            _listener.Close();
        }
    }
}
