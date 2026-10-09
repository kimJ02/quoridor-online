using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public sealed class WallRecoveryInputTests
{
    [Theory]
    [InlineData("아이템 1", 1)]
    [InlineData("아이템 2", 2)]
    public async Task 회수_아이템_번호는_선택만_열고_자원을_소모하지_않는다(string input, int slot)
    {
        using var peer = await RecoveryPeer.CreateAsync();
        if (slot == 2) peer.Game.GetTeam(TeamId.A).Inventory.Insert(0, ItemKind.Diagonal);
        peer.Game.Board.AddWall(W("d4h"));
        await peer.InputAsync(input);
        var preview = Assert.IsType<WallRecoveryPreview>(peer.Preview);
        Assert.Equal(slot, preview.ItemSlot);
        Assert.Equal(W("d4h"), preview.SelectedWall);
        Assert.Contains(ItemKind.RecoverWall, peer.Game.GetTeam(TeamId.A).Inventory);
        Assert.Equal(10, peer.Game.GetTeam(TeamId.A).WallsLeft);
        Assert.Equal(1, peer.Game.CurrentPlayer.Id);
        await peer.AssertNoPacketAsync();
    }

    [Theory]
    [InlineData(ConsoleKey.W, "d2h")]
    [InlineData(ConsoleKey.A, "b4h")]
    [InlineData(ConsoleKey.S, "d6h")]
    [InlineData(ConsoleKey.D, "f4h")]
    public async Task 방향키는_즉시_기존_벽을_선택하고_확정은_한번만_요청한다(ConsoleKey key, string expected)
    {
        using var peer = await RecoveryPeer.CreateAsync();
        peer.Game.Board.AddWall(W("d4h"));
        await peer.InputAsync("아이템 1");
        foreach (var wall in new[] { "d2h", "b4h", "d6h", "f4h" }) peer.Game.Board.AddWall(W(wall));
        peer.Packet(new StateUpdate(peer.Game.ToSnapshot()));
        await peer.KeyAsync(key);
        Assert.Equal(W(expected), Assert.IsType<WallRecoveryPreview>(peer.Preview).SelectedWall);
        await peer.AssertNoPacketAsync();
        await peer.KeyAsync(ConsoleKey.Enter);
        var request = await peer.ReceiveItemAsync();
        Assert.Equal(ItemKind.RecoverWall, request.Item);
        Assert.Equal(W(expected), request.TargetWall);
        Assert.True(peer.Pending);
        await peer.KeyAsync(ConsoleKey.Enter);
        await peer.InputAsync("");
        await peer.AssertNoPacketAsync();
        Assert.Equal(5, peer.Game.Board.Walls.Count);
        Assert.Contains(ItemKind.RecoverWall, peer.Game.GetTeam(TeamId.A).Inventory);
        Assert.False(peer.Game.GetTeam(TeamId.A).ItemUsedThisTurn);
    }

    [Fact]
    public async Task 취소하면_회수_요청과_아이템_소모없이_닫힌다()
    {
        using var peer = await RecoveryPeer.CreateAsync();
        peer.Game.Board.AddWall(W("d4h"));
        await peer.InputAsync("아이템 1");
        await peer.KeyAsync(ConsoleKey.Escape);
        Assert.Null(peer.Preview);
        Assert.False(peer.Pending);
        Assert.Contains(ItemKind.RecoverWall, peer.Game.GetTeam(TeamId.A).Inventory);
        await peer.KeyAsync(ConsoleKey.Enter);
        await peer.AssertNoPacketAsync();
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task 벽이_없거나_아이템을_사용할_수_없으면_선택을_열지_않는다(bool hasWall, bool used, bool active)
    {
        using var peer = await RecoveryPeer.CreateAsync();
        if (hasWall) peer.Game.Board.AddWall(W("d4h"));
        peer.Game.GetTeam(TeamId.A).ItemUsedThisTurn = used;
        if (active) peer.Game.GetTeam(TeamId.A).ActiveEffect = ItemKind.Diagonal;
        await peer.InputAsync("아이템 1");
        Assert.Null(peer.Preview);
        Assert.NotEmpty(peer.Error!);
        await peer.AssertNoPacketAsync();
    }

    [Fact]
    public async Task 차례가_바뀌면_회수_선택을_닫는다()
    {
        using var peer = await RecoveryPeer.CreateAsync();
        peer.Game.Board.AddWall(W("d4h"));
        await peer.InputAsync("아이템 1");
        var next = Game.FromSnapshot(peer.Game.ToSnapshot());
        Assert.True(next.TryDebugSkipTurn(out _));
        peer.Packet(new StateUpdate(next.ToSnapshot()));
        Assert.Null(peer.Preview);
        Assert.False(peer.Pending);
        await peer.KeyAsync(ConsoleKey.Enter);
        await peer.AssertNoPacketAsync();
    }

    [Fact]
    public async Task 선택된_벽이_없어지면_남은_벽으로_선택을_갱신한다()
    {
        using var peer = await RecoveryPeer.CreateAsync();
        peer.Game.Board.AddWall(W("d4h"));
        await peer.InputAsync("아이템 1");
        var next = Game.FromSnapshot(peer.Game.ToSnapshot());
        next.Board.RemoveWall(W("d4h"));
        next.Board.AddWall(W("f4h"));
        peer.Packet(new StateUpdate(next.ToSnapshot()));
        Assert.Equal(W("f4h"), Assert.IsType<WallRecoveryPreview>(peer.Preview).SelectedWall);
        await peer.KeyAsync(ConsoleKey.Enter);
        Assert.Equal(W("f4h"), (await peer.ReceiveItemAsync()).TargetWall);
    }

    [Fact]
    public async Task 서버가_거절하면_다른_벽을_골라_다시_확정할_수_있다()
    {
        using var peer = await RecoveryPeer.CreateAsync();
        peer.Game.Board.AddWall(W("d4h"));
        peer.Game.Board.AddWall(W("f4h"));
        await peer.InputAsync("아이템 1");
        await peer.KeyAsync(ConsoleKey.Enter);
        Assert.Equal(W("d4h"), (await peer.ReceiveItemAsync()).TargetWall);
        peer.Packet(new ErrorNotice("선택한 벽이 변경되었습니다."));
        Assert.False(peer.Pending);
        Assert.NotNull(peer.Preview);
        await peer.KeyAsync(ConsoleKey.D);
        await peer.KeyAsync(ConsoleKey.Enter);
        Assert.Equal(W("f4h"), (await peer.ReceiveItemAsync()).TargetWall);
    }

    [Fact]
    public async Task 좌표를_지정한_회수는_기존대로_바로_요청한다()
    {
        using var peer = await RecoveryPeer.CreateAsync();
        peer.Game.Board.AddWall(W("e3h"));
        await peer.InputAsync("아이템 1 e3 가로");
        Assert.Null(peer.Preview);
        var request = await peer.ReceiveItemAsync();
        Assert.Equal(ItemKind.RecoverWall, request.Item);
        Assert.Equal(W("e3h"), request.TargetWall);
    }

    [Fact]
    public async Task 다른_아이템은_벽_선택을_열지_않고_바로_요청한다()
    {
        using var peer = await RecoveryPeer.CreateAsync();
        peer.Game.GetTeam(TeamId.A).Inventory.Clear();
        peer.Game.GetTeam(TeamId.A).Inventory.Add(ItemKind.Diagonal);
        await peer.InputAsync("아이템 1");
        Assert.Null(peer.Preview);
        var request = await peer.ReceiveItemAsync();
        Assert.Equal(ItemKind.Diagonal, request.Item);
        Assert.Null(request.TargetWall);
    }

    private sealed class RecoveryPeer : IDisposable
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly TcpClient _sender;
        private readonly TcpClient _receiver;
        private readonly PacketStream _sendStream;
        private readonly PacketStream _receiveStream;
        private readonly OnlineGame _online;
        public Game Game { get; }
        public WallRecoveryPreview? Preview => (WallRecoveryPreview?)ReadField("_recoveryPreview");
        public bool Pending => (bool)ReadField("_wallPending")!;
        public string? Error => (string?)ReadField("_error");

        private RecoveryPeer(TcpClient sender, TcpClient receiver)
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
            Game.GetTeam(TeamId.A).Inventory.Add(ItemKind.RecoverWall);
            typeof(OnlineGame).GetField("_game", PrivateInstance)!.SetValue(_online, Game);
            typeof(OnlineGame).GetField("_myId", PrivateInstance)!.SetValue(_online, 1);
        }

        public static async Task<RecoveryPeer> CreateAsync()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var sender = new TcpClient { NoDelay = true };
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var accepted = listener.AcceptTcpClientAsync(timeout.Token);
                await sender.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port, timeout.Token);
                return new RecoveryPeer(sender, await accepted);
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

        public async Task<UseItemRequest> ReceiveItemAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            return Assert.IsType<UseItemRequest>(await _receiveStream.ReceiveAsync(timeout.Token));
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
