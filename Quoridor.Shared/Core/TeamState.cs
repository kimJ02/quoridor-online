namespace Quoridor.Core;

public enum TeamId { A, B }
public enum ItemKind { Diagonal, DoubleMove, IgnoreWall, AddWalls, RecoverWall }

public sealed class TeamState
{
    public TeamId Id { get; }
    public int WallsLeft { get; set; } = 10;
    public List<ItemKind> Inventory { get; } = new();
    public ItemKind? ActiveEffect { get; set; }
    public bool WallUsedThisTurn { get; set; }
    public bool ItemUsedThisTurn { get; set; }
    public TeamState(TeamId id) => Id = id;
}

public interface IGameRandom
{
    int Next(int exclusiveMax);
}

/// <summary>규칙 테스트에서 같은 시드의 추첨을 재현하기 위한 난수 생성기.</summary>
public sealed class SeededGameRandom : IGameRandom
{
    public ulong State { get; set; }
    public SeededGameRandom(ulong seed) => State = seed == 0 ? 1 : seed;
    public int Next(int exclusiveMax)
    {
        if (exclusiveMax <= 0) throw new ArgumentOutOfRangeException(nameof(exclusiveMax));
        // 불완전한 마지막 구간을 버려 모듈러 편향을 방지한다.
        ulong limit = ulong.MaxValue - ulong.MaxValue % (ulong)exclusiveMax;
        ulong value;
        do
        {
            State ^= State << 13;
            State ^= State >> 7;
            State ^= State << 17;
            value = State;
        } while (value >= limit);
        return (int)(value % (ulong)exclusiveMax);
    }
}
