using System.Net;
using System.Net.Sockets;
using Quoridor.Core;
using Quoridor.Net;
using Quoridor.Server;

namespace Quoridor.Tests;

/// <summary>실제 TCP 통신으로 팀 선택과 서버 권한 검증을 확인한다.</summary>
public sealed class ServerTests : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private readonly CancellationTokenSource _cts = new();
    private readonly List<TestClient> _clients = new();
    private int _port;
    private Task? _server;

    public Task InitializeAsync()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        _port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        _server = new GameServer(_port, IPAddress.Loopback).RunAsync(_cts.Token);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (var client in _clients) client.Dispose();
        _cts.Cancel();
        if (_server != null) await _server;
    }

    [Fact]
    public async Task 직접_선택한_팀의_가입_순서로_슬롯이_정해진다()
    {
        var a1 = await ConnectAsync("A1");
        await a1.SendAsync(new SelectTeamRequest(TeamId.A));
        int room = (await a1.WaitForAsync<LobbyNotice>()).RoomId;
        var a2 = await ConnectAsync("A2");
        await a2.SendAsync(new SelectTeamRequest(TeamId.A, room));
        Assert.Equal(new[] { 1, 3 }, (await a2.WaitForAsync<LobbyNotice>()).Members.Select(m => m.PlayerId));
        var b1 = await ConnectAsync("B1");
        await b1.SendAsync(new SelectTeamRequest(TeamId.B, room));
        await b1.WaitForAsync<LobbyNotice>();
        var b2 = await ConnectAsync("B2");
        await b2.SendAsync(new SelectTeamRequest(TeamId.B, room));
        Assert.Equal(1, (await a1.WaitForAsync<GameStartNotice>()).YourPlayerId);
        Assert.Equal(3, (await a2.WaitForAsync<GameStartNotice>()).YourPlayerId);
        Assert.Equal(2, (await b1.WaitForAsync<GameStartNotice>()).YourPlayerId);
        Assert.Equal(4, (await b2.WaitForAsync<GameStartNotice>()).YourPlayerId);
        var state = (await a1.WaitForAsync<StateUpdate>()).State;
        Assert.Equal(new[] { "A1", "B1", "A2", "B2" }, state.Players.Select(p => p.Name));
        Assert.Equal(0, state.CurrentIndex);
    }

    [Fact]
    public async Task 같은_방의_팀_정원을_초과할_수_없다()
    {
        var first = await ConnectAsync("A1");
        await first.SendAsync(new SelectTeamRequest(TeamId.A));
        int room = (await first.WaitForAsync<LobbyNotice>()).RoomId;
        var second = await ConnectAsync("A2");
        await second.SendAsync(new SelectTeamRequest(TeamId.A, room));
        await second.WaitForAsync<LobbyNotice>();
        var third = await ConnectAsync("A3");
        await third.SendAsync(new SelectTeamRequest(TeamId.A, room));
        Assert.Contains("빈자리", (await third.WaitForAsync<ErrorNotice>()).Message);
    }

    [Fact]
    public async Task 아군의_다른_말을_이동하면_네_접속_모두_상태를_받는다()
    {
        var clients = await StartMatchAsync();
        await clients[0].SendAsync(new MoveRequest(new Position(7, 5), 3));
        foreach (var client in clients)
        {
            var state = (await client.WaitForAsync<StateUpdate>()).State;
            Assert.Equal(new Position(7, 5), state.Players[2].Position);
            Assert.Equal(1, state.CurrentIndex);
        }
    }

    [Fact]
    public async Task 차례와_상대_말_조작을_검증하며_잘못된_행동은_소모하지_않는다()
    {
        var clients = await StartMatchAsync();
        await clients[1].SendAsync(new MoveRequest(new Position(1, 3), 2));
        Assert.Contains("차례", (await clients[1].WaitForAsync<ErrorNotice>()).Message);
        await clients[0].SendAsync(new MoveRequest(new Position(1, 3), 2));
        await clients[0].WaitForAsync<ErrorNotice>();
        await clients[0].SendAsync(new MoveRequest(new Position(7, 3), 1));
        Assert.Equal(1, (await clients[0].WaitForAsync<StateUpdate>()).State.CurrentIndex);
    }

    [Fact]
    public async Task 팀원_한_명이_나가면_팀원이_대신_행동하고_토큰으로_원래_슬롯에_복귀한다()
    {
        var clients = await StartMatchAsync();
        string token = clients[0].Token;
        clients[0].Dispose();
        var disconnected = (await clients[2].WaitForAsync<StateUpdate>()).State;
        Assert.False(disconnected.Players[0].Connected);
        await clients[2].SendAsync(new MoveRequest(new Position(7, 3), 1));
        await clients[2].WaitForAsync<StateUpdate>();
        var returned = await ConnectAsync("Changed nickname", token);
        Assert.Equal(1, (await returned.WaitForAsync<GameStartNotice>()).YourPlayerId);
        var state = (await returned.WaitForAsync<StateUpdate>()).State;
        Assert.True(returned.Reconnected);
        Assert.True(state.Players[0].Connected);
        Assert.Equal("A1", state.Players[0].Name);
        Assert.Equal(new Position(7, 3), state.Players[0].Position);
    }

    [Fact]
    public async Task 양_팀원이_나가면_즉시_상대팀_승리다()
    {
        var clients = await StartMatchAsync();
        clients[1].Dispose();
        await clients[0].WaitForAsync<StateUpdate>();
        clients[3].Dispose();
        Assert.Equal(1, (await clients[0].WaitForAsync<GameOverNotice>()).WinnerId);
    }

    [Fact]
    public async Task 연결된_슬롯과_잘못된_토큰으로는_재접속할_수_없다()
    {
        var clients = await StartMatchAsync();
        var duplicate = await ConnectRawAsync("A1", clients[0].Token);
        var pending = await duplicate.WaitForAsync<WelcomeResponse>();
        Assert.True(pending.ReconnectPending);
        Assert.False(pending.Reconnected);
        Assert.Equal(clients[0].Token, pending.ReconnectToken);
        Assert.Contains("종료", (await duplicate.WaitForAsync<ErrorNotice>()).Message);
        clients[0].Dispose();
        await clients[2].WaitForAsync<StateUpdate>();
        var retry = await ConnectAsync("A1", pending.ReconnectToken);
        Assert.True(retry.Reconnected);
        Assert.Equal(1, (await retry.WaitForAsync<GameStartNotice>()).YourPlayerId);
        var invalid = await ConnectRawAsync("A1", "invalid");
        Assert.Contains("토큰", (await invalid.WaitForAsync<ErrorNotice>()).Message);
        var welcome = await invalid.WaitForAsync<WelcomeResponse>();
        Assert.False(welcome.Reconnected);
        Assert.NotEqual(clients[0].Token, welcome.ReconnectToken);
    }

    [Fact]
    public async Task 같은_닉네임의_접속은_원래_슬롯에_자동_복귀하지_않는다()
    {
        var clients = await StartMatchAsync();
        clients[0].Dispose();
        await clients[2].WaitForAsync<StateUpdate>();
        var replacement = await ConnectAsync("A1");
        await replacement.SendAsync(new MoveRequest(new Position(7, 3), 1));
        Assert.Contains("시작", (await replacement.WaitForAsync<ErrorNotice>()).Message);
    }

    [Fact]
    public async Task 잘못된_패킷은_해당_접속만_종료한다()
    {
        await ConnectAsync("Alive");
        using var bad = new TcpClient();
        await bad.ConnectAsync(IPAddress.Loopback, _port);
        byte[] frame = { 0, 0, 0, 2, (byte)'{', (byte)'}' };
        await bad.GetStream().WriteAsync(frame);
        try
        {
            Assert.Equal(0, await bad.GetStream().ReadAsync(new byte[1]).AsTask().WaitAsync(Timeout));
        }
        catch (IOException) { }
        Assert.False(string.IsNullOrEmpty((await ConnectAsync("Still alive")).Token));
    }

    [Fact]
    public async Task 종료된_게임의_토큰은_새_대기접속으로_처리된다()
    {
        var clients = await StartMatchAsync();
        string token = clients[1].Token;
        clients[1].Dispose();
        await clients[0].WaitForAsync<StateUpdate>();
        clients[3].Dispose();
        await clients[0].WaitForAsync<GameOverNotice>();
        var returned = await ConnectRawAsync("B1", token);
        await returned.WaitForAsync<ErrorNotice>();
        var welcome = await returned.WaitForAsync<WelcomeResponse>();
        Assert.False(welcome.Reconnected);
        Assert.NotEqual(token, welcome.ReconnectToken);
        await returned.SendAsync(new SelectTeamRequest(TeamId.B));
        Assert.Single((await returned.WaitForAsync<LobbyNotice>()).Members);
    }

    [Fact]
    public async Task 로비에서_나간_슬롯은_새_참가자가_사용할_수_있다()
    {
        var first = await ConnectAsync("A1");
        await first.SendAsync(new SelectTeamRequest(TeamId.A));
        int room = (await first.WaitForAsync<LobbyNotice>()).RoomId;
        var second = await ConnectAsync("B1");
        await second.SendAsync(new SelectTeamRequest(TeamId.B, room));
        await second.WaitForAsync<LobbyNotice>();
        first.Dispose();
        Assert.Single((await second.WaitForAsync<LobbyNotice>()).Members);
        var replacement = await ConnectAsync("New A1");
        await replacement.SendAsync(new SelectTeamRequest(TeamId.A, room));
        Assert.Contains((await replacement.WaitForAsync<LobbyNotice>()).Members,
            m => m.PlayerId == 1 && m.Name == "New A1");
    }

    [Fact]
    public async Task 없는_방_번호를_지정하면_그_번호로_방을_만들어_네_명이_모인다()
    {
        var clients = new TestClient[4];
        for (int i = 0; i < clients.Length; i++)
        {
            clients[i] = await ConnectAsync(new[] { "A1", "B1", "A2", "B2" }[i]);
            await clients[i].SendAsync(new SelectTeamRequest(i % 2 == 0 ? TeamId.A : TeamId.B, 7));
            Assert.Equal(7, (await clients[i].WaitForAsync<LobbyNotice>()).RoomId);
        }
        Assert.Equal(7, (await clients[0].WaitForAsync<GameStartNotice>()).RoomId);

        // 번호 없이 고른 다음 사람은 7번과 겹치지 않는 새 방으로 간다
        var next = await ConnectAsync("next");
        await next.SendAsync(new SelectTeamRequest(TeamId.A));
        Assert.NotEqual(7, (await next.WaitForAsync<LobbyNotice>()).RoomId);
    }

    [Fact]
    public async Task 게임_시작_전에는_팀을_바꿀_수_있고_시작_후에는_바꿀_수_없다()
    {
        var player = await ConnectAsync("A1");
        await player.SendAsync(new SelectTeamRequest(TeamId.A, 3));
        await player.WaitForAsync<LobbyNotice>();
        await player.SendAsync(new SelectTeamRequest(TeamId.B, 3));
        var lobby = await player.WaitForAsync<LobbyNotice>();
        Assert.Equal(TeamId.B, Assert.Single(lobby.Members).Team);
        player.Dispose(); // 이 방이 아래 4인 게임과 섞이지 않게 비운다
        await Task.Delay(300);

        var started = await StartMatchAsync();
        await started[0].SendAsync(new SelectTeamRequest(TeamId.B));
        Assert.Contains("시작된 뒤", (await started[0].WaitForAsync<ErrorNotice>()).Message);
    }

    private async Task<TestClient[]> StartMatchAsync()
    {
        var clients = new TestClient[4];
        int? room = null;
        for (int i = 0; i < clients.Length; i++)
        {
            clients[i] = await ConnectAsync(new[] { "A1", "B1", "A2", "B2" }[i]);
            await clients[i].SendAsync(new SelectTeamRequest(i % 2 == 0 ? TeamId.A : TeamId.B, room));
            room = (await clients[i].WaitForAsync<LobbyNotice>()).RoomId;
        }
        foreach (var client in clients) await client.WaitForAsync<StateUpdate>();
        return clients;
    }

    private async Task<TestClient> ConnectAsync(string name, string? token = null)
    {
        var client = await ConnectRawAsync(name, token);
        var welcome = await client.WaitForAsync<WelcomeResponse>();
        client.Token = welcome.ReconnectToken!;
        client.Reconnected = welcome.Reconnected;
        return client;
    }

    private async Task<TestClient> ConnectRawAsync(string name, string? token)
    {
        var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, _port);
        var client = new TestClient(tcp);
        _clients.Add(client);
        await client.SendAsync(new LoginRequest(name, token));
        return client;
    }

    private sealed class TestClient(TcpClient tcp) : IDisposable
    {
        private readonly PacketStream _stream = new(tcp.GetStream());
        public string Token { get; set; } = "";
        public bool Reconnected { get; set; }
        public Task SendAsync(Packet packet) => _stream.SendAsync(packet);
        public async Task<T> WaitForAsync<T>() where T : Packet
        {
            while (true)
            {
                var packet = await _stream.ReceiveAsync().WaitAsync(Timeout)
                    ?? throw new InvalidOperationException($"{typeof(T).Name} 전에 연결이 종료되었습니다.");
                if (packet is T result) return result;
            }
        }
        public void Dispose() => tcp.Dispose();
    }
}
