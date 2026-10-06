namespace Quoridor.Core;

/// <summary>한 턴의 행동 기록</summary>
public record HistoryEntry(int Turn, Player Player, string Text);

/// <summary>
/// 게임 규칙과 진행 상태를 관리한다. 플레이어 수에 의존하지 않도록 작성되어 있어
/// 이후 4인 모드로 확장할 때 플레이어 목록만 바꿔 넣으면 된다.
/// </summary>
public class Game
{
    private const string GameOverMessage = "이미 끝난 게임입니다.";

    private readonly List<Player> _players;
    private readonly List<HistoryEntry> _history = new();

    public Board Board { get; } = new();
    public IReadOnlyList<Player> Players => _players;
    public IReadOnlyList<HistoryEntry> History => _history;
    public Wall? LastWall { get; private set; }
    public int CurrentIndex { get; private set; }
    public Player CurrentPlayer => _players[CurrentIndex];
    public Player? Winner { get; private set; }
    public int TurnCount { get; private set; } = 1;

    public Game(IEnumerable<Player> players)
    {
        _players = players.ToList();
        if (_players.Count < 2)
            throw new ArgumentException("플레이어는 최소 2명이어야 합니다.");
    }

    /// <summary>표준 1:1 쿼리도. 각자 벽 10개, 서로 반대편이 목표.</summary>
    public static Game CreateTwoPlayer(string name1, string name2)
    {
        const int walls = 10;
        int mid = Board.Size / 2;
        return new Game(new[]
        {
            new Player(1, name1, '1', new Position(Board.Size - 1, mid), GoalSide.Top, walls),
            new Player(2, name2, '2', new Position(0, mid), GoalSide.Bottom, walls),
        });
    }

    public Player? GetPlayerAt(Position p) => _players.FirstOrDefault(pl => pl.Position == p);

    private bool IsOccupied(Position p) => GetPlayerAt(p) != null;

    /// <summary>
    /// 플레이어가 이동할 수 있는 모든 칸.
    ///  - 상하좌우 1칸 (벽이 없을 때)
    ///  - 인접 칸에 말이 있으면 그 말을 뛰어넘어 직진
    ///  - 뛰어넘을 곳이 벽/보드 끝/다른 말로 막혀 있으면 그 말의 좌우(대각선)로 이동
    /// </summary>
    public HashSet<Position> GetValidMoves(Player player)
    {
        var result = new HashSet<Position>();
        var from = player.Position;

        foreach (var d in Position.Directions)
        {
            var adj = from.Offset(d);
            if (!Board.IsInside(adj) || Board.IsBlocked(from, adj))
                continue;

            if (!IsOccupied(adj))
            {
                result.Add(adj);
                continue;
            }

            // 인접 칸에 상대 말이 있음 → 점프 시도
            var jump = adj.Offset(d);
            if (Board.IsInside(jump) && !Board.IsBlocked(adj, jump) && !IsOccupied(jump))
            {
                result.Add(jump);
                continue;
            }

            // 직진 점프 불가 → 대각선(상대 말의 양옆)
            foreach (var side in Position.Directions)
            {
                bool perpendicular = side.dRow * d.dRow + side.dCol * d.dCol == 0;
                if (!perpendicular) continue;

                var diag = adj.Offset(side);
                if (Board.IsInside(diag) && !Board.IsBlocked(adj, diag) && !IsOccupied(diag))
                    result.Add(diag);
            }
        }

        return result;
    }

    public bool TryMove(Position target, out string error)
    {
        error = "";
        var player = CurrentPlayer;

        if (Winner != null)
        {
            error = GameOverMessage;
            return false;
        }
        if (!Board.IsInside(target))
        {
            error = "보드 밖의 칸입니다.";
            return false;
        }
        if (!GetValidMoves(player).Contains(target))
        {
            error = $"{target} 으로는 이동할 수 없습니다.";
            return false;
        }

        _history.Add(new HistoryEntry(TurnCount, player, $"이동 {player.Position} -> {target}"));
        player.Position = target;
        if (player.IsGoal(target))
            Winner = player;
        else
            EndTurn();
        return true;
    }

    public bool TryPlaceWall(Wall wall, out string error)
    {
        var player = CurrentPlayer;

        if (Winner != null)
        {
            error = GameOverMessage;
            return false;
        }
        if (player.WallsLeft <= 0)
        {
            error = "남은 벽이 없습니다.";
            return false;
        }

        var geometryError = Board.CheckWallGeometry(wall);
        if (geometryError != null)
        {
            error = geometryError;
            return false;
        }

        // 임시로 놓아 보고 모든 플레이어에게 길이 남아 있는지 확인
        Board.AddWall(wall);
        var trapped = _players.FirstOrDefault(p => !Board.HasPathToGoal(p.Position, p.IsGoal));
        if (trapped != null)
        {
            Board.RemoveWall(wall);
            error = $"{trapped.Name} 의 목표까지 가는 길을 완전히 막을 수 없습니다.";
            return false;
        }

        player.WallsLeft--;
        LastWall = wall;
        _history.Add(new HistoryEntry(TurnCount, player,
            $"{(wall.Orientation == WallOrientation.Horizontal ? "가로" : "세로")}벽 {wall}"));
        error = "";
        EndTurn();
        return true;
    }

    /// <summary>기권/연결 끊김 등으로 게임을 끝낸다.</summary>
    public void EndByForfeit(Player winner)
    {
        if (Winner == null)
            Winner = winner;
    }

    // ------------------------------------------------------------------
    //  네트워크 동기화
    // ------------------------------------------------------------------

    /// <summary>현재 상태를 전송용 스냅샷으로 만든다. 기록은 최근 historyLimit 개만 담는다.</summary>
    public GameSnapshot ToSnapshot(int historyLimit = 20) => new(
        _players.Select(p => new PlayerSnapshot(
            p.Id, p.Name, p.Symbol, p.Position, p.Goal, p.MaxWalls, p.WallsLeft)).ToList(),
        Board.Walls.ToList(),
        CurrentIndex,
        TurnCount,
        LastWall,
        Winner?.Id,
        _history.TakeLast(historyLimit)
                .Select(h => new HistorySnapshot(h.Turn, h.Player.Id, h.Text)).ToList());

    /// <summary>스냅샷으로부터 게임 상태를 복원한다. (클라이언트 화면 표시용)</summary>
    public static Game FromSnapshot(GameSnapshot s)
    {
        var players = s.Players.Select(p =>
            new Player(p.Id, p.Name, p.Symbol, p.Position, p.Goal, p.MaxWalls) { WallsLeft = p.WallsLeft });

        var game = new Game(players)
        {
            CurrentIndex = s.CurrentIndex,
            TurnCount = s.TurnCount,
            LastWall = s.LastWall,
        };
        foreach (var wall in s.Walls)
            game.Board.AddWall(wall);

        game.Winner = game._players.FirstOrDefault(p => p.Id == s.WinnerId);
        foreach (var h in s.History)
        {
            var player = game._players.FirstOrDefault(p => p.Id == h.PlayerId);
            if (player != null)
                game._history.Add(new HistoryEntry(h.Turn, player, h.Text));
        }
        return game;
    }

    private void EndTurn()
    {
        CurrentIndex = (CurrentIndex + 1) % _players.Count;
        TurnCount++;
    }
}
