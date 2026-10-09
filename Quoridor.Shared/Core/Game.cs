namespace Quoridor.Core;

public record HistoryEntry(int Turn, Player Player, string Text);

/// <summary>서버가 검증하는 이동, 팀 자원 및 라운드 진행 상태.</summary>
public class Game
{
    private const int StartingWalls = 10;
    private const int InventoryCapacity = 2;
    private const int BoxRefreshRounds = 4;
    private const string GameOverMessage = "이미 끝난 게임입니다.";
    private readonly List<Player> _players;
    private readonly List<HistoryEntry> _history = new();
    private readonly List<TeamState> _teams = new() { new(TeamId.A), new(TeamId.B) };
    private readonly HashSet<Position> _randomBoxes = new();
    private readonly IGameRandom _random;

    public Board Board { get; } = new();
    public IReadOnlyList<Player> Players => _players;
    public IReadOnlyList<TeamState> Teams => _teams;
    public IReadOnlyList<HistoryEntry> History => _history;
    public IReadOnlyCollection<Position> RandomBoxes => _randomBoxes;
    public Wall? LastWall { get; private set; }
    public int CurrentIndex { get; private set; }
    public Player CurrentPlayer => _players[CurrentIndex];
    public Player? Winner { get; private set; }
    public TeamId? WinningTeam { get; private set; }
    public bool IsTeamGame { get; private set; }
    public int TurnCount { get; private set; } = 1;
    public int CompletedRounds { get; private set; }

    public Game(IEnumerable<Player> players, IGameRandom? random = null)
    {
        _players = players.ToList();
        if (_players.Count < 2) throw new ArgumentException("플레이어는 최소 2명이어야 합니다.");
        _random = random ?? new SystemGameRandom();
    }

    public static Game CreateTwoPlayer(string name1, string name2) => new(new[]
    {
        new Player(1, name1, '1', new Position(8, 4), GoalSide.Top, StartingWalls),
        new Player(2, name2, '2', new Position(0, 4), GoalSide.Bottom, StartingWalls),
    });

    public static Game CreateTeamGame(string a1, string b1, string a2, string b2, IGameRandom? random = null)
        => new(new[]
        {
            new Player(1, a1, '1', new Position(8, 3), GoalSide.Top, StartingWalls),
            new Player(2, b1, '2', new Position(0, 3), GoalSide.Bottom, StartingWalls),
            new Player(3, a2, '3', new Position(8, 5), GoalSide.Top, StartingWalls),
            new Player(4, b2, '4', new Position(0, 5), GoalSide.Bottom, StartingWalls),
        }, random) { IsTeamGame = true };

    public TeamState GetTeam(TeamId id) => _teams.Single(t => t.Id == id);
    public Player? GetPlayerAt(Position p) => _players.FirstOrDefault(pl => !pl.Finished && pl.Position == p);
    private bool IsOccupied(Position p) => GetPlayerAt(p) != null;

    public bool CanAct(int playerId)
    {
        var actor = _players.FirstOrDefault(p => p.Id == playerId);
        return Winner == null && actor != null && actor.Connected
            && (actor.Id == CurrentPlayer.Id
                || IsTeamGame && !CurrentPlayer.Connected && actor.Team == CurrentPlayer.Team);
    }

    public void SetConnected(int playerId, bool connected)
    {
        var player = _players.FirstOrDefault(p => p.Id == playerId);
        if (player == null) return;
        player.Connected = connected;
        if (Winner != null || connected) return;
        if (!IsTeamGame || _players.Where(p => p.Team == player.Team).All(p => !p.Connected))
            EndByForfeit(_players.First(p => p.Team != player.Team));
    }

    public HashSet<Position> GetValidMoves(Player player)
    {
        var result = new HashSet<Position>();
        if (player.Finished) return result;
        var from = player.Position;
        foreach (var d in Position.Directions)
        {
            var adj = from.Offset(d);
            if (!Board.IsInside(adj) || Board.IsBlocked(from, adj)) continue;
            if (!IsOccupied(adj)) { result.Add(adj); continue; }
            var jump = adj.Offset(d);
            if (Board.IsInside(jump) && !Board.IsBlocked(adj, jump) && !IsOccupied(jump))
            { result.Add(jump); continue; }
            foreach (var side in Position.Directions)
            {
                if (side.dRow * d.dRow + side.dCol * d.dCol != 0) continue;
                var diag = adj.Offset(side);
                if (Board.IsInside(diag) && !Board.IsBlocked(adj, diag) && !IsOccupied(diag))
                    result.Add(diag);
            }
        }
        return result;
    }

