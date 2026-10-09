using System.Text.Json;
using System.Text.RegularExpressions;
using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public class SimpleActionTests
{
    private static Game NewGame() => Game.CreateTeamGame("A1", "B1", "A2", "B2");
    private static string State(Game game) => JsonSerializer.Serialize(game.ToSnapshot());

    [Theory]
    [InlineData(ItemKind.Diagonal)]
    [InlineData(ItemKind.DoubleMove)]
    [InlineData(ItemKind.IgnoreWall)]
    public void 기본_이동은_활성_효과를_쓰지_않는다(ItemKind item)
    {
        var game = NewGame();
        game.GetTeam(TeamId.A).ActiveEffect = item;
        string before = State(game);
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("이동 1 d8"), out var packet, out var error), error);
        Assert.False(Assert.IsType<MoveRequest>(packet).Special);
        Assert.Equal(before, State(game));
    }

    [Theory]
    [InlineData(ItemKind.Diagonal, "e8")]
    [InlineData(ItemKind.DoubleMove, "d7")]
    [InlineData(ItemKind.IgnoreWall, "d8")]
    public void 같은_이동_명령이_필요한_효과를_선택한다(ItemKind effect, string target)
    {
        var game = NewGame();
        game.GetTeam(TeamId.A).ActiveEffect = effect;
        if (effect == ItemKind.IgnoreWall) game.Board.AddWall(W("d8h"));
        string before = State(game);
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse($"이동 1 {target}"), out var packet, out var error), error);
        var request = Assert.IsType<MoveRequest>(packet);
        Assert.True(request.Special);
        Assert.Equal(before, State(game));
        Assert.True(game.TryMove(request.PawnId, request.Target, request.Special, out error), error);
        Assert.Null(game.GetTeam(TeamId.A).ActiveEffect);
    }

    [Fact]
    public void 기본_우회와_대각선_효과가_겹치면_기본을_우선한다()
    {
        var game = NewGame();
        game.Players[0].Position = P("e5");
        game.Players[1].Position = P("e4");
        game.Players[2].Position = P("e3");
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.Diagonal;
        Assert.Contains(P("d4"), game.GetValidMoves(game.Players[0]));
        Assert.Contains(P("d4"), game.GetSpecialMoves(game.Players[0]));
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("이동 1 d4"), out var packet, out _));
        Assert.False(Assert.IsType<MoveRequest>(packet).Special);
    }

    [Theory]
    [InlineData("이동 2 d2")]
    [InlineData("이동 1 d7")]
    [InlineData("특수 1 d8")]
    public void 잘못된_이동은_요청이나_상태_변경이_없다(string command)
    {
        var game = NewGame();
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.Diagonal;
        string before = State(game);
        Assert.False(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse(command), out var packet, out _));
        Assert.Null(packet);
        Assert.Equal(before, State(game));
    }

    [Fact]
    public void 완주한_말은_움직이지_못하지만_동료_말과_공용_아이템은_선택한다()
    {
        var game = NewGame();
        game.Players[0].Finished = true;
        game.GetTeam(TeamId.A).Inventory.Add(ItemKind.AddWalls);
        Assert.False(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("이동 1 d8"), out _, out _));
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("이동 3 f8"), out var move, out _));
        Assert.Equal(3, Assert.IsType<MoveRequest>(move).PawnId);
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("아이템 1"), out var item, out _));
        Assert.Equal(ItemKind.AddWalls, Assert.IsType<UseItemRequest>(item).Item);
    }

    [Fact]
    public void 아이템_번호는_현재_공용_인벤토리를_따라_재정렬된다()
    {
        var game = NewGame();
        var inventory = game.GetTeam(TeamId.A).Inventory;
        inventory.AddRange(new[] { ItemKind.Diagonal, ItemKind.AddWalls });
        var command = CommandParser.Parse("아이템 1");
        string before = State(game);
        Assert.True(ActionRequestFactory.TryCreate(game, 1, command, out var first, out _));
        Assert.Equal(ItemKind.Diagonal, Assert.IsType<UseItemRequest>(first).Item);
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("아이템 2"), out var second, out _));
        Assert.Equal(ItemKind.AddWalls, Assert.IsType<UseItemRequest>(second).Item);
        Assert.Equal(before, State(game));
        inventory.RemoveAt(0);
        Assert.True(ActionRequestFactory.TryCreate(game, 1, command, out var shifted, out _));
        Assert.Equal(ItemKind.AddWalls, Assert.IsType<UseItemRequest>(shifted).Item);
        Assert.False(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("아이템 2"), out _, out _));
    }

    [Fact]
    public void 회수_아이템만_벽_대상을_지정한다()
    {
        var game = NewGame();
        game.GetTeam(TeamId.A).Inventory.AddRange(new[] { ItemKind.RecoverWall, ItemKind.AddWalls });
        string before = State(game);
        Assert.False(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("아이템 1"), out _, out _));
        Assert.False(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("아이템 2 e3 가로"), out _, out _));
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("아이템 1 e3 가로"), out var packet, out _));
        Assert.Equal(W("e3h"), Assert.IsType<UseItemRequest>(packet).TargetWall);
        Assert.Equal(before, State(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void 빈_인벤토리와_잘못된_번호는_요청을_생성하지_않는다(int slot)
    {
        var game = NewGame();
        Assert.False(ActionRequestFactory.TryCreate(game, 1, new Command(CommandType.UseItem, ItemSlot: slot), out var packet, out _));
        Assert.Null(packet);
    }

    [Fact]
    public void 자기_차례가_아니면_팀_인벤토리도_선택하지_않는다()
    {
        var game = NewGame();
        game.GetTeam(TeamId.B).Inventory.Add(ItemKind.AddWalls);
        Assert.False(ActionRequestFactory.TryCreate(game, 2, CommandParser.Parse("아이템 1"), out _, out _));
        game.SetConnected(1, false);
        game.GetTeam(TeamId.A).Inventory.Add(ItemKind.Diagonal);
        Assert.True(ActionRequestFactory.TryCreate(game, 3, CommandParser.Parse("아이템 1"), out var packet, out _));
        Assert.Equal(ItemKind.Diagonal, Assert.IsType<UseItemRequest>(packet).Item);
    }

    [Fact]
    public void 이전_특수_명령도_효과_이동을_명시할_수_있다()
    {
        var game = NewGame();
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.Diagonal;
        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("특수 1 e8"), out var packet, out _));
        Assert.True(Assert.IsType<MoveRequest>(packet).Special);
    }
}
