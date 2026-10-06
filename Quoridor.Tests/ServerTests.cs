using System.Net;
using System.Net.Sockets;
using Quoridor.Core;
using Quoridor.Net;
using Quoridor.Server;

namespace Quoridor.Tests;

/// <summary>
/// 서버 통합 테스트: 테스트마다 실제 서버를 띄우고 TCP 클라이언트로 접속해서 확인한다.
/// (방화벽 창이 뜨지 않도록 서버는 127.0.0.1 에서만 접속을 받는다)
/// </summary>
public sealed class ServerTests : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _cts = new();
    private readonly List<TestClient> _clients = new();
    private int _port;
    private Task? _server;

    public Task InitializeAsync()
    {
        _port = FindFreePort();
        _server = new GameServer(_port, IPAddress.Loopback).RunAsync(_cts.Token);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (var c in _clients) c.Dispose();
        _cts.Cancel();
        if (_server != null) await _server;
    }

    // ------------------------------------------------------------------

    [Fact]
    public async Task 두_명이_접속하면_매칭되고_먼저_온_사람이_1번이다()
    {
        var alice = await ConnectAsync("Alice");
        await alice.WaitForAsync<WaitingNotice>(); // 혼자일 때는 대기

        var bob = await ConnectAsync("Bob");

        Assert.Equal(1, (await alice.WaitForAsync<GameStartNotice>()).YourPlayerId);
        Assert.Equal(2, (await bob.WaitForAsync<GameStartNotice>()).YourPlayerId);

        var state = (await alice.WaitForAsync<StateUpdate>()).State;
        Assert.Equal(new[] { "Alice", "Bob" }, state.Players.Select(p => p.Name));
        Assert.Equal(0, state.CurrentIndex); // 1번(Alice) 차례
    }

    [Fact]
    public async Task 이동하면_두_사람_모두_같은_상태를_받는다()
    {
        var (alice, bob) = await StartMatchAsync();

        await alice.SendAsync(new MoveRequest(new Position(7, 4))); // e8

        var forAlice = (await alice.WaitForAsync<StateUpdate>()).State;
        var forBob = (await bob.WaitForAsync<StateUpdate>()).State;
        Assert.Equal(new Position(7, 4), forAlice.Players[0].Position);
        Assert.Equal(new Position(7, 4), forBob.Players[0].Position);
        Assert.Equal(1, forBob.CurrentIndex); // 이제 Bob 차례
    }

    [Fact]
    public async Task 차례가_아닌_사람의_요청은_서버가_거절한다()
    {
        var (_, bob) = await StartMatchAsync();

        await bob.SendAsync(new MoveRequest(new Position(1, 4)));

        var error = await bob.WaitForAsync<ErrorNotice>();
        Assert.Contains("차례", error.Message);
    }

    [Fact]
    public async Task 규칙에_어긋난_요청은_서버가_거절한다()
    {
        var (alice, _) = await StartMatchAsync();

        await alice.SendAsync(new MoveRequest(new Position(5, 4))); // 세 칸 이동
        Assert.NotNull(await alice.WaitForAsync<ErrorNotice>());

        await alice.SendAsync(new PlaceWallRequest(new Wall(2, 4, (WallOrientation)5))); // 조작된 방향 값
        Assert.Equal("벽 방향이 올바르지 않습니다.", (await alice.WaitForAsync<ErrorNotice>()).Message);
    }

    [Fact]
    public async Task 게임_중_한_명이_나가면_남은_사람이_승리한다()
    {
        var (alice, bob) = await StartMatchAsync();

        bob.Dispose(); // 연결 끊김

        var over = await alice.WaitForAsync<GameOverNotice>();
        Assert.Equal(1, over.WinnerId);
        Assert.Contains("Bob", over.Reason);
    }

    [Fact]
    public async Task 게임_중일_때_세_번째_접속자는_다음_상대를_기다린다()
    {
        await StartMatchAsync();

        var carol = await ConnectAsync("Carol");

        Assert.Equal(1, (await carol.WaitForAsync<WaitingNotice>()).WaitingCount);
    }

    [Fact]
    public async Task 같은_닉네임이면_뒤_사람_이름에_번호가_붙는다()
    {
        var first = await ConnectAsync("Same");
        await first.WaitForAsync<WaitingNotice>();
        await ConnectAsync("Same");

        var state = (await first.WaitForAsync<StateUpdate>()).State;
        Assert.Equal(new[] { "Same", "Same(2)" }, state.Players.Select(p => p.Name));
    }

    [Fact]
    public async Task 잘못된_패킷을_보낸_접속만_끊기고_서버는_계속_동작한다()
    {
        var alice = await ConnectAsync("Alice"); // 서버가 켜질 때까지 기다리는 역할도 한다
        await alice.WaitForAsync<WaitingNotice>();

        using var bad = new TcpClient();
        await bad.ConnectAsync(IPAddress.Loopback, _port);
        byte[] frame = { 0, 0, 0, 2, (byte)'{', (byte)'}' }; // 길이 2 + "{}" ("type" 없음)
        await bad.GetStream().WriteAsync(frame);

        try
        {
            var buffer = new byte[1];
            Assert.Equal(0, await bad.GetStream().ReadAsync(buffer).AsTask().WaitAsync(Timeout)); // 서버가 끊음
        }
        catch (IOException)
        {
            // 강제 종료(RST)로 끊긴 경우도 정상
        }

        var bob = await ConnectAsync("Bob"); // 다른 사람은 정상적으로 매칭된다
        Assert.Equal(2, (await bob.WaitForAsync<GameStartNotice>()).YourPlayerId);
    }

    // ------------------------------------------------------------------

    /// <summary>두 명을 접속시켜 게임 시작 상태까지 진행한다.</summary>
    private async Task<(TestClient alice, TestClient bob)> StartMatchAsync()
    {
        var alice = await ConnectAsync("Alice");
        await alice.WaitForAsync<WaitingNotice>();
        var bob = await ConnectAsync("Bob");
        await alice.WaitForAsync<StateUpdate>();
        await bob.WaitForAsync<StateUpdate>();
        return (alice, bob);
    }

    private async Task<TestClient> ConnectAsync(string name)
    {
        var client = await TestClient.ConnectAsync(_port, name);
        _clients.Add(client);
        return client;
    }

    private static int FindFreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    /// <summary>테스트용 클라이언트: 접속 → 로그인 → 원하는 종류의 패킷이 올 때까지 기다리기</summary>
    private sealed class TestClient : IDisposable
    {
        private readonly TcpClient _tcp;
        private readonly PacketStream _stream;

        private TestClient(TcpClient tcp)
        {
            _tcp = tcp;
            _stream = new PacketStream(tcp.GetStream());
        }

        public static async Task<TestClient> ConnectAsync(int port, string name)
        {
            // 서버가 막 시작했을 수 있으므로 잠깐 재시도
            for (int attempt = 0; ; attempt++)
            {
                var tcp = new TcpClient();
                try
                {
                    await tcp.ConnectAsync(IPAddress.Loopback, port);
                    var client = new TestClient(tcp);
                    await client.SendAsync(new LoginRequest(name));
                    return client;
                }
                catch (SocketException) when (attempt < 50)
                {
                    tcp.Dispose();
                    await Task.Delay(50);
                }
            }
        }

        public Task SendAsync(Packet packet) => _stream.SendAsync(packet);

        /// <summary>T 종류 패킷이 올 때까지 받는다. (중간의 다른 패킷은 건너뜀)</summary>
        public async Task<T> WaitForAsync<T>() where T : Packet
        {
            while (true)
            {
                var packet = await _stream.ReceiveAsync().WaitAsync(Timeout)
                             ?? throw new InvalidOperationException($"{typeof(T).Name} 를 받기 전에 연결이 끊어졌습니다.");
                if (packet is T match) return match;
            }
        }

        public void Dispose() => _tcp.Dispose();
    }
}