    public HashSet<Position> GetSpecialMoves(Player player)
    {
        var result = new HashSet<Position>();
        if (!IsTeamGame || player.Finished) return result;
        var effect = GetTeam(player.Team).ActiveEffect;
        var from = player.Position;
        if (effect == ItemKind.Diagonal)
        {
            foreach (int dr in new[] { -1, 1 })
            foreach (int dc in new[] { -1, 1 })
            {
                var target = new Position(from.Row + dr, from.Col + dc);
                if (!Board.IsInside(target) || IsOccupied(target)) continue;
                var rowVia = new Position(target.Row, from.Col);
                var colVia = new Position(from.Row, target.Col);
                // 규칙서는 두 ㄱ자 경로 모두 벽에 막히지 않아야 한다고 정한다.
                if (!Board.IsBlocked(from, rowVia) && !Board.IsBlocked(rowVia, target)
                    && !Board.IsBlocked(from, colVia) && !Board.IsBlocked(colVia, target))
                    result.Add(target);
            }
        }
        else if (effect == ItemKind.DoubleMove || effect == ItemKind.IgnoreWall)
        {
            foreach (var d in Position.Directions)
            {
                var mid = from.Offset(d);
                if (!Board.IsInside(mid) || IsOccupied(mid)) continue;
                if (effect == ItemKind.IgnoreWall)
                {
                    if (Board.IsBlocked(from, mid)) result.Add(mid);
                    continue;
                }
                var target = mid.Offset(d);
                if (Board.IsInside(target) && !IsOccupied(target)
                    && !Board.IsBlocked(from, mid) && !Board.IsBlocked(mid, target))
                    result.Add(target);
            }
        }
        return result;
    }

    public bool TryMove(Position target, out string error) => TryMove(CurrentPlayer.Id, target, false, out error);

    public bool TryMove(int pawnId, Position target, bool special, out string error)
    {
        error = "";
        if (Winner != null) { error = GameOverMessage; return false; }
        var pawn = _players.FirstOrDefault(p => p.Id == pawnId);
        if (pawn == null || pawn.Finished
            || (IsTeamGame ? pawn.Team != CurrentPlayer.Team : pawn != CurrentPlayer))
        { error = "현재 팀의 완주하지 않은 말을 선택하세요."; return false; }
        var moves = special ? GetSpecialMoves(pawn) : GetValidMoves(pawn);
        if (!moves.Contains(target)) { error = "해당 칸으로 이동할 수 없습니다."; return false; }
        var from = pawn.Position;
        var team = GetTeam(pawn.Team);
        var effect = team.ActiveEffect;
        _history.Add(new(TurnCount, CurrentPlayer, $"말 {pawn.Id} 이동 {from} -> {target}"));
        pawn.Position = target;
        if (special) team.ActiveEffect = null;
        // 기존 효과를 먼저 소모해야 같은 종류를 다시 뽑을 수 있다.
        if (IsTeamGame)
        {
            if (special && effect == ItemKind.DoubleMove)
                CollectBox(team, new Position((from.Row + target.Row) / 2, (from.Col + target.Col) / 2));
            CollectBox(team, target);
        }
        if (pawn.IsGoal(target))
        {
            pawn.Finished = true;
            if (!IsTeamGame || _players.Where(p => p.Team == pawn.Team).All(p => p.Finished))
            { Winner = pawn; WinningTeam = pawn.Team; return true; }
        }
        EndTurn();
        return true;
    }

    private string? CheckWall(Wall wall)
    {
        var geometry = Board.CheckWallGeometry(wall);
        if (geometry != null) return geometry;
        Board.AddWall(wall);
        try
        {
            return _players.Any(p => !p.Finished && !Board.HasPathToGoal(p.Position, p.IsGoal))
                ? "목표까지 가는 길을 완전히 막을 수 없습니다." : null;
        }
        finally { Board.RemoveWall(wall); }
    }

