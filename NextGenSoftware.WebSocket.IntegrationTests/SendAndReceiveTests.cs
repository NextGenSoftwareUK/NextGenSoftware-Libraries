using NextGenSoftware.WebSocket;
using Xunit;

namespace NextGenSoftware.WebSocket.IntegrationTests
{
    public class SendAndReceiveTests
    {
        private static async Task WaitFor(Func<bool> done)
        {
            var until = DateTime.UtcNow.AddSeconds(60);
            while (!done())
            {
                Assert.True(DateTime.UtcNow < until, "timed out");
                await Task.Delay(10);
            }
        }

        [Fact]
        public async Task Concurrent_sends_all_get_their_reply()
        {
            using var server = new LocalWebSocketServer();
            var socket = new UnityWebSocket(server.Url);
            int received = 0;
            socket.OnMessage += _ => Interlocked.Increment(ref received);
            await socket.Connect();

            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
            {
                for (int i = 0; i < 125; i++) await socket.Send(new byte[100]);
            })));

            await WaitFor(() => Volatile.Read(ref received) == 1000);
        }

        [Fact]
        public async Task Close_does_not_throw_when_the_other_side_cuts_instead_of_answering()
        {
            using var server = new LocalWebSocketServer { CutOnClose = true };
            var socket = new UnityWebSocket(server.Url);
            bool closed = false;
            socket.OnClose += _ => closed = true;
            await socket.Connect();

            await socket.Close().WaitAsync(TimeSpan.FromSeconds(30));

            await WaitFor(() => closed);
        }

        [Fact]
        public async Task A_cut_connection_does_not_block_later_sends()
        {
            using var server = new LocalWebSocketServer();
            var socket = new UnityWebSocket(server.Url);
            int received = 0;
            bool closed = false;
            socket.OnMessage += _ => Interlocked.Increment(ref received);
            socket.OnClose += _ => closed = true;
            await socket.Connect();

            var sending = Task.Run(async () =>
            {
                while (true) await socket.Send(new byte[1_000_000]);
            });
            await Task.Delay(100);
            server.CutConnections();

            await Assert.ThrowsAnyAsync<Exception>(() => sending.WaitAsync(TimeSpan.FromSeconds(30)));
            await WaitFor(() => closed);

            await socket.Connect();
            int before = Volatile.Read(ref received);
            await socket.Send(new byte[] { 1 });
            await WaitFor(() => Volatile.Read(ref received) > before);
        }

        [Fact]
        public async Task Disposing_closes_the_connection()
        {
            using var server = new LocalWebSocketServer();
            var socket = new UnityWebSocket(server.Url);
            bool closed = false;
            socket.OnClose += _ => closed = true;
            await socket.Connect();

            socket.Dispose();

            await WaitFor(() => closed);
        }

        [Fact]
        public async Task Received_messages_are_not_kept()
        {
            using var server = new LocalWebSocketServer();
            var socket = new UnityWebSocket(server.Url);
            int received = 0;
            socket.OnMessage += _ => Interlocked.Increment(ref received);
            await socket.Connect();
            var message = new byte[4096];
            long before = GC.GetTotalMemory(true);

            // 100,000 messages is about 400 MB of traffic.
            for (int i = 0; i < 100_000; i += 100)
            {
                for (int j = 0; j < 100; j++) await socket.Send(message);
                await WaitFor(() => Volatile.Read(ref received) >= i + 100);
            }

            Assert.True(GC.GetTotalMemory(true) - before < 50_000_000, "memory grew with traffic");
        }
    }
}
