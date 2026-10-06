using System.Text;
using Quoridor.Core;
using static Quoridor.Client.UI.Ansi;
using static Quoridor.Client.UI.Widgets;

namespace Quoridor.Client.UI;

/// <summary>
/// 화면 단위 출력: 시작 / 대기 / 게임 / 승패 / 연결 오류.
/// (보드는 BoardRenderer, 오른쪽 패널은 SidePanel, 도움말은 HelpScreen)
///
/// 한글 콘솔에서 폭이 깨지는 특수문자(─, ●, ▶ 등)를 쓰지 않고
/// "배경색을 칠한 공백"으로 모든 그래픽을 표현한다.
/// 화면마다 문자열을 한 번에 만들어 Console.Write 한 번으로 출력해 깜빡임을 줄인다.
/// </summary>
public static class Renderer
{
    private const string PanelGap = "    ";
    private const string Badge = "ONLINE 1 vs 1";

    // ------------------------------------------------------------------
    //  게임 화면
    // ------------------------------------------------------------------

    /// <summary>보드 + 오른쪽 패널 + 오류 메시지</summary>
    public static void RenderGame(Game game, SessionInfo session, ICollection<Position> hints, string? error)
    {
        var hintColor = game.Winner == null ? Theme.Of(game.CurrentPlayer) : Theme.Dim;
        var board = BoardRenderer.Draw(new BoardView(game.Board, game.Players, hints, hintColor, game.LastWall));
        var panel = SidePanel.Build(game, session, board.Height);

        var sb = new StringBuilder(ClearScreen).AppendLine();
        for (int y = 0; y < board.Height; y++)
        {
            sb.Append(Margin).Append(board.Line(y));
            if (y < panel.Count) sb.Append(PanelGap).Append(panel[y]);
            sb.AppendLine();
        }
        sb.AppendLine();
        sb.AppendLine(string.IsNullOrEmpty(error) ? "" : Margin + ErrorMessage(error));
        Console.Write(sb.ToString());
    }

    /// <summary>입력 줄. 내 차례면 명령 입력, 아니면 상대를 기다린다는 안내.</summary>
    public static void WritePrompt(Game game, SessionInfo session)
    {
        var p = game.CurrentPlayer;
        if (p.Id == session.MyPlayerId)
            Console.Write(Margin + Block(2, Theme.Of(p)) + " " + Paint(p.Name, Theme.Of(p), bold: true)
                        + Paint("  명령 > ", Theme.Dim));
        else
            Console.Write(Margin + Block(2, Theme.Of(p)) + " "
                        + Paint($"{p.Name} 님이 생각 중입니다...", Theme.Dim)
                        + Paint("   (help: 도움말)  ", Theme.Faint));
    }

    /// <summary>마지막 보드 위에 승리/패배 배너</summary>
    public static void RenderGameOver(Game game, SessionInfo session, int winnerId, string reason)
    {
        RenderGame(game, session, Array.Empty<Position>(), null);

        var winner = game.Players.First(p => p.Id == winnerId);
        bool iWon = winner.Id == session.MyPlayerId;
        var pc = Theme.Of(winner);
        const int width = 66;

        string Center(string text) =>
            PadRight(new string(' ', Math.Max(0, (width - DisplayWidth(text)) / 2)) + text, width);

        string title = iWon ? "V I C T O R Y" : "D E F E A T";
        var sb = new StringBuilder();
        sb.Append(Margin).Append("    ").AppendLine(Block(width, pc));
        sb.Append(Margin).Append("    ").AppendLine(Paint(Center($"{title}   -   승자 {winner.Name}"), Theme.PawnText, pc, bold: true));
        sb.Append(Margin).Append("    ").AppendLine(Paint(Center(reason), Theme.PawnText, pc));
        sb.Append(Margin).Append("    ").AppendLine(Block(width, pc));
        sb.AppendLine();
        sb.Append(Margin).Append(Paint("Enter 를 누르면 종료합니다", Theme.Dim)).Append(" ");
        Console.Write(sb.ToString());
    }

    // ------------------------------------------------------------------
    //  게임 시작 전 화면 (큰 로고가 있는 타이틀 화면 위에 그린다)
    // ------------------------------------------------------------------

    private static StringBuilder TitleScreen()
    {
        var sb = new StringBuilder(ClearScreen).AppendLine().AppendLine();
        foreach (var line in Logo.Lines(2))
            sb.Append(Margin).Append("  ").AppendLine(line);
        sb.AppendLine();
        sb.Append(Margin).Append("  ")
          .Append(Paint("C L I   B O A R D   G A M E", Theme.Dim, bold: true))
          .Append(new string(' ', 49 - Badge.Length))
          .AppendLine(Paint($" {Badge} ", Theme.PawnText, Theme.Accent, bold: true));
        sb.Append(Margin).Append("  ").AppendLine(Rule(76));
        sb.AppendLine();
        return sb;
    }

