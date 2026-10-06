using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

/// <summary>말 이동 규칙: 기본 이동, 벽, 점프, 대각선, 승리</summary>
public class MoveRuleTests
{
    [Fact]
    public void 시작_위치에서는_위_왼쪽_오른쪽으로_갈_수_있다()
    {
        AssertMoves(NewGame(), "d9 e8 f9");
    }

    [Fact]
    public void 한_번에_두_칸은_갈_수_없다()
    {
        var game = NewGame();

        Assert.False(game.TryMove(P("e7"), out var error));
        Assert.NotEmpty(error);
        Assert.Equal(P("e9"), game.Players[0].Position);
    }

    [Fact]
    public void 보드_밖으로는_갈_수_없다()
    {
        var game = NewGame();
        Assert.False(game.TryMove(new Position(Board.Size, 4), out _));
        Assert.False(game.TryMove(new Position(-1, 4), out _));
    }

    [Fact]
    public void 벽이_있는_쪽으로는_갈_수_없다()
    {
        var game = NewGame();
        game.Board.AddWall(W("e8h")); // e8 과 e9 사이

        AssertMoves(game, "d9 f9");
    }

    [Fact]
    public void 이동하면_차례가_넘어가고_기록이_남는다()
    {
        var game = NewGame();

        Assert.True(game.TryMove(P("e8"), out _));

        Assert.Equal(2, game.CurrentPlayer.Id);
        Assert.Equal(2, game.TurnCount);
        Assert.Contains("e9 -> e8", game.History.Last().Text);
    }

    [Fact]
    public void 상대_말이_바로_앞에_있으면_뛰어넘는다()
    {
        var game = GameWith("e5", "e4");

        AssertMoves(game, "e3 d5 f5 e6"); // e4(상대 칸)는 안 되고 e3 으로 점프
    }

    [Fact]
    public void 뛰어넘을_자리가_벽으로_막혀_있으면_대각선으로_간다()
    {
        var game = GameWith("e5", "e4");
        game.Board.AddWall(W("e3h")); // 상대 말 뒤(e3)가 막힘

        AssertMoves(game, "d4 f4 d5 f5 e6");
    }

    [Fact]
    public void 뛰어넘을_자리가_보드_끝이면_대각선으로_간다()
    {
        var game = GameWith("e2", "e1");

        AssertMoves(game, "d1 f1 d2 f2 e3");
    }

    [Fact]
    public void 대각선_쪽에_벽이_있으면_그쪽으로는_못_간다()
    {
        var game = GameWith("e5", "e4");
        game.Board.AddWall(W("e3h")); // 점프 막힘 → 대각선
        game.Board.AddWall(W("e4v")); // e4|f4, e5|f5 사이 막힘 → 오른쪽 대각선 불가

        AssertMoves(game, "d4 d5 e6");
    }

    [Fact]
    public void 목표_줄에_도착하면_승리한다()
    {
        var game = GameWith("e2", "a5");

        Assert.True(game.TryMove(P("e1"), out _));

        Assert.Same(game.Players[0], game.Winner);
    }

    [Fact]
    public void 게임이_끝난_뒤에는_아무_행동도_할_수_없다()
    {
        var game = GameWith("e2", "a5");
        game.TryMove(P("e1"), out _);

        Assert.False(game.TryMove(P("e2"), out var moveError));
        Assert.False(game.TryPlaceWall(W("a1h"), out var wallError));
        Assert.Equal("이미 끝난 게임입니다.", moveError);
        Assert.Equal("이미 끝난 게임입니다.", wallError);
    }

    [Fact]
    public void 연결이_끊기면_남은_사람이_승리한다()
    {
        var game = NewGame();

        game.EndByForfeit(game.Players[1]);

        Assert.Same(game.Players[1], game.Winner);
    }
}
