using System.Net;
using System.Net.Sockets;
using Xunit;

namespace NextGenSoftware.WebSocket.IntegrationTests
{
    /// <summary>The settings in WebSocketConfig change what the connection really does.</summary>
    public class ConfigTests
    {
        private static WebSocket Create() => new(logToConsole: false, logToFile: false);

        private static async Task WaitFor(Func<bool> done)
        {
            var until = DateTime.UtcNow.AddSeconds(30);
            while (!done())
            {
                Assert.True(DateTime.UtcNow < until, "timed out");
                await Task.Delay(10);
            }
        }

        [Fact]
        public async Task Connecting_gives_up_after_the_timeout()
        {
            var silent = new TcpListener(IPAddress.Loopback, 0); // takes the connection, never answers the handshake
            silent.Start();
            try
            {
                using var socket = Create();
                socket.Config.ConnectTimeoutSeconds = 1;
                string reason = null;
                socket.OnError += (_, e) => reason = e.Reason;

                await Record.ExceptionAsync(() => socket.ConnectAsync(new Uri($"ws://127.0.0.1:{((IPEndPoint)silent.LocalEndpoint).Port}/")).WaitAsync(TimeSpan.FromSeconds(20)));

                await WaitFor(() => reason != null);
                Assert.Contains("after 1 seconds", reason);
            }
            finally { silent.Stop(); }
        }

        [Fact]
        public async Task An_idle_connection_is_kept_alive()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using var socket = Create();
                socket.Config.KeepAliveSeconds = 1;
                var connecting = socket.ConnectAsync(new Uri($"ws://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/"));

                using var client = await listener.AcceptTcpClientAsync();
                var stream = client.GetStream();
                await LocalWebSocketServer.AnswerHandshakeAsync(stream);
                await connecting;

                var first = new byte[1];
                await stream.ReadExactlyAsync(first).AsTask().WaitAsync(TimeSpan.FromSeconds(20));
                Assert.Contains(first[0], new byte[] { 0x89, 0x8A }); // a ping or a pong
            }
            finally { listener.Stop(); }
        }

        [Fact]
        public async Task A_message_bigger_than_the_receive_buffer_arrives_whole()
        {
            using var server = new LocalWebSocketServer();
            using var socket = Create();
            socket.Config.ReceiveChunkSize = 3;
            byte[] received = null;
            socket.OnDataReceived += (_, e) => received = e.RawBinaryData;
            var message = new byte[10_000];
            new Random(1).NextBytes(message);

            await socket.ConnectAsync(new Uri(server.Url));
            Assert.Equal(3, socket.UnityWebSocket.ReceiveBufferSize);
            Assert.True(await socket.TrySendRawDataAsync(message));

            await WaitFor(() => received != null);
            Assert.Equal(message, received);
        }

        [Fact]
        public async Task The_sent_event_still_carries_the_text_forms()
        {
            using var server = new LocalWebSocketServer();
            using var socket = Create();
            DataSentEventArgs sent = null;
            socket.OnDataSent += (_, e) => sent = e;

            await socket.ConnectAsync(new Uri(server.Url));
            Assert.True(await socket.TrySendRawDataAsync("hello"u8.ToArray()));

            Assert.Equal("hello", sent.RawBinaryDataDecoded);
            Assert.False(string.IsNullOrEmpty(sent.RawBinaryDataAsString));
        }
    }
}
