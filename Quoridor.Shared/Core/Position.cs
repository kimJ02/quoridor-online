namespace Quoridor.Core;

/// <summary>
/// 보드 위의 칸 좌표. Row 0 이 화면 맨 위, Col 0 이 화면 맨 왼쪽.
/// 표기법은 열(a~i) + 행(1~9), 예: e1 = (Row 0, Col 4)
/// </summary>
public readonly record struct Position(int Row, int Col)
{
    public static readonly (int dRow, int dCol)[] Directions =
    {
        (-1, 0), // 위
        (1, 0),  // 아래
        (0, -1), // 왼쪽
        (0, 1),  // 오른쪽
    };

    public Position Offset((int dRow, int dCol) d) => new(Row + d.dRow, Col + d.dCol);

    public override string ToString() => $"{(char)('a' + Col)}{Row + 1}";

    /// <summary>"e5" 형태의 문자열을 좌표로 변환한다. 보드 밖 좌표(j1, a0 등)는 false.</summary>
    public static bool TryParse(string text, out Position position)
    {
        position = default;
        if (text.Length != 2) return false;

        int col = char.ToLower(text[0]) - 'a';
        int row = text[1] - '1';
        if (col < 0 || col >= Board.Size || row < 0 || row >= Board.Size) return false;

        position = new Position(row, col);
        return true;
    }
}
