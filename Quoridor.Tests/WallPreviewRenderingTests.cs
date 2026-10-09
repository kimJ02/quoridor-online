using System.Text.RegularExpressions;
using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

public class WallPreviewRenderingTests
{
    [Theory]
    [InlineData(WallOrientation.Horizontal, 12, 1)]
    [InlineData(WallOrientation.Vertical, 2, 5)]
    public void 미리보기는_두_칸_길이의_벽만_그리며_칸_배경을_유지한다(
        WallOrientation orientation, int width, int height)
    {
        var wall = new Wall(2, 4, orientation);
        var canvas = Draw(wall);
        int x = 6 + wall.Col * 7 + (orientation == WallOrientation.Horizontal ? 0 : 5);
        int y = 2 + wall.Row * 3 + (orientation == WallOrientation.Horizontal ? 2 : 0);
        for (int row = y; row < y + height; row++)
        for (int col = x; col < x + width; col++)
            Assert.Equal(Ansi.Bg(Theme.WallLast), BackgroundAt(canvas, col, row));

        AssertCellBackground(canvas, 34, 8, Theme.CellA);
        int secondX = orientation == WallOrientation.Horizontal ? 41 : 34;
        int secondY = orientation == WallOrientation.Horizontal ? 8 : 11;
        AssertCellBackground(canvas, secondX, secondY, Theme.CellB);
    }

    [Fact]
    public void 설치_불가능한_미리보기는_벽만_빨강으로_표시한다()
    {
        var canvas = Draw(new Wall(2, 4, WallOrientation.Horizontal), valid: false);
        Assert.Equal(Ansi.Bg(Theme.Error), BackgroundAt(canvas, 34, 10));
        AssertCellBackground(canvas, 34, 8, Theme.CellA);
        AssertCellBackground(canvas, 41, 8, Theme.CellB);
    }

    [Fact]
    public void 미리보기는_기존_이동_강조와_박스_기호를_유지한다()
    {
        var box = new Position(2, 4);
        var canvas = Draw(new Wall(2, 4, WallOrientation.Horizontal), boxes: new[] { box }, hints: new[] { box });
        Assert.Equal('?', Plain(canvas.Line(8))[36]);
        for (int y = 8; y < 10; y++)
        for (int x = 34; x < 39; x++)
        {
            var expected = x is >= 35 and <= 37 ? Theme.CellA.Blend(Theme.OfId(1), 0.4) : Theme.CellA;
            Assert.Equal(Ansi.Bg(expected), BackgroundAt(canvas, x, y));
        }
    }

    [Fact]
    public void 미리보기는_말을_덮거나_실제_벽을_추가하지_않는다()
    {
        var board = new Board();
        var player = new Player(1, "말", '1', new Position(2, 4), GoalSide.Top, 10);
        var canvas = BoardRenderer.Draw(new BoardView(board, new[] { player }, Array.Empty<Position>(),
            Theme.Accent, null, PreviewWall: new Wall(2, 4, WallOrientation.Horizontal)));
        Assert.Equal('1', Plain(canvas.Line(8))[36]);
        Assert.Equal(Ansi.Bg(Theme.Of(player)), BackgroundAt(canvas, 36, 8));
        Assert.Empty(board.Walls);
    }

    [Fact]
    public void 부분_보드_밖에서_걸친_미리보기는_라벨과_테두리를_덮지_않는다()
    {
        var canvas = BoardRenderer.Draw(new BoardView(new Board(), Array.Empty<Player>(), Array.Empty<Position>(),
            Theme.Accent, null, Row0: 3, Col0: 4, Rows: 2, Cols: 2, GoalBorders: false,
            PreviewWall: new Wall(3, 3, WallOrientation.Horizontal)));
        Assert.Equal(Ansi.Bg(Theme.WallLast), BackgroundAt(canvas, 6, 4));
        Assert.Equal(Ansi.Bg(Theme.Frame), BackgroundAt(canvas, 4, 4));
        Assert.Null(BackgroundAt(canvas, 1, 4));
        Assert.Equal('e', Plain(canvas.Line(0))[8]);
    }

    [Fact]
    public void 화면_밖_미리보기는_보드를_변경하지_않는다()
    {
        var plain = Draw(null);
        var outside = Draw(new Wall(20, 20, WallOrientation.Vertical));
        for (int y = 0; y < plain.Height; y++)
            Assert.Equal(plain.Line(y), outside.Line(y));
    }

    private static Canvas Draw(Wall? wall, bool valid = true, Position[]? boxes = null, Position[]? hints = null) =>
        BoardRenderer.Draw(new BoardView(new Board(), Array.Empty<Player>(), hints ?? Array.Empty<Position>(),
            Theme.OfId(1), null, RandomBoxes: boxes, PreviewWall: wall, PreviewValid: valid));

    private static void AssertCellBackground(Canvas canvas, int x, int y, Rgb color)
    {
        for (int row = y; row < y + 2; row++)
        for (int col = x; col < x + 5; col++)
            Assert.Equal(Ansi.Bg(color), BackgroundAt(canvas, col, row));
    }

    private static string? BackgroundAt(Canvas canvas, int x, int y)
    {
        string? background = null;
        int column = 0;
        foreach (Match token in Regex.Matches(canvas.Line(y), @"\x1b\[[0-9;]*m|."))
        {
            string value = token.Value;
            if (value.StartsWith("\x1b["))
            {
                if (value == Ansi.Reset || value == Ansi.DefaultBg) background = null;
                else if (value.StartsWith("\x1b[48;")) background = value;
                continue;
            }
            if (column++ == x) return background;
        }
        throw new ArgumentOutOfRangeException(nameof(x));
    }

    private static string Plain(string line) => Regex.Replace(line, @"\x1b\[[0-9;]*m", "");
}
