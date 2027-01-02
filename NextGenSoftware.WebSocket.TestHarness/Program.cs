using System.Diagnostics;
using NextGenSoftware.WebSocket;
using NextGenSoftware.WebSocket.IntegrationTests;

using var server = new LocalWebSocketServer();
var socket = new UnityWebSocket(server.Url);
int received = 0;
socket.OnMessage += _ => Interlocked.Increment(ref received);
await socket.Connect();

var clock = Stopwatch.StartNew();
for (int i = 0; i < 1000; i++) await socket.Send(new byte[1024]);
while (Volatile.Read(ref received) < 1000 && clock.Elapsed < TimeSpan.FromSeconds(60)) await Task.Delay(10);

Console.WriteLine($"{received}/1000 replies in {clock.ElapsedMilliseconds} ms");
await socket.Close();
return received == 1000 ? 0 : 1;