    public static void RenderIntro() => Console.Write(TitleScreen().ToString());

    /// <summary>"라벨 (Enter = 기본값)  > " 형태의 입력 프롬프트</summary>
    public static void WriteFieldPrompt(string label, string defaultValue)
    {
        Console.Write(Margin + "  " + Block(1, Theme.Accent) + " "
                    + Paint(PadRight(label, 10), Theme.Text, bold: true)
                    + Paint(PadRight($"(Enter = {defaultValue})", 26), Theme.Faint)
                    + Paint("> ", Theme.Dim));
    }

    /// <summary>상대를 기다리는 화면. tick 이 바뀔 때마다 로딩 바와 점(...)이 움직인다.</summary>
    public static void RenderWaiting(string server, int waitingCount, int tick, string? error)
    {
        var sb = TitleScreen();
        string indent = Margin + "    ";

        sb.Append(indent).Append(Block(1, Theme.Online)).AppendLine(Paint($" 서버 연결됨  {server}", Theme.Text));
        sb.AppendLine();
        string dots = new string('.', tick % 4).PadRight(3);
        sb.Append(indent).AppendLine(Paint($"상대를 기다리는 중{dots}", Theme.Text, bold: true));
        sb.AppendLine();
        sb.Append(indent).AppendLine(LoadingBar(tick));
        sb.AppendLine();
        sb.Append(indent)
          .AppendLine(Paint($"대기 인원 {waitingCount}명  -  다른 PC 에서 같은 서버 주소로 접속하면 게임이 시작됩니다.", Theme.Dim));
        sb.AppendLine();
        sb.Append(indent).Append(Key("quit")).AppendLine(Paint(" 종료", Theme.Dim));
        if (!string.IsNullOrEmpty(error))
        {
            sb.AppendLine();
            sb.Append(indent).AppendLine(ErrorMessage(error));
        }
        Console.Write(sb.ToString());
    }

    /// <summary>좌우로 왕복하는 로딩 바</summary>
    private static string LoadingBar(int tick)
    {
        const int barWidth = 30, runner = 6;
        int pos = tick % (2 * (barWidth - runner));
        if (pos > barWidth - runner) pos = 2 * (barWidth - runner) - pos;

        var bar = new StringBuilder();
        for (int i = 0; i < barWidth; i++)
            bar.Append(Block(1, i >= pos && i < pos + runner ? Theme.Accent : Theme.KeyCap));
        return bar.ToString();
    }

    /// <summary>게임 도중에 서버와의 연결이 끊긴 화면 (처음 접속 실패는 RenderConnectionError)</summary>
    public static void RenderDisconnected(string server, string message)
    {
        var sb = TitleScreen();
        string indent = Margin + "    ";

        sb.Append(indent).AppendLine(ErrorMessage($"서버와의 연결이 끊어졌습니다  {server}"));
        sb.AppendLine();
        sb.Append(indent).AppendLine(Paint(message, Theme.Text));
        sb.AppendLine();
        sb.Append(indent).AppendLine(Paint("- 서버 프로그램이 종료되었거나 네트워크가 끊겼을 수 있습니다.", Theme.Dim));
        sb.Append(indent).AppendLine(Paint("- 서버가 켜져 있는지 확인한 뒤 클라이언트를 다시 실행하세요.", Theme.Dim));
        sb.AppendLine();
        sb.Append(Margin).Append(Paint("Enter 를 누르면 종료합니다", Theme.Dim)).Append(" ");
        Console.Write(sb.ToString());
    }

    /// <summary>처음 서버에 접속하지 못했을 때의 화면</summary>
    public static void RenderConnectionError(string server, string message)
    {
        var sb = TitleScreen();
        string indent = Margin + "    ";

        sb.Append(indent).Append(Paint(" ! ", Theme.PawnText, Theme.Error, bold: true))
          .AppendLine(Paint($"  서버 연결 실패  {server}", Theme.Error, bold: true));
        sb.AppendLine();
        sb.Append(indent).AppendLine(Paint(message, Theme.Text));
        sb.AppendLine();
        sb.Append(indent).AppendLine(Paint("- 서버 프로그램(QuoridorServer)이 켜져 있는지 확인하세요.", Theme.Dim));
        sb.Append(indent).AppendLine(Paint("- 주소/포트가 서버 화면에 표시된 것과 같은지 확인하세요.", Theme.Dim));
        sb.Append(indent).AppendLine(Paint("- 다른 PC 라면 서버 PC 의 방화벽에서 포트를 허용해야 합니다.", Theme.Dim));
        sb.AppendLine();
        sb.Append(Margin).Append(Paint("Enter 를 누르면 종료합니다", Theme.Dim)).Append(" ");
        Console.Write(sb.ToString());
    }
}
