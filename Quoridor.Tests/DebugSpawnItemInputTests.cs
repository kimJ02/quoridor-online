using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Quoridor.Client.Net;
using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Tests;

public sealed class DebugSpawnItemInputTests
{
    [Theory]
    [InlineData("`1", ItemKind.Diagonal)]
    [InlineData("`2", ItemKind.DoubleMove)]
    [InlineData("`3", ItemKind.IgnoreWall)]
    [InlineData("`4", ItemKind.AddWalls)]
    [InlineData("`5", ItemKind.RecoverWall)]
    public async Task 다른_팀_차례에도_내_아이템_소환_요청을_보내고_로컬_상태는_유지한다(string input, ItemKind expected)
    {
        using var peer = await InputPeer.CreateAsync(debugEnabled: true);
        var game = peer.Game!;
        game.GetTeam(TeamId.B).Inventory.AddRange([ItemKind.AddWalls, ItemKind.DoubleMove]);
        var before = game.ToSnapshot();

        await peer.InputAsync(input);

        Assert.Equal(expected, (await peer.ReceiveSpawnAsync()).Item);
        Assert.Equal(before.CurrentIndex, game.CurrentIndex);
        Assert.Equal(before.TurnCount, game.TurnCount);
        Assert.Equal(new[] { ItemKind.AddWalls, ItemKind.DoubleMove }, game.GetTeam(TeamId.B).Inventory);
        Assert.Empty(game.GetTeam(TeamId.A).Inventory);
        Assert.Empty(game.History);
        Assert.Null(peer.Error);
        Assert.False(peer.HasPreview);
    }

    [Fact]
    public async Task 일반_서버에서는_숨은_명령을_전송하지_않는다()
    {
        using var peer = await InputPeer.CreateAsync(debugEnabled: false);
        await peer.InputAsync("`5");
        Assert.Equal("현재 사용할 수 없는 명령입니다.", peer.Error);
        Assert.Empty(peer.Game!.GetTeam(TeamId.B).Inventory);
        await peer.AssertNoPacketAsync();
    }

    [Fact]
    public async Task 게임_시작_전에는_아이템_소환을_전송하지_않는다()
    {
        using var peer = await InputPeer.CreateAsync(debugEnabled: true, gameStarted: false);
        await peer.InputAsync("`1");
        Assert.Contains("팀 배정", peer.Error!);
        Assert.False(peer.HasPreview);
        await peer.AssertNoPacketAsync();
    }

    private sealed class InputPeer : IDisposable
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly TcpClient _sender;
        private readonly TcpClient _receiver;
        private readonly PacketStream _sendStream;
        private readonly PacketStream _receiveStream;
        private readonly OnlineGame _online;
        public Game? Game { get; }
        public string? Error => (string?)ReadField("_error");
        public bool HasPreview => ReadField("_wallPreview") != null || ReadField("_recoveryPreview") != null;

        private InputPeer(TcpClient sender, TcpClient receiver, bool debugEnabled, bool gameStarted)
        {
            _sender = sender;
            _receiver = receiver;
            _sendStream = new PacketStream(sender.GetStream());
            _receiveStream = new PacketStream(receiver.GetStream());
            var constructor = Assert.Single(typeof(OnlineGame).GetConstructors(PrivateInstance));
            _online = (OnlineGame)constructor.Invoke(new object?[]
            {
                _sendStream, "테스트 서버", null, "127.0.0.1", 0, "아이템 소환", null, null, null,
            });
            Game = gameStarted ? Quoridor.Core.Game.CreateTeamGame("A1", "B1", "A2", "B2") : null;
            SetField("_game", Game);
            // 현재 차례는 A1이므로 B1 입력을 사용해 차례 제한과 팀 선택을 함께 검증한다.
            SetField("_myId", 2);
            SetField("_debugActionsEnabled", debugEnabled);
        }

        public static async Task<InputPeer> CreateAsync(bool debugEnabled, bool gameStarted = true)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var sender = new TcpClient { NoDelay = true };
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var accepted = listener.AcceptTcpClientAsync(timeout.Token);
                await sender.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port, timeout.Token);
                return new InputPeer(sender, await accepted, debugEnabled, gameStarted);
            }
            catch
            {
                sender.Dispose();
                throw;
            }
            finally { listener.Stop(); }
        }

        public async Task InputAsync(string line)
            => await (Task<bool>)typeof(OnlineGame).GetMethod("HandleInputAsync", PrivateInstance)!
                .Invoke(_online, new object?[] { line })!;

        public async Task<DebugSpawnItemRequest> ReceiveSpawnAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            return Assert.IsType<DebugSpawnItemRequest>(await _receiveStream.ReceiveAsync(timeout.Token));
        }

        public async Task AssertNoPacketAsync()
        {
            Assert.False(_receiver.GetStream().DataAvailable);
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(80));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                var received = await _receiveStream.ReceiveAsync(timeout.Token);
                Assert.Fail($"전송하면 안 되는 패킷: {received}");
            });
        }

        private object? ReadField(string name) => typeof(OnlineGame).GetField(name, PrivateInstance)!.GetValue(_online);
        private void SetField(string name, object? value) => typeof(OnlineGame).GetField(name, PrivateInstance)!.SetValue(_online, value);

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
