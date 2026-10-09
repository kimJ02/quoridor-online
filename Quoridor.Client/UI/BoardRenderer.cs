using Quoridor.Core;

namespace Quoridor.Client.UI;

/// <summary>
/// 보드의 어느 부분을 어떻게 그릴지에 대한 설정.
/// 기본값은 보드 전체. 도움말의 미니 보드처럼 일부만 그릴 때는 Row0/Col0/Rows/Cols 를 지정한다.
/// </summary>
public sealed record BoardView(
    Board Board,
    IReadOnlyList<Player> Players,
    ICollection<Position> Hints,
    Rgb HintColor,
    Wall? LastWall,
    int Row0 = 0,
    int Col0 = 0,
    int Rows = Board.Size,
    int Cols = Board.Size,
    bool GoalBorders = true,
    Position? WallCenter = null, IReadOnlyCollection<Position>? RandomBoxes = null,
    Wall? PreviewWall = null, bool PreviewValid = true, Rgb? PreviewColor = null);

/// <summary>
/// 보드를 Canvas 에 그린다.
///
/// 보드 구조 (문자 단위)
///   칸    : 가로 5 x 세로 2
///   홈    : 칸 사이의 어두운 틈 (가로 2 / 세로 1). 벽은 이 홈에 끼워진다
///   테두리: 각 플레이어의 목표 변은 그 플레이어 색으로 칠한다
///   라벨  : 위쪽에 열(a~i), 왼쪽에 행(1~9)
/// </summary>
public static class BoardRenderer
{
    private const int CellW = 5, CellH = 2;
    private const int GapW = 2, GapH = 1;
    private const int BorderW = 2, BorderH = 1;
    private const int LabelW = 4, LabelH = 1;

