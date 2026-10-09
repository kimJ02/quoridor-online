using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Tests;

public class DebugCommandTests
{
    [Theory]
    [InlineData("`")]
    [InlineData("  `  ")]
    public void 단일_백틱_입력은_디버그_차례_넘김이다(string input)
        => Assert.Equal(CommandType.DebugSkip, CommandParser.Parse(input).Type);

    [Theory]
    [InlineData("` 1")]
    [InlineData("` e3")]
    [InlineData("` `")]
    public void 추가_인자가_있으면_차례_넘김을_거절한다(string input)
        => Assert.Equal(CommandType.Invalid, CommandParser.Parse(input).Type);

    [Fact]
    public void 디버그가_켜진_내_차례에만_요청을_만들고_로컬_상태는_유지한다()
    {
        var game = NewGame();
        var before = game.ToSnapshot();

        Assert.True(ActionRequestFactory.TryCreate(game, 1, CommandParser.Parse("`"), out var request, out var error, true), error);
        Assert.IsType<DebugSkipRequest>(request);
        Assert.Equal(before.CurrentIndex, game.CurrentIndex);
        Assert.Equal(before.TurnCount, game.TurnCount);
        Assert.Empty(game.History);
    }

    [Fact]
    public void 일반_게임에서는_디버그_요청을_만들지_않는다()
    {
        Assert.False(ActionRequestFactory.TryCreate(NewGame(), 1, CommandParser.Parse("`"), out var request, out var error));
        Assert.Null(request);
        Assert.Equal("현재 사용할 수 없는 명령입니다.", error);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(99)]
    public void 다른_차례와_알_수_없는_플레이어는_거절한다(int actorId)
    {
        Assert.False(ActionRequestFactory.TryCreate(NewGame(), actorId, CommandParser.Parse("`"), out var request, out var error, true));
        Assert.Null(request);
        Assert.Contains("차례", error);
    }

    [Fact]
    public void 연결_종료된_차례는_접속한_팀원이_대행할_수_있다()
    {
        var game = NewGame();
        game.SetConnected(1, false);

        Assert.True(ActionRequestFactory.TryCreate(game, 3, CommandParser.Parse("`"), out var request, out var error, true), error);
        Assert.IsType<DebugSkipRequest>(request);
        Assert.Equal(1, game.CurrentPlayer.Id);
    }

    [Theory]
    [InlineData("a", false)]
    [InlineData("A", false)]
    [InlineData("a", true)]
    [InlineData("A", true)]
    public void 이전_a_입력은_디버그_여부와_무관하게_거절한다(string input, bool debugEnabled)
    {
        var command = CommandParser.Parse(input);
        Assert.Equal(CommandType.Invalid, command.Type);
        Assert.False(ActionRequestFactory.TryCreate(NewGame(), 1, command, out var request, out _, debugEnabled));
        Assert.Null(request);
    }

    private static Game NewGame() => Game.CreateTeamGame("A1", "B1", "A2", "B2");
}
