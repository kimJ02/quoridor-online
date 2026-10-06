namespace Quoridor.Core;

public enum WallOrientation
{
    Horizontal,
    Vertical,
}

/// <summary>
/// 벽은 2칸 길이이며, 기준 칸(Row, Col)을 왼쪽 위로 하는 2x2 칸 묶음의 중앙 교차점에 놓인다.
///  - Horizontal: (Row, Col),(Row, Col+1) 의 "아래쪽" 을 막는다.
///  - Vertical  : (Row, Col),(Row+1, Col) 의 "오른쪽" 을 막는다.
/// 기준 칸 범위: Row 0~7, Col 0~7 (표기 a1 ~ h8)
/// </summary>
public readonly record struct Wall(int Row, int Col, WallOrientation Orientation)
{
    public override string ToString() =>
        $"{new Position(Row, Col)}{(Orientation == WallOrientation.Horizontal ? 'h' : 'v')}";
}
