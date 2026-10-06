using System.Text;
using Quoridor.Core;
using static Quoridor.Client.UI.Ansi;
using static Quoridor.Client.UI.Widgets;

namespace Quoridor.Client.UI;

/// <summary>
/// 보드 오른쪽 정보 패널.
///   로고 / 모드·방·턴 / 플레이어 카드(위치, 목표, 남은 벽) / 최근 기록 / 접속 정보·조작법
/// </summary>
public static class SidePanel
{
    private const int Width = 37;
    private const int HistoryCount = 5;

    /// <summary>패널을 줄 단위로 만든다. height = 보드 높이 (조작법을 맨 아래에 맞추기 위해)</summary>
    public static List<string> Build(Game game, SessionInfo session, int height)
    {
        var lines = new List<string> { "" };
        lines.AddRange(Logo.Lines(1));
        lines.Add("");
        lines.Add(Paint("ONLINE  1 vs 1", Theme.Dim, bold: true) + Paint($"  ROOM #{session.RoomId}", Theme.Faint)
                + "    " + Paint($"TURN {game.TurnCount,3}", Theme.Text, bold: true));
        lines.Add(Rule(Width));

        foreach (var p in game.Players)
            lines.AddRange(PlayerCard(game, session, p));

        lines.AddRange(RecentHistory(game));

        // 접속 정보 + 조작법은 패널 맨 아래에 고정
        while (lines.Count < height - 4) lines.Add("");
        lines.Add(Block(1, Theme.Online) + Paint($" 서버 연결됨  {session.Server}", Theme.Faint));
        lines.Add(Rule(Width));
        lines.Add(Key("e4") + Paint(" 이동  ", Theme.Dim) + Key("e3h") + Paint(" 가로벽  ", Theme.Dim)
                + Key("e3v") + Paint(" 세로벽", Theme.Dim));
        lines.Add(Key("help") + Paint(" 도움말  ", Theme.Dim) + Key("quit") + Paint(" 종료", Theme.Dim));
        return lines;
    }

    /// <summary>플레이어 한 명의 정보 (4줄)</summary>
    private static IEnumerable<string> PlayerCard(Game game, SessionInfo session, Player p)
    {
        var pc = Theme.Of(p);
        bool isTurn = p == game.CurrentPlayer && game.Winner == null;
        bool isMe = p.Id == session.MyPlayerId;
        string badge = !isTurn ? "" : isMe ? " MY TURN " : " THINKING ";

        yield return Block(2, pc) + " "
                   + Paint(p.Name, isTurn ? pc : Theme.Text, bold: true)
                   + (isMe ? Paint(" (나)", Theme.Dim) : "")
                   + new string(' ', Math.Max(1, 18 - DisplayWidth(p.Name) - (isMe ? 5 : 0)))
                   + (badge == "" ? "" : Paint(badge, Theme.PawnText, pc, bold: true));
        yield return "   " + Paint("위치 ", Theme.Dim) + Paint(p.Position.ToString(), Theme.Text, bold: true)
                   + Paint("    목표 ", Theme.Dim) + Paint(p.GoalDescription, Theme.Text);
        yield return "   " + Paint("벽   ", Theme.Dim) + WallGauge(p)
                   + Paint($"{p.WallsLeft,2}", Theme.Text, bold: true) + Paint($" / {p.MaxWalls}", Theme.Dim);
        yield return "";
    }

    /// <summary>남은 벽 개수를 막대로 표시 (남은 벽 = 주황, 쓴 벽 = 회색)</summary>
    private static string WallGauge(Player p)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < p.MaxWalls; i++)
            sb.Append(Block(1, i < p.WallsLeft ? Theme.Wall : Theme.WallUsed)).Append(' ');
        return sb.ToString();
    }

    /// <summary>최근 기록 (가장 최근 것을 밝게)</summary>
    private static IEnumerable<string> RecentHistory(Game game)
    {
        yield return Paint("최근 기록", Theme.Dim, bold: true);

        var recent = game.History.TakeLast(HistoryCount).ToList();
        if (recent.Count == 0)
            yield return Paint("  아직 기록이 없습니다.", Theme.Faint);

        for (int i = 0; i < recent.Count; i++)
        {
            var e = recent[i];
            bool newest = i == recent.Count - 1;
            yield return Paint($"{e.Turn,3} ", Theme.Faint) + Block(1, Theme.Of(e.Player)) + " "
                       + Paint(PadRight(e.Player.Name, 10), newest ? Theme.Text : Theme.Dim)
                       + Paint(e.Text, newest ? Theme.Text : Theme.Dim, bold: newest);
        }
    }
}