    public bool TryPlaceWall(Wall wall, out string error)
    {
        error = "";
        if (Winner != null) { error = GameOverMessage; return false; }
        var team = GetTeam(CurrentPlayer.Team);
        if ((IsTeamGame ? team.WallsLeft : CurrentPlayer.WallsLeft) <= 0)
        { error = "남은 벽이 없습니다."; return false; }
        if (IsTeamGame && team.WallUsedThisTurn)
        { error = "이번 턴에 팀의 벽을 이미 설치했습니다."; return false; }
        var invalid = CheckWall(wall);
        if (invalid != null) { error = invalid; return false; }
        Board.AddWall(wall);
        if (IsTeamGame) { team.WallsLeft--; team.WallUsedThisTurn = true; SyncWalls(team); }
        else CurrentPlayer.WallsLeft--;
        LastWall = wall;
        _history.Add(new(TurnCount, CurrentPlayer, $"벽 설치 {wall}"));
        EndTurn();
        return true;
    }

    public bool TryUseItem(ItemKind item, Wall? target, out string error)
    {
        error = "";
        if (Winner != null) { error = GameOverMessage; return false; }
        var team = GetTeam(CurrentPlayer.Team);
        if (!IsTeamGame || !Enum.IsDefined(item) || !team.Inventory.Contains(item))
        { error = "보유하지 않은 아이템입니다."; return false; }
        if (team.ActiveEffect != null || team.ItemUsedThisTurn)
        { error = "활성 효과가 남아 있거나 이번 턴에 아이템을 사용했습니다."; return false; }
        if (item == ItemKind.RecoverWall && (target == null || !Board.Walls.Contains(target.Value)))
        { error = "회수할 벽을 선택하세요."; return false; }
        switch (item)
        {
            case ItemKind.AddWalls: team.WallsLeft += 2; break;
            case ItemKind.RecoverWall:
                Board.RemoveWall(target!.Value);
                team.WallsLeft++;
                if (LastWall == target) LastWall = null;
                break;
            default: team.ActiveEffect = item; break;
        }
        team.Inventory.Remove(item);
        team.ItemUsedThisTurn = true;
        SyncWalls(team);
        _history.Add(new(TurnCount, CurrentPlayer, $"아이템 사용 {item}"));
        EndTurn();
        return true;
    }

    private void SyncWalls(TeamState team)
    {
        foreach (var player in _players.Where(p => p.Team == team.Id)) player.WallsLeft = team.WallsLeft;
    }

    private void CollectBox(TeamState team, Position position)
    {
        if (!_randomBoxes.Remove(position) || team.Inventory.Count >= InventoryCapacity) return;
        var item = ItemDraw.Draw(team, Board.Walls.Count > 0, _random);
        if (item != null) team.Inventory.Add(item.Value);
    }
    public void EndByForfeit(Player winner)
    {
        if (Winner != null) return;
        Winner = winner;
        WinningTeam = winner.Team;
    }

    private bool HasLegalAction()
    {
        var team = GetTeam(CurrentPlayer.Team);
        var pawns = IsTeamGame ? _players.Where(p => p.Team == team.Id && !p.Finished) : new[] { CurrentPlayer };
        if (pawns.Any(p => GetValidMoves(p).Count > 0 || GetSpecialMoves(p).Count > 0)) return true;
        if (IsTeamGame && team.ActiveEffect == null && !team.ItemUsedThisTurn
            && team.Inventory.Any(i => i != ItemKind.RecoverWall || Board.Walls.Count > 0)) return true;
        if ((IsTeamGame ? team.WallsLeft <= 0 || team.WallUsedThisTurn : CurrentPlayer.WallsLeft <= 0)) return false;
        for (int row = 0; row < Board.WallGridSize; row++)
        for (int col = 0; col < Board.WallGridSize; col++)
        foreach (var orientation in Enum.GetValues<WallOrientation>())
            if (CheckWall(new Wall(row, col, orientation)) == null) return true;
        return false;
    }

    public bool TryDebugSpawnItem(int playerId, ItemKind item, out string error)
    {
        error = "";
        if (Winner != null) { error = GameOverMessage; return false; }
        var player = _players.FirstOrDefault(p => p.Id == playerId);
        if (!IsTeamGame || !Enum.IsDefined(item) || player == null || !player.Connected)
        { error = "현재 사용할 수 없는 명령입니다."; return false; }
        var inventory = GetTeam(player.Team).Inventory;
        // 차례와 자원을 그대로 둬야 원하는 상태에서 아이템 동작을 반복 검증할 수 있다.
        if (inventory.Count == 0) inventory.Add(item);
        else inventory[0] = item;
        return true;
    }

