using Quoridor.Core;

namespace Quoridor.Client.UI;

/// <summary>확정 전 벽 위치와 현재 게임에서의 설치 가능 여부를 관리한다.</summary>
public sealed class WallPreview
{
    public Wall Wall { get; private set; }

    public WallPreview(Wall wall) => Wall = wall;

    public string Description
    {
        get
        {
            var first = new Position(Wall.Row, Wall.Col);
            bool horizontal = Wall.Orientation == WallOrientation.Horizontal;
            var second = horizontal ? new Position(Wall.Row, Wall.Col + 1) : new Position(Wall.Row + 1, Wall.Col);
            return $"{(horizontal ? "가로" : "세로")} {first}: {first}·{second} {(horizontal ? "아래" : "오른쪽")}";
        }
    }

    public void HandleKey(ConsoleKey key)
    {
        int row = Wall.Row;
        int col = Wall.Col;
        switch (key)
        {
            case ConsoleKey.W: row--; break;
            case ConsoleKey.S: row++; break;
            case ConsoleKey.A: col--; break;
            case ConsoleKey.D: col++; break;
            case ConsoleKey.R:
                Wall = Wall with { Orientation = Wall.Orientation == WallOrientation.Horizontal
                    ? WallOrientation.Vertical : WallOrientation.Horizontal };
                return;
            default: return;
        }
        Wall = Wall with
        {
            Row = Math.Clamp(row, 0, Board.WallGridSize - 1),
            Col = Math.Clamp(col, 0, Board.WallGridSize - 1),
        };
    }

    public bool CanConfirm(Game game, int playerId, out string error)
    {
        if (!game.CanAct(playerId))
        {
            error = "현재 차례에 벽을 설치할 수 없습니다.";
            return false;
        }
        // 실제 설치 규칙을 복사본에서 실행하여 미리보기로 자원이나 차례가 바뀌지 않게 한다.
        var candidate = Game.FromSnapshot(game.ToSnapshot());
        return candidate.TryPlaceWall(Wall, out error);
    }
}
