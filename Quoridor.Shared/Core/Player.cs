namespace Quoridor.Core;

/// <summary>플레이어가 도달해야 하는 보드의 변. 4인 모드에서 Left/Right 를 사용한다.</summary>
public enum GoalSide
{
    Top,
    Bottom,
    Left,
    Right,
}

public class Player
{
    public int Id { get; }
    public TeamId Team { get; set; }
    public bool Finished { get; set; }
    public bool Connected { get; set; } = true;
    public string Name { get; }
    public char Symbol { get; }
    public GoalSide Goal { get; }
    public Position Position { get; set; }
    public int MaxWalls { get; }
    public int WallsLeft { get; set; }

    public Player(int id, string name, char symbol, Position start, GoalSide goal, int walls)
    {
        Id = id;
        Team = id % 2 == 1 ? TeamId.A : TeamId.B;
        Name = name;
        Symbol = symbol;
        Position = start;
        Goal = goal;
        MaxWalls = walls;
        WallsLeft = walls;
    }

    public bool IsGoal(Position p) => Goal switch
    {
        GoalSide.Top => p.Row == 0,
        GoalSide.Bottom => p.Row == Board.Size - 1,
        GoalSide.Left => p.Col == 0,
        GoalSide.Right => p.Col == Board.Size - 1,
        _ => false,
    };

    public string GoalDescription => Goal switch
    {
        GoalSide.Top => "1행 (위쪽 끝)",
        GoalSide.Bottom => $"{Board.Size}행 (아래쪽 끝)",
        GoalSide.Left => "a열 (왼쪽 끝)",
        GoalSide.Right => $"{(char)('a' + Board.Size - 1)}열 (오른쪽 끝)",
        _ => "?",
    };
}
