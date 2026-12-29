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

        [Fact]
        public void Dispatching_the_old_message_queue_still_compiles_and_does_nothing()
        {
            var socket = new UnityWebSocket("ws://localhost:1/");
            bool received = false;
            socket.OnMessage += _ => received = true;

#pragma warning disable CS0618 // Kept so code written for 2.0.5 still runs.
            socket.DispatchMessageQueue();
#pragma warning restore CS0618

            Assert.False(received);
        }
    }
}
