using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public sealed class WallPreviewInputTests
{
    [Theory]
    [InlineData("벽설치", "d4h")]
    [InlineData("wall", "d4h")]
    [InlineData("벽 e3 가로", "e3h")]
    public async Task 벽_명령은_미리보기만_열고_즉시_설치하지_않는다(string input, string expected)
    {
        using var peer = await PreviewPeer.CreateAsync();
        await peer.InputAsync(input);
        Assert.Equal(W(expected), Assert.IsType<WallPreview>(peer.Preview).Wall);
        Assert.Empty(peer.Game.Board.Walls);
        Assert.Equal(10, peer.Game.GetTeam(TeamId.A).WallsLeft);
        await peer.AssertNoPacketAsync();
    }

    [Fact]
    public async Task 키_이동과_회전은_즉시_반영되고_확정_요청은_한번만_보낸다()
    {
        using var peer = await PreviewPeer.CreateAsync();
        await peer.InputAsync("벽 e3 가로");
        await peer.KeyAsync(ConsoleKey.W);
        await peer.KeyAsync(ConsoleKey.R);
        Assert.Equal(W("e2v"), Assert.IsType<WallPreview>(peer.Preview).Wall);
        await peer.AssertNoPacketAsync();
        await peer.KeyAsync(ConsoleKey.Enter);
        Assert.Equal(W("e2v"), (await peer.ReceiveWallAsync()).Wall);
        Assert.True(peer.Pending);
        await peer.KeyAsync(ConsoleKey.Enter);
        await peer.InputAsync("");
        await peer.AssertNoPacketAsync();
        Assert.Empty(peer.Game.Board.Walls);
    }

    [Fact]
    public async Task 취소하면_미리보기가_닫히고_설치_요청을_보내지_않는다()
    {
        using var peer = await PreviewPeer.CreateAsync();
        await peer.InputAsync("벽 e3 가로");
        await peer.KeyAsync(ConsoleKey.Escape);
        Assert.Null(peer.Preview);
        Assert.False(peer.Pending);
        await peer.KeyAsync(ConsoleKey.Enter);
        await peer.AssertNoPacketAsync();
    }

    [Fact]
    public async Task 설치할_수_없는_벽은_Enter를_눌러도_미리보기를_유지한다()
    {
        using var peer = await PreviewPeer.CreateAsync();
        peer.Game.Board.AddWall(W("e3h"));
        await peer.InputAsync("벽 e3 가로");
        await peer.KeyAsync(ConsoleKey.Enter);
        Assert.NotNull(peer.Preview);
        Assert.False(peer.Pending);
        Assert.NotEmpty(peer.Error!);
        await peer.AssertNoPacketAsync();
    }

    [Fact]
    public async Task 차례가_바뀐_상태를_받으면_미리보기를_닫는다()
    {
        using var peer = await PreviewPeer.CreateAsync();
        await peer.InputAsync("벽 e3 가로");
        var next = Game.FromSnapshot(peer.Game.ToSnapshot());
        Assert.True(next.TryDebugSkipTurn(out _));
        peer.Packet(new StateUpdate(next.ToSnapshot()));
        Assert.Null(peer.Preview);
        Assert.False(peer.Pending);
        await peer.KeyAsync(ConsoleKey.Enter);
        await peer.AssertNoPacketAsync();
    }

    [Fact]
    public async Task 서버_거절_뒤에는_벽을_다시_옮겨_확정할_수_있다()
    {
        using var peer = await PreviewPeer.CreateAsync();
        await peer.InputAsync("벽 e3 가로");
        await peer.KeyAsync(ConsoleKey.Enter);
        Assert.Equal(W("e3h"), (await peer.ReceiveWallAsync()).Wall);
        peer.Packet(new ErrorNotice("다른 벽과 겹칩니다."));
        Assert.False(peer.Pending);
        Assert.NotNull(peer.Preview);
        await peer.KeyAsync(ConsoleKey.D);
        await peer.KeyAsync(ConsoleKey.Enter);
        Assert.Equal(W("f3h"), (await peer.ReceiveWallAsync()).Wall);
    }

    private sealed class PreviewPeer : IDisposable
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly TcpClient _sender;
        private readonly TcpClient _receiver;
        private readonly PacketStream _sendStream;
        private readonly PacketStream _receiveStream;
        private readonly OnlineGame _online;
        public Game Game { get; }
        public WallPreview? Preview => (WallPreview?)ReadField("_wallPreview");
        public bool Pending => (bool)ReadField("_wallPending")!;
        public string? Error => (string?)ReadField("_error");

        private PreviewPeer(TcpClient sender, TcpClient receiver)
        {
            _sender = sender;
            _receiver = receiver;
            _sendStream = new PacketStream(sender.GetStream());
            _receiveStream = new PacketStream(receiver.GetStream());
            var constructor = Assert.Single(typeof(OnlineGame).GetConstructors(PrivateInstance));
            _online = (OnlineGame)constructor.Invoke(new object?[]
            {
                _sendStream, "테스트 서버", null, "127.0.0.1", 0, "미리보기", null, null, null,
            });
            Game = Quoridor.Core.Game.CreateTeamGame("A1", "B1", "A2", "B2");
            typeof(OnlineGame).GetField("_game", PrivateInstance)!.SetValue(_online, Game);
            typeof(OnlineGame).GetField("_myId", PrivateInstance)!.SetValue(_online, 1);
        }

        public static async Task<PreviewPeer> CreateAsync()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var sender = new TcpClient { NoDelay = true };
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var accepted = listener.AcceptTcpClientAsync(timeout.Token);
                await sender.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port, timeout.Token);
                return new PreviewPeer(sender, await accepted);
            }
            catch
            {
                sender.Dispose();
                throw;
            }
            finally { listener.Stop(); }
        }

        public async Task InputAsync(string line)
            => await (Task<bool>)Method("HandleInputAsync").Invoke(_online, new object?[] { line })!;

        public async Task KeyAsync(ConsoleKey key)
            => await (Task<bool>)Method("HandleKeyAsync").Invoke(_online, new object[]
            {
                new ConsoleKeyInfo((char)key, key, false, false, false),
            })!;

        public void Packet(Packet packet) => Method("HandlePacket").Invoke(_online, new object[] { packet });

        public async Task<PlaceWallRequest> ReceiveWallAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            return Assert.IsType<PlaceWallRequest>(await _receiveStream.ReceiveAsync(timeout.Token));
        }

        public async Task AssertNoPacketAsync()
        {
            Assert.False(_receiver.GetStream().DataAvailable);
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(80));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                var received = await _receiveStream.ReceiveAsync(timeout.Token);
                Assert.Fail($"확정 전 전송된 패킷: {received}");
            });
        }

        private object? ReadField(string name) => typeof(OnlineGame).GetField(name, PrivateInstance)!.GetValue(_online);
        private static MethodInfo Method(string name) => typeof(OnlineGame).GetMethod(name, PrivateInstance)!;

        public void Dispose()
        {
            ((AutoResetEvent)ReadField("_inputHandled")!).Dispose();
            ((CancellationTokenSource)ReadField("_cts")!).Dispose();
            _sendStream.Dispose();
            _receiveStream.Dispose();
            _sender.Dispose();
            _receiver.Dispose();
        }
    }
}
