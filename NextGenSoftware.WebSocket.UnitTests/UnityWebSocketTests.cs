using NextGenSoftware.WebSocket;
using Xunit;

namespace NextGenSoftware.WebSocket.UnitTests
{
    public class UnityWebSocketTests
    {
        [Fact]
        public void Only_web_socket_addresses_are_accepted()
        {
            Assert.Throws<ArgumentException>(() => new UnityWebSocket("http://localhost:1/"));
        }

        [Fact]
        public async Task A_send_that_cannot_be_made_throws_every_time()
        {
            var socket = new UnityWebSocket("ws://localhost:1/");

            // Never connected: each call must report it, not queue the bytes and report success.
            await Assert.ThrowsAnyAsync<Exception>(() => socket.Send(new byte[] { 1 }));
            await Assert.ThrowsAnyAsync<Exception>(() => socket.Send(new byte[] { 2 }));
        }

        [Fact]
        public async Task An_empty_send_does_nothing()
        {
            await new UnityWebSocket("ws://localhost:1/").Send(Array.Empty<byte>());
        }
    }
}
