using Quoridor.Core;
using System.Text;
using System.Text.RegularExpressions;
using static Quoridor.Client.UI.Ansi;
using static Quoridor.Client.UI.Widgets;

namespace Quoridor.Client.UI;

public static class SidePanel
{
    public const int Width = 44;
    public static List<string> Build(Game game, SessionInfo session, int height)
    {
        var lines = new List<string> { "", Paint($"ONLINE 2 vs 2   ROOM #{session.RoomId}", Theme.Text, bold: true),
            Paint($"주기 {game.TurnCount}  차례: {game.CurrentPlayer.Name} (말 {game.CurrentPlayer.Id})", Theme.Accent), Rule(Width) };
        foreach (var team in game.Teams)
        {
            var color = team.Id == TeamId.A ? Theme.OfId(1) : Theme.OfId(2);
            lines.Add(Paint($"{(team.Id == TeamId.A ? 1 : 2)}팀 ({(team.Id == TeamId.A ? "파랑" : "빨강")}) 공용 벽 {team.WallsLeft}개", color, bold: true));
            lines.Add(Paint($"  인벤토리 {team.Inventory.Count}/2" + (team.Inventory.Count == 0 ? ": 없음" : ""), Theme.Text));
            for (int slot = 0; slot < team.Inventory.Count; slot++)
                lines.Add(Paint($"    [{slot + 1}] {ItemName(team.Inventory[slot])}", Theme.Text));
            lines.Add(Paint("  활성 효과: " + (team.ActiveEffect is { } effect ? ItemName(effect) : "없음"), Theme.Text));
            lines.Add(Paint($"  이번 주기 벽 {(team.WallUsedThisTurn ? "사용" : "가능")} / 아이템 {(team.ItemUsedThisTurn ? "사용" : "가능")}", Theme.Dim));
            foreach (var pawn in game.Players.Where(p => p.Team == team.Id))
            {
                string status = pawn.Finished ? "완주" : $"{pawn.Position} → {pawn.GoalDescription}";
                lines.Add(Paint($"  말 {pawn.Id} {pawn.Name}{(pawn.Id == session.MyPlayerId ? " (나)" : "")}  {status}", color));
                lines.Add(Paint($"    {(pawn.Connected ? "접속 중" : "연결 종료: 팀원이 차례 대행")}", Theme.Dim));
                if (!pawn.Finished && game.CanAct(session.MyPlayerId) && pawn.Team == game.CurrentPlayer.Team)
                {
                    var normalMoves = game.GetValidMoves(pawn);
                    var effectMoves = game.GetSpecialMoves(pawn);
                    lines.Add(Paint("    이동: " + string.Join(" ", normalMoves.Union(effectMoves)), Theme.Faint));
                    if (effectMoves.Except(normalMoves).Any()) lines.Add(Paint("    효과 사용: " + string.Join(" ", effectMoves.Except(normalMoves)), Theme.Accent));
                }
            }
            lines.Add("");
        }
        lines.Add(Paint("랜덤박스: " + (game.RandomBoxes.Count == 0 ? "없음" : string.Join(", ", game.RandomBoxes)), Theme.Accent));
        lines.Add(Rule(Width));
        foreach (var e in game.History.TakeLast(3)) lines.Add(Paint($"{e.Turn}: {e.Player.Name} {e.Text}", Theme.Dim));
        while (lines.Count < height - 6) lines.Add("");
        lines.Add(Paint("이동 1 d8 / 이동 3 e7", Theme.Text));
        lines.Add(Paint("벽설치: 미리보기", Theme.Text));
        lines.Add(Paint("아이템 1 / 아이템 2", Theme.Text));
        lines.Add(Paint("회수: 아이템 1 → WASD 선택", Theme.Text));
        lines.Add(Paint("도움말: 전체 규칙 / 종료", Theme.Dim));
        return lines.Select(FitLine).ToList();
    }

    // 긴 닉네임이나 기록이 보드 옆에서 줄바꿈되면 전체 배치가 깨지므로 표시 폭을 제한한다.
    private static string FitLine(string line)
    {
        string plain = Regex.Replace(line, @"\x1b\[[0-9;]*m", "");
        if (DisplayWidth(plain) <= Width) return line;
        var result = new StringBuilder();
        int used = 0;
        foreach (Match part in Regex.Matches(line, @"\x1b\[[0-9;]*m|."))
        {
            if (part.Value[0] == '\x1b') { result.Append(part.Value); continue; }
            int size = DisplayWidth(part.Value);
            if (used + size > Width - 3) break;
            result.Append(part.Value); used += size;
        }
        return result.Append("...").Append(Reset).ToString();
    }

    public static string ItemName(ItemKind item) => item switch
    {
        ItemKind.Diagonal => "대각선", ItemKind.DoubleMove => "2칸 이동", ItemKind.IgnoreWall => "벽 무시",
        ItemKind.AddWalls => "벽 +2", ItemKind.RecoverWall => "벽 회수", _ => item.ToString(),
    };
}
