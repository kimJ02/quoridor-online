using System.Net;
using System.Net.Sockets;
using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Tests;

/// <summary>
/// 패킷 송수신 (실제 TCP 연결 위에서).
/// 길이 헤더로 패킷 경계를 지키는지, 모든 패킷이 그대로 복원되는지, 비정상 데이터를 거절하는지.
/// </summary>
public sealed class PacketStreamTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly TcpClient _clientSide = new();
    private TcpClient? _serverSide;

    /// <summary>이 PC 안에서 TCP 연결 한 쌍을 만든다.</summary>
    private async Task<(PacketStream client, PacketStream server)> ConnectAsync()
    {
        _listener.Start();
        int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        var accept = _listener.AcceptTcpClientAsync();
        await _clientSide.ConnectAsync(IPAddress.Loopback, port);
        _serverSide = await accept;
        return (new PacketStream(_clientSide.GetStream()), new PacketStream(_serverSide.GetStream()));
    }

    public void Dispose()
    {
        _clientSide.Dispose();
        _serverSide?.Dispose();
        _listener.Stop();
    }

    [Fact]
    public async Task 연속으로_보낸_패킷이_섞이지_않고_순서대로_도착한다()
    {
        var (client, server) = await ConnectAsync();
        Packet[] packets =
        {
            new LoginRequest("김민준"), // 한글 닉네임
            new HeartbeatRequest(),
            new MoveRequest(new Position(7, 4)),
            new PlaceWallRequest(new Wall(2, 4, WallOrientation.Vertical)),
            new WelcomeResponse(3),
            new WaitingNotice(1),
            new GameStartNotice(1, 2),
            new ErrorNotice("상대의 차례입니다."),
            new GameOverNotice(1, "목표 지점 도착"),
        };

        // 한꺼번에 보낸 뒤 (TCP 에서 붙어서 도착할 수 있는 상황)
        foreach (var p in packets)
            await client.SendAsync(p);

        // 하나씩 정확히 같은 패킷으로 받아야 한다
        foreach (var expected in packets)
            Assert.Equal(expected, await server.ReceiveAsync().WaitAsync(Timeout));
    }

    [Fact]
    public async Task 게임_상태_패킷도_그대로_전달된다()
    {
        var (client, server) = await ConnectAsync();
        var game = Game.CreateTwoPlayer("A", "B");
        game.TryPlaceWall(new Wall(2, 4, WallOrientation.Horizontal), out _);

        await server.SendAsync(new StateUpdate(game.ToSnapshot()));
        var received = Assert.IsType<StateUpdate>(await client.ReceiveAsync().WaitAsync(Timeout));

        var copy = Game.FromSnapshot(received.State);
        Assert.Equal(2, copy.CurrentPlayer.Id);
        Assert.Equal(9, copy.Players[0].WallsLeft);
        Assert.Single(copy.Board.Walls);
    }

    [Fact]
    public async Task 상대가_연결을_끊으면_null_을_받는다()
    {
        var (client, server) = await ConnectAsync();

        _clientSide.Close();

        Assert.Null(await server.ReceiveAsync().WaitAsync(Timeout));
    }

    [Theory]
    [InlineData(0)]                          // 빈 패킷
    [InlineData(-1)]                         // 음수
    [InlineData(Protocol.MaxPacketSize + 1)] // 최대 크기 초과
    public async Task 비정상적인_길이_헤더는_거절한다(int length)
    {
        var (_, server) = await ConnectAsync();
        var header = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header, length);

        await _clientSide.GetStream().WriteAsync(header);

        await Assert.ThrowsAsync<InvalidDataException>(() => server.ReceiveAsync().WaitAsync(Timeout));
    }

    [Fact]
    public async Task 너무_큰_패킷은_보내지_않는다()
    {
        var (client, _) = await ConnectAsync();
        var huge = new ErrorNotice(new string('x', Protocol.MaxPacketSize));

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.SendAsync(huge));
    }
}
