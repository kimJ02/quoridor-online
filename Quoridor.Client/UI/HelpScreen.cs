using System.Text;
using Quoridor.Core;
using static Quoridor.Client.UI.Ansi;
using static Quoridor.Client.UI.Widgets;

namespace Quoridor.Client.UI;

/// <summary>도움말 화면: 명령어 / 벽 설치 방법(미니 보드 그림) / 규칙</summary>
public static class HelpScreen
{
    public static void Render()
    {
        var sb = new StringBuilder(ClearScreen).AppendLine();
        sb.Append(Margin).AppendLine(Paint(" HOW TO PLAY ", Theme.PawnText, Theme.Accent, bold: true));
        sb.AppendLine();

        AppendCommands(sb);
        AppendWallExamples(sb);
        AppendRules(sb);

        sb.AppendLine();
        sb.Append(Margin).Append(Paint("Enter 를 누르면 게임으로 돌아갑니다", Theme.Dim)).Append(" ");
        Console.Write(sb.ToString());
    }

    private static void AppendCommands(StringBuilder sb)
    {
        sb.Append(Margin).AppendLine(Paint("명령어", Theme.Accent, bold: true));

        void Command(string key, string description) =>
            sb.Append(Margin).Append("  ").Append(Key(key)).Append(new string(' ', 12 - key.Length))
              .AppendLine(Paint(description, Theme.Text));

        Command("e4", "e4 칸으로 이동 (보드의 반투명한 칸이 이동 가능한 곳)");
        Command("e3h", "e3 을 기준으로 가로벽 설치  (= wall e3 h)");
        Command("e3v", "e3 을 기준으로 세로벽 설치  (= wall e3 v)");
        Command("help", "도움말");
        Command("quit", "게임 종료");
        sb.AppendLine();
    }

    /// <summary>
    /// 가로벽/세로벽 예시를 실제 보드 렌더러로 그린 2x2 미니 보드로 보여준다.
    /// 벽은 "기준 칸의 오른쪽 아래 모서리"를 중심으로 두 칸 길이로 놓인다.
    /// </summary>
    private static void AppendWallExamples(StringBuilder sb)
    {
        sb.Append(Margin).AppendLine(Paint("벽 설치 방법", Theme.Accent, bold: true));

        var anchor = new Position(2, 4); // e3
        Canvas Example(WallOrientation orientation)
        {
            var board = new Board();
            board.AddWall(new Wall(anchor.Row, anchor.Col, orientation));
            return BoardRenderer.Draw(new BoardView(
                board, Array.Empty<Player>(), new HashSet<Position> { anchor }, Theme.Accent, null,
                Row0: anchor.Row, Col0: anchor.Col, Rows: 2, Cols: 2, GoalBorders: false, WallCenter: anchor));
        }

        var horizontal = Example(WallOrientation.Horizontal);
        var vertical = Example(WallOrientation.Vertical);
        var notes = new[]
        {
            Paint("주황 칸", Theme.Accent, bold: true) + Paint(" = 기준 칸 (e3)", Theme.Text),
            Paint("흰 점", Theme.Text, bold: true) + Paint("  = 벽의 중심 (기준 칸의 오른쪽 아래 모서리)", Theme.Text),
            "",
            Key("h") + Paint(" 중심을 지나는 가로벽: e3, f3 의 ", Theme.Text) + Paint("아래", Theme.Wall, bold: true) + Paint("를 막음", Theme.Text),
            Key("v") + Paint(" 중심을 지나는 세로벽: e3, e4 의 ", Theme.Text) + Paint("오른쪽", Theme.Wall, bold: true) + Paint("을 막음", Theme.Text),
            "",
            Paint("e3h + e3v", Theme.Text, bold: true) + Paint("  중심이 같아 십자 모양 -> 함께 놓을 수 없음", Theme.Dim),
            Paint("e3h + f3h", Theme.Text, bold: true) + Paint("  반 칸 겹침 -> 불가  (e3h + g3h 는 가능)", Theme.Dim),
        };

        sb.Append(Margin).Append("    ").Append(Key("e3h")).Append(new string(' ', horizontal.Width - 3))
          .AppendLine(Key("e3v"));
        for (int y = 0; y < horizontal.Height; y++)
        {
            sb.Append(Margin).Append(horizontal.Line(y)).Append("     ").Append(vertical.Line(y)).Append("      ");
            if (y < notes.Length) sb.Append(notes[y]);
            sb.AppendLine();
        }
        sb.Append(Margin).Append("    ").AppendLine(Paint("기준 칸 범위: a1 ~ h8  (i열과 9행은 기준 칸이 될 수 없음)", Theme.Dim));
        sb.AppendLine();
    }

    private static void AppendRules(StringBuilder sb)
    {
        sb.Append(Margin).AppendLine(Paint("규칙", Theme.Accent, bold: true));
        string[] rules =
        {
            "자기 차례에 [말 이동] 또는 [벽 설치] 중 하나를 합니다.",
            "보드 테두리 중 자기 색으로 칠해진 변에 먼저 도착하면 승리!",
            "말은 상하좌우로 1칸 이동하며, 벽을 넘을 수 없습니다.",
            "상대 말과 마주보면 뛰어넘을 수 있고, 뒤가 막혀 있으면 대각선으로 이동합니다.",
            "벽은 다른 벽과 겹치거나 십자로 교차할 수 없습니다.",
            "누군가의 목표까지 가는 길을 완전히 막는 벽은 놓을 수 없습니다.",
        };
        foreach (var rule in rules)
            sb.Append(Margin).Append("  ").Append(Block(1, Theme.Accent)).Append("  ").AppendLine(Paint(rule, Theme.Text));
    }
}
