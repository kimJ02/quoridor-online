namespace Quoridor.Core;

/// <summary>네트워크 전송용 게임 상태. 서버가 만들고 클라이언트가 Game 으로 복원한다.</summary>
public sealed record GameSnapshot(
    List<PlayerSnapshot> Players,
    List<Wall> Walls,
    int CurrentIndex,
    int TurnCount,
    Wall? LastWall,
    int? WinnerId,
    List<HistorySnapshot> History);

public sealed record PlayerSnapshot(
    int Id,
    string Name,
    char Symbol,
    Position Position,
    GoalSide Goal,
    int MaxWalls,
    int WallsLeft);

public sealed record HistorySnapshot(int Turn, int PlayerId, string Text);
