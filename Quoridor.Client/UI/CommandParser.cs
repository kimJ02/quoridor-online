using Quoridor.Core;

namespace Quoridor.Client.UI;

public enum CommandType
{
    Move,
    PlaceWall,
    Help,
    Quit,
    Invalid,
}

public record Command(CommandType Type, Position Target = default, Wall Wall = default, string Error = "");

public static class CommandParser
{
    public static Command Parse(string? input)
    {
        if (input == null) return new Command(CommandType.Quit);

        var tokens = input.Trim().ToLower()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return Invalid("명령을 입력하세요. (help: 도움말)");

        switch (tokens[0])
        {
            case "help" or "h" or "?":
                return new Command(CommandType.Help);
            case "quit" or "exit" or "q":
                return new Command(CommandType.Quit);
            case "move" or "m" when tokens.Length == 2:
                return ParseMove(tokens[1]);
            case "wall" or "w" when tokens.Length == 3:
                return ParseWall(tokens[1], tokens[2]);
            case "wall" or "w" when tokens.Length == 2:
                return ParseWall(tokens[1][..^1], tokens[1][^1..]);
        }

        // "e3 h" 처럼 띄어 쓴 벽 명령
        if (tokens.Length == 2 && tokens[1] is "h" or "v")
            return ParseWall(tokens[0], tokens[1]);

        if (tokens.Length == 1)
        {
            var t = tokens[0];
            if (t.Length == 2) return ParseMove(t);
            if (t.Length == 3) return ParseWall(t[..2], t[2..]);
        }

        return Invalid("알 수 없는 명령입니다. (help: 도움말)");
    }

    private static Command ParseMove(string text) =>
        Position.TryParse(text, out var pos)
            ? new Command(CommandType.Move, Target: pos)
            : Invalid($"'{text}' 는 올바른 칸이 아닙니다. 예: e4");

    private static Command ParseWall(string posText, string orientText)
    {
        if (!Position.TryParse(posText, out var pos))
            return Invalid($"'{posText}' 는 올바른 칸이 아닙니다. 예: e3h");

        WallOrientation? orientation = orientText switch
        {
            "h" => WallOrientation.Horizontal,
            "v" => WallOrientation.Vertical,
            _ => null,
        };
        if (orientation == null)
            return Invalid("벽 방향은 h(가로) 또는 v(세로) 입니다.");

        return new Command(CommandType.PlaceWall, Wall: new Wall(pos.Row, pos.Col, orientation.Value));
    }

    private static Command Invalid(string error) => new(CommandType.Invalid, Error: error);
}
