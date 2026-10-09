using System.Text.Json;
using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Tests;

public class DebugSpawnItemCommandTests
{
    [Theory]
    [InlineData("`1", ItemKind.Diagonal)]
    [InlineData("`2", ItemKind.DoubleMove)]
    [InlineData("`3", ItemKind.IgnoreWall)]
    [InlineData("`4", ItemKind.AddWalls)]
    [InlineData("`5", ItemKind.RecoverWall)]
    [InlineData("  `1  ", ItemKind.Diagonal)]
    public void 붙여쓴_숫자는_정해진_아이템으로_변환한다(string input, ItemKind expected)
    {
        var command = CommandParser.Parse(input);
        Assert.Equal(CommandType.DebugSpawnItem, command.Type);
        Assert.Equal(expected, command.Item);
    }

    [Theory]
    [InlineData("`0")]
    [InlineData("`6")]
    [InlineData("` 1")]
    [InlineData("`1 e3")]
    [InlineData("`11")]
    [InlineData("`1 `2")]
    public void 범위밖_숫자와_추가인자는_거절한다(string input)
        => Assert.Equal(CommandType.Invalid, CommandParser.Parse(input).Type);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void 모든_접속자는_현재_차례와_무관하게_주입요청을_만들고_로컬상태는_유지한다(int actorId)
    {
        var game = NewGame();
        game.GetTeam(TeamId.A).Inventory.Add(ItemKind.AddWalls);
        game.GetTeam(TeamId.A).Inventory.Add(ItemKind.RecoverWall);
        game.GetTeam(TeamId.B).ActiveEffect = ItemKind.DoubleMove;
        string before = JsonSerializer.Serialize(game.ToSnapshot());

        Assert.True(ActionRequestFactory.TryCreate(game, actorId, CommandParser.Parse("`3"),
            out var request, out var error, true), error);
        Assert.Equal(ItemKind.IgnoreWall, Assert.IsType<DebugSpawnItemRequest>(request).Item);
        Assert.Equal(before, JsonSerializer.Serialize(game.ToSnapshot()));
    }

    [Fact]
    public void 일반서버에서는_주입요청을_거절한다()
    {
        Assert.False(ActionRequestFactory.TryCreate(NewGame(), 1, CommandParser.Parse("`1"),
            out var request, out var error));
        Assert.Null(request);
        Assert.Equal("현재 사용할 수 없는 명령입니다.", error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void 존재하지않는_접속자는_거절한다(int actorId)
    {
        Assert.False(ActionRequestFactory.TryCreate(NewGame(), actorId, CommandParser.Parse("`1"),
            out var request, out _, true));
        Assert.Null(request);
    }

    [Fact]
    public void 연결종료된_접속자는_거절한다()
    {
        var game = NewGame();
        game.SetConnected(2, false);
        Assert.False(ActionRequestFactory.TryCreate(game, 2, CommandParser.Parse("`1"), out var request, out _, true));
        Assert.Null(request);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((ItemKind)99)]
    public void 잘못된_아이템값을_직접전달해도_거절한다(ItemKind? item)
    {
        Assert.False(ActionRequestFactory.TryCreate(NewGame(), 1,
            new Command(CommandType.DebugSpawnItem, Item: item), out var request, out _, true));
        Assert.Null(request);
    }

    [Fact]
    public void 종료된_게임에서는_거절한다()
    {
        var game = NewGame();
        game.SetConnected(1, false);
        game.SetConnected(3, false);
        Assert.NotNull(game.Winner);
        Assert.False(ActionRequestFactory.TryCreate(game, 2, CommandParser.Parse("`1"), out var request, out _, true));
        Assert.Null(request);
    }

    [Fact]
    public void 단일말_게임에서는_거절한다()
    {
        var game = Game.CreateTwoPlayer("A", "B");
        Assert.False(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("`1"), out var request, out _, true));
        Assert.Null(request);
    }

    private static Game NewGame() => Game.CreateTeamGame("A1", "B1", "A2", "B2");
}
