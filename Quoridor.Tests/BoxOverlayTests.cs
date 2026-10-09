using System.Text.RegularExpressions;
using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

public class BoxOverlayTests
{
    [Fact]
    public void 이동_강조_위에_박스_기호와_강조_배경을_함께_표시한다()
    {
        var box = new Position(3, 4);
        var canvas = Draw(new[] { box }, new[] { box });

        AssertBox(canvas, box, Theme.CellB.Blend(Theme.OfId(1), 0.4));
    }

    [Fact]
    public void 여러_박스의_강조_여부를_각각_유지한다()
    {
        var highlighted = new Position(3, 4);
        var plain = new Position(3, 5);
        var canvas = Draw(new[] { highlighted, plain }, new[] { highlighted });

        AssertBox(canvas, highlighted, Theme.CellB.Blend(Theme.OfId(1), 0.4));
        AssertBox(canvas, plain, Theme.CellA);
        Assert.Equal(2, Plain(canvas.Line(11)).Count(c => c == '?'));
    }

    [Fact]
    public void 이동_강조가_없어도_박스를_표시한다()
    {
        var box = new Position(4, 4);
        AssertBox(Draw(new[] { box }, Array.Empty<Position>()), box, Theme.CellA);
    }

    [Fact]
    public void 부분_보드에서는_좌표를_보정하고_화면_밖_박스를_제외한다()
    {
        var box = new Position(4, 5);
        var outside = new Position(2, 5);
        var view = new BoardView(new Board(), Array.Empty<Player>(), new[] { box, outside },
            Theme.OfId(1), null, Row0: 3, Col0: 4, Rows: 2, Cols: 2, GoalBorders: false,
            RandomBoxes: new[] { box, outside, new Position(4, 6) });
        var canvas = BoardRenderer.Draw(view);

        AssertBox(canvas, new Position(1, 1), Theme.CellB.Blend(Theme.OfId(1), 0.4));
        Assert.Equal(1, Enumerable.Range(0, canvas.Height).Sum(y => Plain(canvas.Line(y)).Count(c => c == '?')));
    }

    private static Canvas Draw(Position[] boxes, Position[] hints) => BoardRenderer.Draw(
        new BoardView(new Board(), Array.Empty<Player>(), hints, Theme.OfId(1), null, RandomBoxes: boxes));

    private static void AssertBox(Canvas canvas, Position viewPosition, Rgb background)
    {
        int x = 8 + viewPosition.Col * 7, y = 2 + viewPosition.Row * 3;
        string line = canvas.Line(y);
        Assert.Equal('?', Plain(line)[x]);
        // 실제 출력 문자열에서 박스 글자에 적용되는 배경까지 검증한다.
        Assert.Contains(Ansi.Bold + Ansi.Bg(background) + Ansi.Fg(Theme.Accent) + "?", line);
    }

    private static string Plain(string line) => Regex.Replace(line, @"\x1b\[[0-9;]*m", "");
}