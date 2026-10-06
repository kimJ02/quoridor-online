using System.Text;
using Quoridor.Core;
using static Quoridor.Client.UI.Ansi;

namespace Quoridor.Client.UI;

/// <summary>온라인 접속 정보 (화면 표시용)</summary>
public sealed record SessionInfo(int MyPlayerId, int RoomId, string Server);

/// <summary>
/// 화면 출력 담당.
/// 한글 콘솔에서 폭이 깨지는 특수문자(─, ●, ▶ 등)를 쓰지 않고
/// "배경색을 칠한 공백"으로 모든 그래픽을 표현한다.
///
/// 보드 구조 (문자 단위)
///   칸   : 가로 5 x 세로 2
///   홈   : 칸 사이의 어두운 틈 (가로 2 / 세로 1) — 벽은 이 홈에 끼워진다
///   테두리: 각 플레이어의 목표 변은 그 플레이어 색으로 칠해진다
/// </summary>
public static class Renderer
{
    private const int CellW = 5, CellH = 2;
    private const int GapW = 2, GapH = 1;
    private const int BorderW = 2, BorderH = 1;
    private const int LabelW = 4, LabelH = 1;
    private const string Margin = "  ";
    private const string PanelGap = "    ";

    // ------------------------------------------------------------------
    //  보드
    // ------------------------------------------------------------------

    /// <summary>보드의 어느 부분을 어떻게 그릴지에 대한 설정</summary>
    private sealed record BoardView(
        Board Board,
        IReadOnlyList<Player> Players,
        ICollection<Position> Hints,
        Rgb HintColor,
        Wall? LastWall,
        int Row0 = 0,
        int Col0 = 0,
        int Rows = Board.Size,
        int Cols = Board.Size,
        bool GoalBorders = true);

    private static int RegionWidth(int cols) => 2 * BorderW + cols * CellW + (cols - 1) * GapW;
    private static int RegionHeight(int rows) => 2 * BorderH + rows * CellH + (rows - 1) * GapH;

    private static Rgb CellColor(Position p) => (p.Row + p.Col) % 2 == 0 ? Theme.CellA : Theme.CellB;

