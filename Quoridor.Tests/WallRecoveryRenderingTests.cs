using System.Text.RegularExpressions;
using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

public class WallRecoveryRenderingTests
{
    [Theory]
    [InlineData(WallOrientation.Horizontal, 12, 1)]
    [InlineData(WallOrientation.Vertical, 2, 5)]
    public void 회수_대상은_초록_막대만_표시하고_다른_벽과_칸은_유지한다(
        WallOrientation orientation, int width, int height)
    {
        var selected = new Wall(2, 4, orientation);
        var other = new Wall(5, 1, WallOrientation.Horizontal);
        var board = new Board();
        board.AddWall(selected);
        board.AddWall(other);
        var canvas = Draw(board, selected);
        int x = 34 + (orientation == WallOrientation.Horizontal ? 0 : 5);
        int y = 8 + (orientation == WallOrientation.Horizontal ? 2 : 0);
        for (int row = y; row < y + height; row++)
        for (int col = x; col < x + width; col++)
            Assert.Equal(Ansi.Bg(Theme.Online), BackgroundAt(canvas, col, row));

        Assert.Equal(Ansi.Bg(Theme.Wall), BackgroundAt(canvas, 13, 19));
        Assert.Equal(Ansi.Bg(Theme.CellA), BackgroundAt(canvas, 34, 8));
        Assert.Equal(Ansi.Bg(Theme.CellB), BackgroundAt(canvas, 41, 8));
        Assert.Equal(2, board.Walls.Count);
    }

    [Fact]
    public void 회수_선택은_박스_기호와_이동_강조를_유지한다()
    {
        var selected = new Wall(2, 4, WallOrientation.Horizontal);
        var board = new Board();
        board.AddWall(selected);
        var box = new Position(2, 4);
        var canvas = Draw(board, selected, boxes: new[] { box }, hints: new[] { box });

        Assert.Equal('?', Regex.Replace(canvas.Line(8), @"\x1b\[[0-9;]*m", "")[36]);
        Assert.Equal(Ansi.Bg(Theme.CellA.Blend(Theme.OfId(1), 0.4)), BackgroundAt(canvas, 36, 8));
        Assert.Equal(Ansi.Bg(Theme.CellA), BackgroundAt(canvas, 34, 8));
        Assert.Equal(Ansi.Bg(Theme.Online), BackgroundAt(canvas, 34, 10));
    }

    [Fact]
    public void 회수할_수_없는_대상은_초록색_지정에도_빨강으로_표시한다()
    {
        var selected = new Wall(2, 4, WallOrientation.Horizontal);
        var board = new Board();
        board.AddWall(selected);
        var canvas = Draw(board, selected, valid: false);

        Assert.Equal(Ansi.Bg(Theme.Error), BackgroundAt(canvas, 34, 10));
        Assert.Equal(Ansi.Bg(Theme.CellA), BackgroundAt(canvas, 34, 8));
    }

    private static Canvas Draw(Board board, Wall wall, bool valid = true,
        Position[]? boxes = null, Position[]? hints = null) => BoardRenderer.Draw(
        new BoardView(board, Array.Empty<Player>(), hints ?? Array.Empty<Position>(), Theme.OfId(1), null,
            RandomBoxes: boxes, PreviewWall: wall, PreviewValid: valid, PreviewColor: Theme.Online));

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
}
