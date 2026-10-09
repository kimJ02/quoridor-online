using Quoridor.Core;

namespace Quoridor.Client.UI;

public enum CommandType { Move, PlaceWall, UseItem, SelectTeam, DebugSkip, DebugSpawnItem, Help, Quit, Invalid }
public record Command(CommandType Type, Position Target = default, Wall Wall = default, string Error = "",
    int PawnId = 0, bool Special = false, ItemKind? Item = null, TeamId? Team = null, int? RoomId = null, int ItemSlot = 0, Wall? ItemWall = null);

public static class CommandParser
{
    private const int DefaultWallAnchor = (Board.WallGridSize - 1) / 2;

    public static Command Parse(string? input)
    {
        if (input == null) return new(CommandType.Quit);
        var tokens = input.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return Invalid("명령을 입력하세요. (도움말)");
        if (tokens.Length == 1 && tokens[0] is { Length: 2 } debugItem && debugItem[0] == '`')
        {
            ItemKind? item = debugItem[1] switch
            {
                '1' => ItemKind.Diagonal,
                '2' => ItemKind.DoubleMove,
                '3' => ItemKind.IgnoreWall,
                '4' => ItemKind.AddWalls,
                '5' => ItemKind.RecoverWall,
                _ => null,
            };
            return item is { } kind ? new(CommandType.DebugSpawnItem, Item: kind)
                : Invalid("알 수 없는 명령입니다. (도움말)");
        }
        if (tokens[0] == "`") return tokens.Length == 1 ? new(CommandType.DebugSkip) : Invalid("알 수 없는 명령입니다. (도움말)");
        if (tokens[0] is "도움말" or "help" or "h" or "?") return new(CommandType.Help);
        if (tokens[0] is "종료" or "quit" or "exit" or "q") return new(CommandType.Quit);
        if (tokens[0] is "팀" or "team") return ParseTeam(tokens);
        if (tokens[0] == "아이템") return ParseItemSlot(tokens);
        if (tokens[0] is "사용" or "use") return ParseItem(tokens, 1);
        if (FindItem(tokens[0]) != null) return ParseItem(tokens, 0);
        if (tokens[0] is "이동" or "특수" or "move" or "m" or "special" or "s")
            return ParseMove(tokens);
        if (tokens[0] is "벽설치" or "벽" or "wall" or "w")
            return tokens.Length == 1
                ? new(CommandType.PlaceWall, Wall: new(DefaultWallAnchor, DefaultWallAnchor, WallOrientation.Horizontal))
                : ParseWall(tokens, 1);
        if (tokens.Length == 2 && FindOrientation(tokens[1]) != null) return ParseWall(tokens, 0);
        if (tokens.Length == 1)
        {
            if (tokens[0].Length == 2) return ParsePosition(tokens[0]);
            if (tokens[0].Length == 3) return ParseWall(tokens, 0);
        }
        return Invalid("알 수 없는 명령입니다. (도움말)");
    }

    private static Command ParseTeam(string[] tokens)
    {
        if (tokens.Length is < 2 or > 3) return Invalid("팀 1 또는 팀 2 [방 번호]를 입력하세요.");
        TeamId? team = tokens[1] switch
        {
            "1" or "파랑" or "a" or "에이" => TeamId.A,
            "2" or "빨강" or "b" or "비" => TeamId.B,
            _ => null,
        };
        if (team == null) return Invalid("팀 1 또는 팀 2 [방 번호]를 입력하세요.");
        int? room = null;
        if (tokens.Length == 3)
        {
            if (!int.TryParse(tokens[2], out int id) || id < 1) return Invalid("방 번호는 양수입니다.");
            room = id;
        }
        return new(CommandType.SelectTeam, Team: team, RoomId: room);
    }

    private static Command ParseMove(string[] tokens)
    {
        bool special = tokens[0] is "특수" or "special" or "s";
        if (tokens.Length == 3 && int.TryParse(tokens[1], out int pawn) && pawn is >= 1 and <= 4)
            return ParsePosition(tokens[2], pawn, special);
        // 기존 영문 단축 입력은 단일 말 모드와의 호환을 위해 유지한다.
        if (tokens.Length == 2 && tokens[0] is "move" or "m") return ParsePosition(tokens[1]);
        return Invalid("이동 <말 번호 1~4> <칸>");
    }

