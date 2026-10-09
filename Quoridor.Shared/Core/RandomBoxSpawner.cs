namespace Quoridor.Core;

/// <summary>추첨 규칙을 이동과 분리하여 서버와 테스트에서 같은 제외 조건을 적용한다.</summary>
public static class ItemDraw
{
    public static ItemKind? Draw(TeamState team, bool hasWalls, IGameRandom random)
    {
        var items = Enum.GetValues<ItemKind>().Where(i => !team.Inventory.Contains(i)
            && team.ActiveEffect != i && (i != ItemKind.RecoverWall || hasWalls)).ToList();
        return items.Count == 0 ? null : items[random.Next(items.Count)];
    }
}

public sealed class SystemGameRandom : IGameRandom
{
    public int Next(int exclusiveMax) => Random.Shared.Next(exclusiveMax);
}

/// <summary>벽을 반영한 최단거리와 팀별 가중치를 이용해 두 박스의 위치만 정한다.</summary>
public sealed class RandomBoxSpawner
{
    private const int MaximumWeightedDistance = 4;
    private const int FavorPercentage = 70;
    private readonly Board _board;
    private readonly IReadOnlyList<Player> _players;
    private readonly IGameRandom _random;

    public RandomBoxSpawner(Board board, IReadOnlyList<Player> players, IGameRandom random)
    {
        _board = board;
        _players = players;
        _random = random;
    }

    public IReadOnlyCollection<Position> Spawn()
    {
        var boxes = new HashSet<Position>();
        var distanceA = Distances(TeamId.A);
        var distanceB = Distances(TeamId.B);
        SpawnBox(distanceA, distanceB, boxes);
        SpawnBox(distanceB, distanceA, boxes);
        return boxes;
    }

    private Dictionary<Position, int> Distances(TeamId team)
    {
        var distances = new Dictionary<Position, int>();
        var queue = new Queue<Position>();
        foreach (var pawn in _players.Where(p => p.Team == team && !p.Finished))
            if (distances.TryAdd(pawn.Position, 0)) queue.Enqueue(pawn.Position);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var direction in Position.Directions)
            {
                var next = current.Offset(direction);
                if (!Board.IsInside(next) || _board.IsBlocked(current, next) || distances.ContainsKey(next)) continue;
                distances[next] = distances[current] + 1;
                queue.Enqueue(next);
            }
        }
        return distances;
    }

    private void SpawnBox(Dictionary<Position, int> own, Dictionary<Position, int> other, HashSet<Position> boxes)
    {
        var candidates = own.Keys.Where(p => p.Row > 0 && p.Row < Board.Size - 1
            && !_players.Any(pawn => !pawn.Finished && pawn.Position == p) && !boxes.Contains(p)).ToList();
        if (candidates.Count == 0) return;
        candidates = SelectDistance(candidates, own);
        bool favored = _random.Next(100) < FavorPercentage;
        var subset = candidates.Where(p => (own[p] <= other.GetValueOrDefault(p, int.MaxValue)) == favored).ToList();
        if (subset.Count > 0) candidates = subset;
        boxes.Add(candidates[_random.Next(candidates.Count)]);
    }

    private List<Position> SelectDistance(List<Position> candidates, Dictionary<Position, int> distances)
    {
        var available = Enumerable.Range(1, MaximumWeightedDistance)
            .Where(d => candidates.Any(p => distances[p] == d)).ToList();
        // 1~4 거리 후보가 없으면 전체 도달 가능 후보를 유지한다.
        if (available.Count == 0) return candidates;
        int roll = _random.Next(available.Sum());
        foreach (int distance in available)
        {
            if (roll < distance) return candidates.Where(p => distances[p] == distance).ToList();
            roll -= distance;
        }
        throw new InvalidOperationException("거리 추첨 결과가 올바르지 않습니다.");
    }
}
