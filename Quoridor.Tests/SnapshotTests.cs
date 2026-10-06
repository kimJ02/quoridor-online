using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

/// <summary>서버 → 클라이언트 동기화: 스냅샷으로 만들었다가 복원해도 상태가 같아야 한다</summary>
public class SnapshotTests
{
    [Fact]
    public void 스냅샷으로_복원하면_진행_상태가_그대로다()
    {
        var game = NewGame();
        game.TryMove(P("e8"), out _);       // 1번 이동
        game.TryPlaceWall(W("e7h"), out _); // 2번 벽
        game.TryMove(P("d8"), out _);       // 1번 이동

        var copy = Game.FromSnapshot(game.ToSnapshot());

        Assert.Equal(game.CurrentPlayer.Id, copy.CurrentPlayer.Id);
        Assert.Equal(game.TurnCount, copy.TurnCount);
        Assert.Equal(game.LastWall, copy.LastWall);
        Assert.Equal(Sorted(game.Board.Walls), Sorted(copy.Board.Walls));
        for (int i = 0; i < game.Players.Count; i++)
        {
            Assert.Equal(game.Players[i].Name, copy.Players[i].Name);
            Assert.Equal(game.Players[i].Position, copy.Players[i].Position);
            Assert.Equal(game.Players[i].WallsLeft, copy.Players[i].WallsLeft);
            Assert.Equal(game.Players[i].Goal, copy.Players[i].Goal);
        }
        Assert.Equal(game.History.Select(h => h.Text), copy.History.Select(h => h.Text));
    }

    [Fact]
    public void 복원한_게임에서도_이동_가능한_칸이_같다()
    {
        var game = GameWith("e5", "e4");
        game.Board.AddWall(W("e3h"));

        var copy = Game.FromSnapshot(game.ToSnapshot());

        Assert.Equal(Sorted(game.GetValidMoves(game.CurrentPlayer)),
                     Sorted(copy.GetValidMoves(copy.CurrentPlayer)));
    }

    /// <summary>순서 상관없이 비교하기 위해 표기법 문자열로 정렬 ("e3h", "e5" ...)</summary>
    private static IEnumerable<string> Sorted<T>(IEnumerable<T> items) =>
        items.Select(x => x!.ToString()!).Order();

    [Fact]
    public void 승자도_복원된다()
    {
        var game = GameWith("e2", "a5");
        game.TryMove(P("e1"), out _);

        var copy = Game.FromSnapshot(game.ToSnapshot());

        Assert.NotNull(copy.Winner);
        Assert.Equal(1, copy.Winner!.Id);
    }
}
