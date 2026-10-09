namespace Quoridor.Core;

public sealed record GameSnapshot(
    List<PlayerSnapshot> Players, List<Wall> Walls, int CurrentIndex,
    int TurnCount, Wall? LastWall, int? WinnerId, List<HistorySnapshot> History,
    bool IsTeamGame = false, List<TeamSnapshot>? Teams = null,
    List<Position>? RandomBoxes = null, TeamId? WinningTeam = null,
    int CompletedRounds = 0);

public sealed record PlayerSnapshot(
    int Id, string Name, char Symbol, Position Position,
    GoalSide Goal, int MaxWalls, int WallsLeft,
    TeamId? Team = null, bool Finished = false, bool Connected = true);

public sealed record TeamSnapshot(
    TeamId Id, int WallsLeft, List<ItemKind> Inventory, ItemKind? ActiveEffect,
    bool WallUsedThisTurn, bool ItemUsedThisTurn);

public sealed record HistorySnapshot(int Turn, int PlayerId, string Text);