    private static Command ParseItemSlot(string[] tokens)
    {
        if (tokens.Length < 2 || !int.TryParse(tokens[1], out int slot) || slot is < 1 or > 2)
            return Invalid("아이템 1 또는 아이템 2 [벽 칸 방향]을 입력하세요.");
        if (tokens.Length == 2) return new(CommandType.UseItem, ItemSlot: slot);

        Command wall = ParseWall(tokens, 2);
        if (wall.Type == CommandType.Invalid) return wall;
        if (wall.Wall.Row < 0 || wall.Wall.Row >= Board.WallGridSize ||
            wall.Wall.Col < 0 || wall.Wall.Col >= Board.WallGridSize)
            return Invalid("벽 기준 칸은 a1부터 h8까지입니다.");
        return new(CommandType.UseItem, Wall: wall.Wall, ItemSlot: slot, ItemWall: wall.Wall);
    }
    private static Command ParseItem(string[] tokens, int itemIndex)
    {
        if (tokens.Length <= itemIndex) return Invalid("아이템: 대각선, 두칸, 벽무시, 벽추가, 벽회수 <칸> <방향>");
        ItemKind? item = FindItem(tokens[itemIndex]);
        if (item == null) return Invalid("아이템: 대각선, 두칸, 벽무시, 벽추가, 벽회수 <칸> <방향>");
        if (item != ItemKind.RecoverWall)
            return tokens.Length == itemIndex + 1 ? new(CommandType.UseItem, Item: item) : Invalid("이 아이템은 대상이 필요 없습니다.");
        Command wall = ParseWall(tokens, itemIndex + 1);
        return wall.Type == CommandType.Invalid ? wall : new(CommandType.UseItem, Wall: wall.Wall, Item: item);
    }

    private static ItemKind? FindItem(string name) => name switch
    {
        "대각선" or "diagonal" => ItemKind.Diagonal,
        "두칸" or "2칸" or "double" or "doublemove" => ItemKind.DoubleMove,
        "벽무시" or "ignore" or "ignorewall" => ItemKind.IgnoreWall,
        "벽추가" or "벽+2" or "add" or "addwalls" => ItemKind.AddWalls,
        "벽회수" or "회수" or "recover" or "recoverwall" => ItemKind.RecoverWall,
        _ => null,
    };

    private static Command ParsePosition(string text, int pawn = 0, bool special = false) =>
        Position.TryParse(text, out var pos) ? new(CommandType.Move, Target: pos, PawnId: pawn, Special: special)
            : Invalid($"'{text}' 는 올바른 칸이 아닙니다. 예: 이동 1 e4");

    private static Command ParseWall(string[] tokens, int anchorIndex)
    {
        if (tokens.Length == anchorIndex + 2) return ParseWall(tokens[anchorIndex], tokens[anchorIndex + 1]);
        if (tokens.Length == anchorIndex + 1 && tokens[anchorIndex].Length == 3)
            return ParseWall(tokens[anchorIndex][..2], tokens[anchorIndex][2..]);
        return Invalid("벽은 <칸> <가로/세로> 형식으로 지정하세요. 예: 벽 e3 가로, 벽회수 e3 가로");
    }

    private static Command ParseWall(string posText, string orientText)
    {
        if (!Position.TryParse(posText, out var pos)) return Invalid($"'{posText}' 는 올바른 칸이 아닙니다. 예: 벽 e3 가로");
        WallOrientation? orientation = FindOrientation(orientText);
        if (orientation == null) return Invalid("벽 방향은 가로 또는 세로입니다.");
        return new(CommandType.PlaceWall, Wall: new(pos.Row, pos.Col, orientation.Value));
    }

    private static WallOrientation? FindOrientation(string text) => text switch
    {
        "가로" or "h" => WallOrientation.Horizontal,
        "세로" or "v" => WallOrientation.Vertical,
        _ => null,
    };

    private static Command Invalid(string error) => new(CommandType.Invalid, Error: error);
}