    public bool TryDebugSkipTurn(out string error)
    {
        error = "";
        if (Winner != null) { error = GameOverMessage; return false; }
        _history.Add(new(TurnCount, CurrentPlayer, "차례 종료"));
        // 라운드 경계와 박스 갱신은 정상 행동과 같은 흐름을 따른다.
        EndTurn();
        return true;
    }

    private void EndTurn()
    {
        AdvanceSeat();
        if (!IsTeamGame) return;
        // 합법 행동이 전혀 없는 좌석만 자동 넘김한다. 정상 자리의 선택권은 보존한다.
        while (Winner == null && !HasLegalAction())
        {
            _history.Add(new(TurnCount, CurrentPlayer, "합법 행동 없음: 자동 넘김"));
            AdvanceSeat();
        }
    }

    private void AdvanceSeat()
    {
        CurrentIndex = (CurrentIndex + 1) % _players.Count;
        if (!IsTeamGame) { TurnCount++; return; }
        if (CurrentIndex != 0) return;
        CompletedRounds++;
        TurnCount = CompletedRounds + 1;
        foreach (var team in _teams)
        { team.WallUsedThisTurn = false; team.ItemUsedThisTurn = false; }
        if (CompletedRounds % BoxRefreshRounds == 0) RefreshBoxes();
    }

    private void RefreshBoxes()
    {
        _randomBoxes.Clear();
        foreach (var position in new RandomBoxSpawner(Board, _players, _random).Spawn())
            _randomBoxes.Add(position);
    }
    public GameSnapshot ToSnapshot(int historyLimit = 20) => new(
        _players.Select(p => new PlayerSnapshot(p.Id, p.Name, p.Symbol, p.Position, p.Goal,
            p.MaxWalls, p.WallsLeft, p.Team, p.Finished, p.Connected)).ToList(),
        Board.Walls.ToList(), CurrentIndex, TurnCount, LastWall, Winner?.Id,
        _history.TakeLast(historyLimit).Select(h => new HistorySnapshot(h.Turn, h.Player.Id, h.Text)).ToList(),
        IsTeamGame, _teams.Select(t => new TeamSnapshot(t.Id, t.WallsLeft, t.Inventory.ToList(),
            t.ActiveEffect, t.WallUsedThisTurn, t.ItemUsedThisTurn)).ToList(),
        _randomBoxes.ToList(), WinningTeam, CompletedRounds);

    public static Game FromSnapshot(GameSnapshot s, IGameRandom? random = null)
    {
        var players = s.Players.Select(p => new Player(p.Id, p.Name, p.Symbol, p.Position, p.Goal, p.MaxWalls)
        { WallsLeft = p.WallsLeft, Team = p.Team ?? (p.Id % 2 == 1 ? TeamId.A : TeamId.B),
          Finished = p.Finished, Connected = p.Connected });
        var game = new Game(players, random)
        { CurrentIndex = s.CurrentIndex, TurnCount = s.TurnCount, LastWall = s.LastWall,
          IsTeamGame = s.IsTeamGame, WinningTeam = s.WinningTeam, CompletedRounds = s.CompletedRounds };
        foreach (var wall in s.Walls) game.Board.AddWall(wall);
        foreach (var box in s.RandomBoxes ?? new()) game._randomBoxes.Add(box);
        foreach (var state in s.Teams ?? new())
        {
            var team = game.GetTeam(state.Id);
            team.WallsLeft = state.WallsLeft;
            team.Inventory.AddRange(state.Inventory);
            team.ActiveEffect = state.ActiveEffect;
            team.WallUsedThisTurn = state.WallUsedThisTurn;
            team.ItemUsedThisTurn = state.ItemUsedThisTurn;
        }
        game.Winner = game._players.FirstOrDefault(p => p.Id == s.WinnerId);
        foreach (var h in s.History)
        {
            var player = game._players.FirstOrDefault(p => p.Id == h.PlayerId);
            if (player != null) game._history.Add(new(h.Turn, player, h.Text));
        }
        return game;
    }
}
