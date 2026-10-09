using System.Net;
using System.Net.Sockets;
using Quoridor.Core;
using Quoridor.Net;
using Quoridor.Server;

namespace Quoridor.Tests;

public sealed class DebugServerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 서버설정과_차례를_검증하고_허용된_넘김만_방에_전송한다(bool enabled)
    {
        using var cancellation = new CancellationTokenSource();
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var server = new GameServer(port, IPAddress.Loopback, enabled).RunAsync(cancellation.Token);
        var clients = new List<Peer>();
        try
        {
            int? roomId = null;
            for (int i = 0; i < 4; i++)
            {
                var tcp = new TcpClient();
                await tcp.ConnectAsync(IPAddress.Loopback, port);
                var peer = new Peer(tcp);
                clients.Add(peer);
                await peer.SendAsync(new LoginRequest($"테스트{i}"));
                await peer.WaitForAsync<WelcomeResponse>();
                await peer.SendAsync(new SelectTeamRequest(i % 2 == 0 ? TeamId.A : TeamId.B, roomId));
                roomId = (await peer.WaitForAsync<LobbyNotice>()).RoomId;
            }
            foreach (var peer in clients)
            {
                Assert.Equal(enabled, (await peer.WaitForAsync<GameStartNotice>()).DebugActionsEnabled);
                await peer.WaitForAsync<StateUpdate>();
            }
            await clients[1].SendAsync(new DebugSkipRequest());
            Assert.Contains("차례", (await clients[1].WaitForAsync<ErrorNotice>()).Message);
            await clients[0].SendAsync(new DebugSkipRequest());
            if (enabled)
            {
                foreach (var peer in clients)
                {
                    var state = (await peer.WaitForAsync<StateUpdate>()).State;
                    Assert.Equal(1, state.CurrentIndex);
                    Assert.Equal("차례 종료", Assert.Single(state.History).Text);
                    Assert.Equal(new Position(8, 3), state.Players[0].Position);
                }
                await clients[1].SendAsync(new DebugSkipRequest());
                Assert.Equal(2, (await clients[0].WaitForAsync<StateUpdate>()).State.CurrentIndex);
            }
            else
            {
                Assert.Equal("현재 사용할 수 없는 명령입니다.", (await clients[0].WaitForAsync<ErrorNotice>()).Message);
                await clients[0].SendAsync(new MoveRequest(new Position(7, 3), 1));
                var state = (await clients[0].WaitForAsync<StateUpdate>()).State;
                Assert.Equal(1, state.CurrentIndex);
                Assert.Single(state.History);
                Assert.DoesNotContain(state.History, entry => entry.Text.Contains("디버그"));
            }
        }
        finally
        {
            cancellation.Cancel();
            foreach (var peer in clients) peer.Dispose();
            await server;
        }
    }

    [Fact]
    public async Task 대기접속은_차례_넘김을_요청할_수_없다()
    {
        using var cancellation = new CancellationTokenSource();
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var server = new GameServer(port, IPAddress.Loopback, true).RunAsync(cancellation.Token);
        using var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(IPAddress.Loopback, port);
            var peer = new Peer(tcp);
            await peer.SendAsync(new LoginRequest("대기"));
            await peer.WaitForAsync<WelcomeResponse>();
            await peer.SendAsync(new DebugSkipRequest());
            Assert.Contains("시작", (await peer.WaitForAsync<ErrorNotice>()).Message);
        }
        finally
        {
            cancellation.Cancel();
            await server;
        }
    }

    private sealed class Peer(TcpClient tcp) : IDisposable
    {
        private readonly PacketStream _stream = new(tcp.GetStream());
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