    private static Canvas DrawBoard(BoardView v)
    {
        int w = RegionWidth(v.Cols), h = RegionHeight(v.Rows);
        var cv = new Canvas(LabelW + w, LabelH + h);
        int ox = LabelW, oy = LabelH;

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

        // 6) 말 : 위는 밝게, 아래는 어둡게 칠해 입체감
        foreach (var p in v.Players.Where(p => InView(p.Position)))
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

    // ------------------------------------------------------------------
    //  타이틀 로고 (픽셀 폰트)
    // ------------------------------------------------------------------

    private static readonly Dictionary<char, string[]> Font = new()
    {
        ['Q'] = new[] { ".##.", "#..#", "#..#", "#.##", ".###" },
        ['U'] = new[] { "#..#", "#..#", "#..#", "#..#", ".##." },
        ['O'] = new[] { ".##.", "#..#", "#..#", "#..#", ".##." },
        ['R'] = new[] { "###.", "#..#", "###.", "#.#.", "#..#" },
        ['I'] = new[] { "###", ".#.", ".#.", ".#.", "###" },
        ['D'] = new[] { "###.", "#..#", "#..#", "#..#", "###." },
    };

    /// <summary>"QUORIDOR" 로고. pixel = 픽셀 하나의 가로 문자 수</summary>
    private static List<string> Logo(int pixel)
    {
        var lines = new List<string>();
        for (int row = 0; row < 5; row++)
        {
            var sb = new StringBuilder();
            var color = Theme.TitleGradient[row];
            foreach (char letter in "QUORIDOR")
            {
                foreach (char px in Font[letter][row])
                    sb.Append(px == '#' ? Block(pixel, color) : new string(' ', pixel));
                sb.Append(' ', pixel);
            }
            lines.Add(sb.ToString());
        }
        return lines;
    }

    // ------------------------------------------------------------------
    //  사이드 패널
    // ------------------------------------------------------------------

    private static string Key(string key) => Paint($" {key} ", Theme.Text, Theme.KeyCap, bold: true);

    private static string Rule(int width) => Paint(new string('-', width), Theme.Faint);

    private static string WallGauge(Player p)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < p.MaxWalls; i++)
            sb.Append(Block(1, i < p.WallsLeft ? Theme.Wall : Theme.WallUsed)).Append(' ');
        return sb.ToString();
    }

    private static List<string> BuildPanel(Game game, SessionInfo session, int height)
    {
        var lines = new List<string> { "" };
        lines.AddRange(Logo(1));
        lines.Add("");
        lines.Add(Paint("ONLINE  1 vs 1", Theme.Dim, bold: true) + Paint($"  ROOM #{session.RoomId}", Theme.Faint)
                + "    " + Paint($"TURN {game.TurnCount,3}", Theme.Text, bold: true));
        lines.Add(Rule(37));

        foreach (var p in game.Players)
        {
            var pc = Theme.Of(p);
            bool isTurn = p == game.CurrentPlayer && game.Winner == null;
            bool isMe = p.Id == session.MyPlayerId;
            string badge = !isTurn ? "" : isMe ? " MY TURN " : " THINKING ";

            lines.Add(Block(2, pc) + " "
                    + Paint(p.Name, isTurn ? pc : Theme.Text, bold: true)
                    + (isMe ? Paint(" (나)", Theme.Dim) : "")
                    + new string(' ', Math.Max(1, 18 - DisplayWidth(p.Name) - (isMe ? 5 : 0)))
                    + (badge == "" ? "" : Paint(badge, Theme.PawnText, pc, bold: true)));
            lines.Add("   " + Paint("위치 ", Theme.Dim) + Paint(p.Position.ToString(), Theme.Text, bold: true)
                    + Paint("    목표 ", Theme.Dim) + Paint(p.GoalDescription, Theme.Text));
            lines.Add("   " + Paint("벽   ", Theme.Dim) + WallGauge(p)
                    + Paint($"{p.WallsLeft,2}", Theme.Text, bold: true) + Paint($" / {p.MaxWalls}", Theme.Dim));
            lines.Add("");
        }

        lines.Add(Paint("최근 기록", Theme.Dim, bold: true));
        var recent = game.History.TakeLast(5).ToList();
        if (recent.Count == 0)
            lines.Add(Paint("  아직 기록이 없습니다.", Theme.Faint));
        for (int i = 0; i < recent.Count; i++)
        {
            var e = recent[i];
            bool newest = i == recent.Count - 1;
            lines.Add(Paint($"{e.Turn,3} ", Theme.Faint) + Block(1, Theme.Of(e.Player)) + " "
                    + Paint(PadRight(e.Player.Name, 10), newest ? Theme.Text : Theme.Dim)
                    + Paint(e.Text, newest ? Theme.Text : Theme.Dim, bold: newest));
        }

        // 접속 정보 + 조작법은 패널 맨 아래에 고정
        while (lines.Count < height - 4) lines.Add("");
        lines.Add(Block(1, Theme.Online) + Paint($" 서버 연결됨  {session.Server}", Theme.Faint));
        lines.Add(Rule(37));
        lines.Add(Key("e4") + Paint(" 이동  ", Theme.Dim) + Key("e3h") + Paint(" 가로벽  ", Theme.Dim)
                + Key("e3v") + Paint(" 세로벽", Theme.Dim));
        lines.Add(Key("help") + Paint(" 도움말  ", Theme.Dim) + Key("quit") + Paint(" 종료", Theme.Dim));
        return lines;
    }

    // ------------------------------------------------------------------
    //  화면들
    // ------------------------------------------------------------------

    public static void RenderGame(Game game, SessionInfo session, ICollection<Position> hints, string? error)
    {
        var hintColor = game.Winner == null ? Theme.Of(game.CurrentPlayer) : Theme.Dim;
        var cv = DrawBoard(new BoardView(game.Board, game.Players, hints, hintColor, game.LastWall));
        var panel = BuildPanel(game, session, cv.Height);

        var sb = new StringBuilder(ClearScreen).AppendLine();
        for (int y = 0; y < cv.Height; y++)
        {
            sb.Append(Margin).Append(cv.Line(y));
            if (y < panel.Count) sb.Append(PanelGap).Append(panel[y]);
            sb.AppendLine();
        }
        sb.AppendLine();
        sb.AppendLine(string.IsNullOrEmpty(error)
            ? ""
            : Margin + Paint(" ! ", Theme.PawnText, Theme.Error, bold: true) + " " + Paint(error, Theme.Error));
        Console.Write(sb.ToString());
    }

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

    private static StringBuilder TitleScreen(string badge)
    {
        var sb = new StringBuilder(ClearScreen).AppendLine().AppendLine();
        foreach (var line in Logo(2))
            sb.Append(Margin).Append("  ").AppendLine(line);
        sb.AppendLine();
        sb.Append(Margin).Append("  ")
          .Append(Paint("C L I   B O A R D   G A M E", Theme.Dim, bold: true))
          .Append(new string(' ', 49 - badge.Length))
          .AppendLine(Paint($" {badge} ", Theme.PawnText, Theme.Accent, bold: true));
        sb.Append(Margin).Append("  ").AppendLine(Rule(76));
        sb.AppendLine();
        return sb;
    }

    public static void RenderIntro() => Console.Write(TitleScreen("ONLINE 1 vs 1").ToString());

    /// <summary>"라벨 (기본값)  > " 형태의 입력 프롬프트</summary>
    public static void WriteFieldPrompt(string label, string defaultValue)
    {
        Console.Write(Margin + "  " + Block(1, Theme.Accent) + " "
                    + Paint(PadRight(label, 10), Theme.Text, bold: true)
                    + Paint(PadRight($"(Enter = {defaultValue})", 26), Theme.Faint)
                    + Paint("> ", Theme.Dim));
    }

    public static void RenderWaiting(string server, int waitingCount, int tick, string? error)
    {
        var sb = TitleScreen("ONLINE 1 vs 1");

        // 좌우로 오가는 로딩 바
        const int barWidth = 30, runner = 6;
        int pos = tick % (2 * (barWidth - runner));
        if (pos > barWidth - runner) pos = 2 * (barWidth - runner) - pos;
        var bar = new StringBuilder();
        for (int i = 0; i < barWidth; i++)
            bar.Append(Block(1, i >= pos && i < pos + runner ? Theme.Accent : Theme.KeyCap));

        string dots = new string('.', tick % 4).PadRight(3);
        sb.Append(Margin).Append("    ").Append(Block(1, Theme.Online))
          .AppendLine(Paint($" 서버 연결됨  {server}", Theme.Text));
        sb.AppendLine();
        sb.Append(Margin).Append("    ").AppendLine(Paint($"상대를 기다리는 중{dots}", Theme.Text, bold: true));
        sb.AppendLine();
        sb.Append(Margin).Append("    ").AppendLine(bar.ToString());
        sb.AppendLine();
        sb.Append(Margin).Append("    ")
          .AppendLine(Paint($"대기 인원 {waitingCount}명  -  다른 PC 에서 같은 서버 주소로 접속하면 게임이 시작됩니다.", Theme.Dim));
        sb.AppendLine();
        sb.Append(Margin).Append("    ").Append(Key("quit")).AppendLine(Paint(" 종료", Theme.Dim));
        if (!string.IsNullOrEmpty(error))
        {
            sb.AppendLine();
            sb.Append(Margin).Append("    ").Append(Paint(" ! ", Theme.PawnText, Theme.Error, bold: true))
              .Append(' ').AppendLine(Paint(error, Theme.Error));
        }
        Console.Write(sb.ToString());
    }

    public static void RenderConnectionError(string server, string message)
    {
        var sb = TitleScreen("ONLINE 1 vs 1");
        sb.Append(Margin).Append("    ").Append(Paint(" ! ", Theme.PawnText, Theme.Error, bold: true))
          .AppendLine(Paint($"  서버 연결 실패  {server}", Theme.Error, bold: true));
        sb.AppendLine();
        sb.Append(Margin).Append("    ").AppendLine(Paint(message, Theme.Text));
        sb.AppendLine();
        sb.Append(Margin).Append("    ").AppendLine(Paint("- 서버 프로그램(QuoridorServer)이 켜져 있는지 확인하세요.", Theme.Dim));
        sb.Append(Margin).Append("    ").AppendLine(Paint("- 주소/포트가 서버 화면에 표시된 것과 같은지 확인하세요.", Theme.Dim));
        sb.Append(Margin).Append("    ").AppendLine(Paint("- 다른 PC 라면 서버 PC 의 방화벽에서 포트를 허용해야 합니다.", Theme.Dim));
        sb.AppendLine();
        sb.Append(Margin).Append(Paint("Enter 를 누르면 종료합니다", Theme.Dim)).Append(" ");
        Console.Write(sb.ToString());
    }

    public static void RenderHelp()
    {
        var sb = new StringBuilder(ClearScreen).AppendLine();
        sb.Append(Margin).AppendLine(Paint(" HOW TO PLAY ", Theme.PawnText, Theme.Accent, bold: true));
        sb.AppendLine();

        // --- 명령어 ---
        sb.Append(Margin).AppendLine(Paint("명령어", Theme.Accent, bold: true));
        void Cmd(string key, string desc) =>
            sb.Append(Margin).Append("  ").Append(Key(key)).Append(new string(' ', 12 - key.Length))
              .AppendLine(Paint(desc, Theme.Text));
        Cmd("e4", "e4 칸으로 이동 (보드의 반투명한 칸이 이동 가능한 곳)");
        Cmd("e3h", "e3 을 기준으로 가로벽 설치  (= wall e3 h)");
        Cmd("e3v", "e3 을 기준으로 세로벽 설치  (= wall e3 v)");
        Cmd("help", "도움말");
        Cmd("quit", "게임 종료");
        sb.AppendLine();

        // --- 벽 설치 예시 (실제 보드 렌더러로 그린 미니 보드) ---
        sb.Append(Margin).AppendLine(Paint("벽 설치 방법", Theme.Accent, bold: true));
        var anchor = new HashSet<Position> { new(2, 4) };
        Canvas Example(WallOrientation o)
        {
            var b = new Board();
            b.AddWall(new Wall(2, 4, o));
            return DrawBoard(new BoardView(b, Array.Empty<Player>(), anchor, Theme.Accent, null,
                                           Row0: 2, Col0: 4, Rows: 2, Cols: 2, GoalBorders: false));
        }
        var h = Example(WallOrientation.Horizontal);
        var v = Example(WallOrientation.Vertical);
        var notes = new[]
        {
            "",
            Paint("주황색 칸", Theme.Accent, bold: true) + Paint(" = 기준 칸 (e3)", Theme.Text),
            "",
            Key("h") + Paint("  기준 칸 + 오른쪽 칸의 ", Theme.Text) + Paint("아래", Theme.Wall, bold: true) + Paint("를 막음", Theme.Text),
            "",
            Key("v") + Paint("  기준 칸 + 아래 칸의 ", Theme.Text) + Paint("오른쪽", Theme.Wall, bold: true) + Paint("을 막음", Theme.Text),
            "",
            Paint("기준 칸 범위: a1 ~ h8", Theme.Dim),
        };
        sb.Append(Margin).Append("    ").Append(Key("e3h")).Append(new string(' ', h.Width - 3))
          .AppendLine(Key("e3v"));
        for (int y = 0; y < h.Height; y++)
        {
            sb.Append(Margin).Append(h.Line(y)).Append("     ").Append(v.Line(y)).Append("      ");
            if (y < notes.Length) sb.Append(notes[y]);
            sb.AppendLine();
        }
        sb.AppendLine();

        // --- 규칙 ---
        sb.Append(Margin).AppendLine(Paint("규칙", Theme.Accent, bold: true));
        foreach (var rule in new[]
                 {
                     "자기 차례에 [말 이동] 또는 [벽 설치] 중 하나를 합니다.",
                     "보드 테두리 중 자기 색으로 칠해진 변에 먼저 도착하면 승리!",
                     "말은 상하좌우로 1칸 이동하며, 벽을 넘을 수 없습니다.",
                     "상대 말과 마주보면 뛰어넘을 수 있고, 뒤가 막혀 있으면 대각선으로 이동합니다.",
                     "벽은 다른 벽과 겹치거나 십자로 교차할 수 없습니다.",
                     "누군가의 목표까지 가는 길을 완전히 막는 벽은 놓을 수 없습니다.",
                 })
            sb.Append(Margin).Append("  ").Append(Block(1, Theme.Accent)).Append("  ").AppendLine(Paint(rule, Theme.Text));

        sb.AppendLine();
        sb.Append(Margin).Append(Paint("Enter 를 누르면 게임으로 돌아갑니다", Theme.Dim)).Append(" ");
        Console.Write(sb.ToString());
    }

    public static void RenderGameOver(Game game, SessionInfo session, string reason)
    {
        RenderGame(game, session, Array.Empty<Position>(), null);

        var winner = game.Winner!;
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
}
