using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

/// <summary>Board: 벽이 어느 길을 막는지, 목표까지 길이 있는지</summary>
public class BoardTests
{
    [Fact]
    public void 가로벽은_두_칸_폭으로_위아래_이동을_막는다()
    {
        var board = new Board();
        board.AddWall(W("e3h")); // e3, f3 의 아래쪽

        Assert.True(board.IsBlocked(P("e3"), P("e4")));
        Assert.True(board.IsBlocked(P("e4"), P("e3"))); // 반대 방향도 막힘
        Assert.True(board.IsBlocked(P("f3"), P("f4")));

        Assert.False(board.IsBlocked(P("d3"), P("d4"))); // 벽 왼쪽 바깥
        Assert.False(board.IsBlocked(P("g3"), P("g4"))); // 벽 오른쪽 바깥
        Assert.False(board.IsBlocked(P("e3"), P("f3"))); // 좌우 이동은 상관없음
    }

    [Fact]
    public void 세로벽은_두_칸_높이로_좌우_이동을_막는다()
    {
        var board = new Board();
        board.AddWall(W("e3v")); // e3, e4 의 오른쪽

        Assert.True(board.IsBlocked(P("e3"), P("f3")));
        Assert.True(board.IsBlocked(P("f3"), P("e3")));
        Assert.True(board.IsBlocked(P("e4"), P("f4")));

        Assert.False(board.IsBlocked(P("e2"), P("f2")));
        Assert.False(board.IsBlocked(P("e5"), P("f5")));
        Assert.False(board.IsBlocked(P("e3"), P("e4"))); // 위아래 이동은 상관없음
    }

    [Fact]
    public void 벽이_없으면_목표까지_길이_있다()
    {
        var board = new Board();
        Assert.True(board.HasPathToGoal(P("e9"), p => p.Row == 0));
    }

    [Fact]
    public void 벽으로_둘러싸이면_목표까지_길이_없다()
    {
        var board = new Board();
        // 1행 a~h 의 아래를 가로벽 4개로 막고, h1|i1 사이를 세로벽으로 막는다
        foreach (var w in new[] { "a1h", "c1h", "e1h", "g1h", "h1v" })
            board.AddWall(W(w));

        Assert.False(board.HasPathToGoal(P("e1"), p => p.Row == Board.Size - 1)); // 갇힘
        Assert.True(board.HasPathToGoal(P("i1"), p => p.Row == Board.Size - 1));  // i열은 열려 있음
    }
}
