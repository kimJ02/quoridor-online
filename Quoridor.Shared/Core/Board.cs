namespace Quoridor.Core;

/// <summary>9x9 보드와 벽 상태. 말(폰)의 위치는 Game 이 관리한다.</summary>
public class Board
{
    public const int Size = 9;
    public const int WallGridSize = Size - 1; // 벽 기준 칸은 0~7

    private readonly HashSet<Wall> _walls = new();

    public IReadOnlyCollection<Wall> Walls => _walls;

    public static bool IsInside(Position p) =>
        p.Row >= 0 && p.Row < Size && p.Col >= 0 && p.Col < Size;

    public bool HasWall(int row, int col, WallOrientation o) => _walls.Contains(new Wall(row, col, o));

    /// <summary>인접한 두 칸 사이가 벽으로 막혀 있는지 검사한다.</summary>
    public bool IsBlocked(Position from, Position to)
    {
        int dRow = to.Row - from.Row;
        int dCol = to.Col - from.Col;

        // 위/아래 이동은 가로벽, 좌/우 이동은 세로벽이 막는다.
        if (dRow != 0)
        {
            int upperRow = Math.Min(from.Row, to.Row);
            return HasWall(upperRow, from.Col, WallOrientation.Horizontal)
                || HasWall(upperRow, from.Col - 1, WallOrientation.Horizontal);
        }

        int leftCol = Math.Min(from.Col, to.Col);
        return HasWall(from.Row, leftCol, WallOrientation.Vertical)
            || HasWall(from.Row - 1, leftCol, WallOrientation.Vertical);
    }

    /// <summary>
    /// 벽의 위치만 놓고 본 기하학적 유효성 검사 (범위/겹침/교차).
    /// 경로 차단 여부는 Game 에서 검사한다. 문제가 없으면 null 반환.
    /// </summary>
    public string? CheckWallGeometry(Wall w)
    {
        // 네트워크로 받은 값은 enum 범위 밖일 수 있다 (예: Orientation = 5)
        if (!Enum.IsDefined(w.Orientation))
            return "벽 방향이 올바르지 않습니다.";

        if (w.Row < 0 || w.Row >= WallGridSize || w.Col < 0 || w.Col >= WallGridSize)
            return $"벽 기준 칸은 a1 ~ {(char)('a' + WallGridSize - 1)}{WallGridSize} 범위여야 합니다.";

        if (_walls.Contains(w))
            return "이미 같은 자리에 벽이 있습니다.";

        // 같은 중심(기준 칸의 오른쪽 아래 모서리)을 쓰는 반대 방향 벽 → 십자 모양
        var crossing = w with
        {
            Orientation = w.Orientation == WallOrientation.Horizontal
                ? WallOrientation.Vertical
                : WallOrientation.Horizontal,
        };
        if (_walls.Contains(crossing))
            return $"다른 벽과 십자로 교차합니다. ({w} 와 {crossing} 는 중심이 같음)";

        // 같은 방향으로 한 칸 옆(가로벽은 좌우, 세로벽은 위아래)의 벽 → 반 칸 겹침
        var neighbors = w.Orientation == WallOrientation.Horizontal
            ? new[] { w with { Col = w.Col - 1 }, w with { Col = w.Col + 1 } }
            : new[] { w with { Row = w.Row - 1 }, w with { Row = w.Row + 1 } };
        foreach (var n in neighbors)
        {
            if (_walls.Contains(n))
                return $"다른 벽과 겹칩니다. ({n} 와 반 칸 겹침)";
        }

        return null;
    }

    public void AddWall(Wall w) => _walls.Add(w);

    public void RemoveWall(Wall w) => _walls.Remove(w);

    /// <summary>BFS 로 start 에서 목표 지점까지 갈 수 있는지 확인한다. (다른 말은 무시)</summary>
    public bool HasPathToGoal(Position start, Func<Position, bool> isGoal)
    {
        var visited = new bool[Size, Size];
        var queue = new Queue<Position>();
        queue.Enqueue(start);
        visited[start.Row, start.Col] = true;

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (isGoal(cur)) return true;

            foreach (var d in Position.Directions)
            {
                var next = cur.Offset(d);
                if (!IsInside(next) || visited[next.Row, next.Col] || IsBlocked(cur, next))
                    continue;
                visited[next.Row, next.Col] = true;
                queue.Enqueue(next);
            }
        }
        return false;
    }
}