    public static Canvas Draw(BoardView v)
    {
        int w = RegionWidth(v.Cols), h = RegionHeight(v.Rows);
        var cv = new Canvas(LabelW + w, LabelH + h);
        int ox = LabelW, oy = LabelH; // 보드 왼쪽 위 (라벨 공간 다음)

        int CellX(int col) => ox + BorderW + (col - v.Col0) * (CellW + GapW);
        int CellY(int row) => oy + BorderH + (row - v.Row0) * (CellH + GapH);
        bool InView(Position p) =>
            p.Row >= v.Row0 && p.Row < v.Row0 + v.Rows && p.Col >= v.Col0 && p.Col < v.Col0 + v.Cols;

        // 1) 테두리 + 홈(바닥)
        cv.Fill(ox, oy, w, h, Theme.Frame);
        cv.Fill(ox + BorderW, oy + BorderH, w - 2 * BorderW, h - 2 * BorderH, Theme.Groove);

        // 2) 목표 변 표시
        if (v.GoalBorders)
        {
            foreach (var p in v.Players)
            {
                var c = Theme.Frame.Blend(Theme.Of(p), 0.75);
                switch (p.Goal)
                {
                    case GoalSide.Top: cv.Fill(ox + BorderW, oy, w - 2 * BorderW, BorderH, c); break;
                    case GoalSide.Bottom: cv.Fill(ox + BorderW, oy + h - BorderH, w - 2 * BorderW, BorderH, c); break;
                    case GoalSide.Left: cv.Fill(ox, oy + BorderH, BorderW, h - 2 * BorderH, c); break;
                    case GoalSide.Right: cv.Fill(ox + w - BorderW, oy + BorderH, BorderW, h - 2 * BorderH, c); break;
                }
            }
        }

        // 3) 칸 (체크무늬로 구분)
        for (int r = v.Row0; r < v.Row0 + v.Rows; r++)
        for (int c = v.Col0; c < v.Col0 + v.Cols; c++)
            cv.Fill(CellX(c), CellY(r), CellW, CellH, CellColor(new Position(r, c)));


        // 4) 이동 가능한 칸 : 반투명한 "유령 말"
        foreach (var hint in v.Hints.Where(InView))
            cv.Fill(CellX(hint.Col) + 1, CellY(hint.Row), CellW - 2, CellH,
                    CellColor(hint).Blend(v.HintColor, 0.4));

        // 이동 강조가 글자를 지우므로 박스 표시는 강조 배경 위에 그린다.
        foreach (var box in (v.RandomBoxes ?? Array.Empty<Position>()).Where(InView))
        {
            cv.Text(CellX(box.Col) + 2, CellY(box.Row), "?", Theme.Accent, bold: true);
        }
        // 5) 벽 : 홈에 끼워진 막대
        foreach (var wall in v.Board.Walls)
        {
            bool visible = wall.Row >= v.Row0 && wall.Row + 1 < v.Row0 + v.Rows
                        && wall.Col >= v.Col0 && wall.Col + 1 < v.Col0 + v.Cols;
            if (!visible) continue;

            var color = wall == v.LastWall ? Theme.WallLast : Theme.Wall;
            if (wall.Orientation == WallOrientation.Horizontal)
                cv.Fill(CellX(wall.Col), CellY(wall.Row) + CellH, 2 * CellW + GapW, GapH, color);
            else
                cv.Fill(CellX(wall.Col) + CellW, CellY(wall.Row), GapW, 2 * CellH + GapH, color);
        }

        if (v.PreviewWall is { } previewWall)
        {
            var color = v.PreviewValid ? (v.PreviewColor ?? Theme.WallLast) : Theme.Error;
            bool horizontal = previewWall.Orientation == WallOrientation.Horizontal;
            int x = CellX(previewWall.Col) + (horizontal ? 0 : CellW);
            int y = CellY(previewWall.Row) + (horizontal ? CellH : 0);
            int right = x + (horizontal ? 2 * CellW + GapW : GapW);
            int bottom = y + (horizontal ? GapH : 2 * CellH + GapH);
            // 부분 보드의 라벨과 테두리를 덮지 않도록 보드 내부에서만 그린다.
            x = Math.Max(x, ox + BorderW);
            y = Math.Max(y, oy + BorderH);
            right = Math.Min(right, ox + w - BorderW);
            bottom = Math.Min(bottom, oy + h - BorderH);
            if (right > x && bottom > y)
                cv.Fill(x, y, right - x, bottom - y, color);
        }
        // 5-1) 벽의 중심 표시 (도움말 그림용): 기준 칸의 오른쪽 아래 교차점
        if (v.WallCenter is { } center && InView(center))
            cv.Fill(CellX(center.Col) + CellW, CellY(center.Row) + CellH, GapW, GapH, Theme.Text);

        // 6) 말 : 위는 밝게, 아래는 어둡게 칠해 입체감
        foreach (var p in v.Players.Where(p => !p.Finished && InView(p.Position)))
        {
            var pc = Theme.Of(p);
            int x = CellX(p.Position.Col) + 1, y = CellY(p.Position.Row);
            cv.Fill(x, y, CellW - 2, 1, pc);
            cv.Fill(x, y + 1, CellW - 2, 1, pc.Blend(Theme.PawnText, 0.3));
            cv.Text(x + 1, y, p.Symbol.ToString(), Theme.PawnText, bold: true);
        }

        // 7) 좌표 라벨
        for (int c = v.Col0; c < v.Col0 + v.Cols; c++)
            cv.Text(CellX(c) + CellW / 2, oy - 1, ((char)('a' + c)).ToString(), Theme.Label, bold: true);
        for (int r = v.Row0; r < v.Row0 + v.Rows; r++)
            cv.Text(ox - 3, CellY(r), (r + 1).ToString().PadLeft(2), Theme.Label, bold: true);

        return cv;
    }

    private static int RegionWidth(int cols) => 2 * BorderW + cols * CellW + (cols - 1) * GapW;
    private static int RegionHeight(int rows) => 2 * BorderH + rows * CellH + (rows - 1) * GapH;

    private static Rgb CellColor(Position p) => (p.Row + p.Col) % 2 == 0 ? Theme.CellA : Theme.CellB;
}
