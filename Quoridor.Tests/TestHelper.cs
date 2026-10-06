using Quoridor.Core;

namespace Quoridor.Tests;

/// <summary>
/// 테스트를 게임 표기법으로 읽기 쉽게 쓰기 위한 도우미.
///   P("e5")   → 칸 좌표
///   W("e3h")  → 벽 (e3 기준 가로벽)
/// </summary>
internal static class TestHelper
{
    public static Position P(string notation) =>
        Position.TryParse(notation, out var p) ? p : throw new ArgumentException($"잘못된 좌표: {notation}");

    public static Wall W(string notation)
    {
        var anchor = P(notation[..2]);
        var orientation = notation[2] == 'h' ? WallOrientation.Horizontal : WallOrientation.Vertical;
        return new Wall(anchor.Row, anchor.Col, orientation);
    }

    /// <summary>표준 시작 상태 (1번 = e9 에서 위로, 2번 = e1 에서 아래로)</summary>
    public static Game NewGame() => Game.CreateTwoPlayer("A", "B");

    /// <summary>말 위치를 지정한 게임 (1번 차례로 시작)</summary>
    public static Game GameWith(string player1, string player2)
    {
        var game = NewGame();
        game.Players[0].Position = P(player1);
        game.Players[1].Position = P(player2);
        return game;
    }

    /// <summary>현재 차례인 플레이어가 갈 수 있는 칸이 정확히 expected 와 같은지 (예: "d9 e8 f9")</summary>
    public static void AssertMoves(Game game, string expected)
    {
        var expectedList = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Order();
        var actualList = game.GetValidMoves(game.CurrentPlayer).Select(p => p.ToString()).Order();
        Assert.Equal(expectedList, actualList);
    }
}
