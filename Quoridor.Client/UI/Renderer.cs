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

    /// <summary>게임 화면(보드 + 오른쪽 패널)이 줄바꿈 없이 들어가는 최소 창 너비</summary>
    public const int MinWidth = 132;
    private const string Badge = "ONLINE 2 vs 2";

    // ------------------------------------------------------------------
    //  게임 화면
    // ------------------------------------------------------------------

    /// <summary>보드 + 오른쪽 패널 + 오류 메시지</summary>
    public static void RenderGame(Game game, SessionInfo session, ICollection<Position> hints, string? error,
        Wall? previewWall = null, bool previewValid = true, Rgb? previewColor = null)
    {
        var hintColor = game.Winner == null ? Theme.Of(game.CurrentPlayer) : Theme.Dim;
        var board = BoardRenderer.Draw(new BoardView(game.Board, game.Players, hints, hintColor, game.LastWall, RandomBoxes: game.RandomBoxes.ToArray(),
            PreviewWall: previewWall, PreviewValid: previewValid, PreviewColor: previewColor));
        var panel = SidePanel.Build(game, session, board.Height);

        var sb = new StringBuilder(ClearScreen).AppendLine();
        for (int y = 0; y < Math.Max(board.Height, panel.Count); y++)
        {
            sb.Append(Margin).Append(y < board.Height ? board.Line(y) : new string(' ', board.Width));
            if (y < panel.Count) sb.Append(PanelGap).Append(panel[y]);
            sb.AppendLine();
        }
        sb.AppendLine();
        sb.AppendLine(string.IsNullOrEmpty(error) ? "" : Margin + ErrorMessage(error));
        Console.Write(sb.ToString());
    }

    /// <summary>
    /// 창이 좁으면 긴 줄이 자동 줄바꿈되어 보드가 깨지므로, 대신 창을 늘려 달라고 안내한다.
    /// (작은 창에서도 보이도록 짧고 단순하게)
    /// </summary>
    public static void RenderTooSmall(int width)
    {
        var sb = new StringBuilder(ClearScreen).AppendLine();
        sb.Append(Margin).AppendLine(Paint("창이 너무 좁습니다", Theme.Accent, bold: true));
        sb.AppendLine();
        sb.Append(Margin).AppendLine(Paint($"현재 가로 {width}칸 -> {MinWidth}칸 이상으로", Theme.Text));
        sb.Append(Margin).AppendLine(Paint("늘려 주세요.", Theme.Text));
        sb.AppendLine();
        sb.Append(Margin).AppendLine(Paint("늘리면 자동으로 다시 그려집니다.", Theme.Dim));
        Console.Write(sb.ToString());
    }

    /// <summary>입력 줄. 내 차례면 명령 입력, 아니면 상대를 기다린다는 안내.</summary>
    public static void WritePrompt(Game game, SessionInfo session)
    {
        var p = game.CurrentPlayer;
        if (game.CanAct(session.MyPlayerId))
            Console.Write(Margin + Block(2, Theme.Of(p)) + " " + Paint(p.Name, Theme.Of(p), bold: true)
                        + Paint("  명령 > ", Theme.Dim));
        else
            Console.Write(Margin + Block(2, Theme.Of(p)) + " "
                        + Paint($"{p.Name} 님이 생각 중입니다...", Theme.Dim)
                        + Paint("   (도움말 입력)  ", Theme.Faint));
    }

    /// <summary>마지막 보드 위에 승리/패배 배너</summary>
    public static void RenderGameOver(Game game, SessionInfo session, int winnerId, string reason)
    {
        RenderGame(game, session, Array.Empty<Position>(), null);

        var winner = game.Players.First(p => p.Id == winnerId);
        bool iWon = game.Players.First(p => p.Id == session.MyPlayerId).Team == winner.Team;
        var pc = Theme.Of(winner);
        const int width = 66;

        string Center(string text) =>
            PadRight(new string(' ', Math.Max(0, (width - DisplayWidth(text)) / 2)) + text, width);

        string title = iWon ? "V I C T O R Y" : "D E F E A T";
        var sb = new StringBuilder();
        sb.Append(Margin).Append("    ").AppendLine(Block(width, pc));
        sb.Append(Margin).Append("    ").AppendLine(Paint(Center($"{title}   -   승리 {(winner.Team == TeamId.A ? 1 : 2)}팀"), Theme.PawnText, pc, bold: true));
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

    /// <summary>[1] 방 만들기 / [2] 방 참가 메뉴</summary>
    public static void WriteMenu()
    {
        var sb = new StringBuilder().AppendLine();
        sb.Append(Margin).Append("  ").Append(Key("1")).Append("  ").Append(Paint(PadRight("방 만들기", 11), Theme.Text, bold: true))
          .AppendLine(Paint("이 PC 가 서버가 됩니다. 상대에게 내 주소를 알려 주세요.", Theme.Dim));
        sb.Append(Margin).Append("  ").Append(Key("2")).Append("  ").Append(Paint(PadRight("방 참가", 11), Theme.Text, bold: true))
          .AppendLine(Paint("상대가 알려 준 주소로 접속합니다.", Theme.Dim));
        sb.AppendLine();
        Console.Write(sb.ToString());
        WriteMenuPrompt();
    }

    public static void WriteMenuPrompt() =>
        Console.Write(Margin + "  " + Block(1, Theme.Accent) + " " + Paint("선택 (1 또는 2)", Theme.Text, bold: true) + Paint("  > ", Theme.Dim));

    /// <summary>방 만들기 실패 (주로 포트를 이미 다른 프로그램이 사용 중)</summary>
    public static void RenderHostError(string message)
    {
        var sb = TitleScreen();
        string indent = Margin + "    ";
        sb.Append(indent).AppendLine(ErrorMessage("방을 만들 수 없습니다"));
        sb.AppendLine();
        sb.Append(indent).AppendLine(Paint(message, Theme.Text));
        sb.AppendLine();
        sb.Append(indent).AppendLine(Paint("- 이 PC 에서 이미 쿼리도 서버나 다른 방이 켜져 있는지 확인하세요.", Theme.Dim));
        sb.AppendLine();
        sb.Append(Margin).Append(Paint("Enter 를 누르면 종료합니다", Theme.Dim)).Append(" ");
        Console.Write(sb.ToString());
    }

    /// <summary>
    /// 상대를 기다리는 화면. tick 이 바뀔 때마다 로딩 바와 점(...)이 움직인다.
    /// shareAddress 가 있으면(방을 만든 경우) 상대에게 알려 줄 주소를 크게 보여준다.
    /// </summary>
    public static void RenderWaiting(string server, int waitingCount, int tick, string? error, string? shareAddress = null)
    {
        var sb = TitleScreen();
        string indent = Margin + "    ";

        if (shareAddress != null)
        {
            sb.Append(indent).Append(Block(1, Theme.Online)).AppendLine(Paint(" 방을 만들었습니다. 상대에게 이 주소를 알려 주세요:", Theme.Text));
            sb.AppendLine();
            sb.Append(indent).Append("    ").AppendLine(Paint($" {shareAddress} ", Theme.PawnText, Theme.Accent, bold: true));
            sb.AppendLine();
            sb.Append(indent).AppendLine(Paint("상대는 [2] 방 참가 에서 이 주소를 입력하면 됩니다. 방화벽 창이 뜨면 '허용'을 눌러 주세요.", Theme.Dim));
        }
        else
        {
            sb.Append(indent).Append(Block(1, Theme.Online)).AppendLine(Paint($" 서버 연결됨  {server}", Theme.Text));
        }
        sb.AppendLine();
        string dots = new string('.', tick % 4).PadRight(3);
        sb.Append(indent).AppendLine(Paint($"팀 배정을 기다리는 중{dots}", Theme.Text, bold: true));
        sb.AppendLine();
        sb.Append(indent).AppendLine(LoadingBar(tick));
        sb.AppendLine();
        sb.Append(indent)
          .AppendLine(Paint($"대기 인원 {waitingCount}/4명  -  1팀(파랑) 2명, 2팀(빨강) 2명이 배정되면 자동 시작합니다.", Theme.Dim));
        sb.AppendLine();
        sb.Append(indent).AppendLine(Paint("팀 1 / 팀 2로 팀 선택, 팀 1 <방 번호>로 방 참가", Theme.Text));
        sb.Append(indent).Append(Key("종료")).AppendLine(Paint(" 종료", Theme.Dim));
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
        sb.Append(indent).AppendLine(Paint("- 같은 서버 주소와 닉네임으로 다시 실행하면 저장된 복귀 토큰을 사용합니다.", Theme.Dim));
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
