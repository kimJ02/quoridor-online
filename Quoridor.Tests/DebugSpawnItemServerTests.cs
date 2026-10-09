using System.Net;
using System.Net.Sockets;
using Quoridor.Core;
using Quoridor.Net;
using Quoridor.Server;

namespace Quoridor.Tests;

public sealed class DebugSpawnItemServerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 서버설정을_검증하고_요청자의_팀에만_차례없이_주입한다(bool enabled)
    {
        using var cancellation = new CancellationTokenSource();
        int port = FindPort();
        var server = new GameServer(port, IPAddress.Loopback, enabled).RunAsync(cancellation.Token);
        var clients = new List<Peer>();
        try
        {
            int? roomId = null;
            for (int i = 0; i < 4; i++)
            {
                var peer = await Peer.ConnectAsync(port);
                clients.Add(peer);
                await peer.SendAsync(new LoginRequest($"주입{i}"));
                await peer.WaitForAsync<WelcomeResponse>();
                await peer.SendAsync(new SelectTeamRequest(i % 2 == 0 ? TeamId.A : TeamId.B, roomId));
                roomId = (await peer.WaitForAsync<LobbyNotice>()).RoomId;
            }
            foreach (var peer in clients)
            {
                await peer.WaitForAsync<GameStartNotice>();
                await peer.WaitForAsync<StateUpdate>();
            }
            await clients[1].SendAsync(new DebugSpawnItemRequest(ItemKind.RecoverWall));
            if (!enabled)
            {
                Assert.Equal("현재 사용할 수 없는 명령입니다.", (await clients[1].WaitForAsync<ErrorNotice>()).Message);
                await clients[0].SendAsync(new MoveRequest(new Position(7, 3), 1));
                var unchanged = (await clients[0].WaitForAsync<StateUpdate>()).State;
                Assert.All(unchanged.Teams!, team => Assert.Empty(team.Inventory));
                return;
            }
            foreach (var peer in clients)
            {
                var state = (await peer.WaitForAsync<StateUpdate>()).State;
                Assert.Equal(0, state.CurrentIndex);
                Assert.Empty(state.History);
                Assert.Empty(state.Teams!.Single(team => team.Id == TeamId.A).Inventory);
                Assert.Equal(ItemKind.RecoverWall, Assert.Single(state.Teams!.Single(team => team.Id == TeamId.B).Inventory));
            }
            await clients[1].SendAsync(new DebugSpawnItemRequest(ItemKind.DoubleMove));
            var overwritten = (await clients[0].WaitForAsync<StateUpdate>()).State;
            Assert.Equal(ItemKind.DoubleMove, Assert.Single(overwritten.Teams!.Single(team => team.Id == TeamId.B).Inventory));
            Assert.Equal(0, overwritten.CurrentIndex);
            await clients[1].SendAsync(new DebugSpawnItemRequest((ItemKind)99));
            Assert.Equal("현재 사용할 수 없는 명령입니다.", (await clients[1].WaitForAsync<ErrorNotice>()).Message);
        }
        finally
        {
            cancellation.Cancel();
            foreach (var peer in clients) peer.Dispose();
            await server;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task 대기중에는_로그인여부와_무관하게_주입할_수_없다(bool loggedIn)
    {
        using var cancellation = new CancellationTokenSource();
        int port = FindPort();
        var server = new GameServer(port, IPAddress.Loopback, true).RunAsync(cancellation.Token);
        using var peer = await Peer.ConnectAsync(port);
        try
        {
            if (loggedIn)
            {
                await peer.SendAsync(new LoginRequest("대기"));
                await peer.WaitForAsync<WelcomeResponse>();
            }
            await peer.SendAsync(new DebugSpawnItemRequest(ItemKind.AddWalls));
            Assert.Contains("시작", (await peer.WaitForAsync<ErrorNotice>()).Message);
        }
        finally
        {
            cancellation.Cancel();
            await server;
        }
    }

    private static int FindPort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private sealed class Peer(TcpClient tcp) : IDisposable
    {
        private readonly PacketStream _stream = new(tcp.GetStream());
        public static async Task<Peer> ConnectAsync(int port)
        {
            var tcp = new TcpClient();
            await tcp.ConnectAsync(IPAddress.Loopback, port);
            return new Peer(tcp);
        }
        public Task SendAsync(Packet packet) => _stream.SendAsync(packet);
        public async Task<T> WaitForAsync<T>() where T : Packet
        {
            while (true)
            {
                var packet = await _stream.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
                if (packet is T result) return result;
                if (packet == null) throw new InvalidOperationException("서버 연결이 종료되었습니다.");
            }
        }
        public void Dispose() => tcp.Dispose();
    }
}
