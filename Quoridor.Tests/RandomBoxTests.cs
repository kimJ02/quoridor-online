using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public class RandomBoxTests
{
    private sealed class ControlledRandom(params int[] values) : IGameRandom
    {
        private readonly Queue<int> _values = new(values);
        public List<int> Bounds { get; } = new();
        public int Next(int exclusiveMax)
        {
            Bounds.Add(exclusiveMax);
            var value = _values.Count > 0 ? _values.Dequeue() : 0;
            Assert.InRange(value, 0, exclusiveMax - 1);
            return value;
        }
    }

    private static Game WithBoxes(string[] boxes, IGameRandom random)
    {
        var original = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        return Game.FromSnapshot(original.ToSnapshot() with
        {
            RandomBoxes = boxes.Select(P).ToList()
        }, random);
    }

    [Fact]
    public void 두_칸_이동은_활성_효과를_먼저_소모하고_두_박스를_순서대로_추첨한다()
    {
        var random = new ControlledRandom(1, 0);
        var game = WithBoxes(new[] { "d8", "d7" }, random);
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.DoubleMove;
        Assert.True(game.TryMove(1, P("d7"), true, out var error), error);
        var team = game.GetTeam(TeamId.A);
        Assert.Null(team.ActiveEffect);
        Assert.Equal(new[] { ItemKind.DoubleMove, ItemKind.Diagonal }, team.Inventory);
        Assert.Empty(game.RandomBoxes);
        Assert.Equal(new[] { 4, 3 }, random.Bounds);
    }

    [Fact]
    public void 인벤토리가_가득_차면_박스만_제거하고_난수를_사용하지_않는다()
    {
        var random = new ControlledRandom();
        var game = WithBoxes(new[] { "d8" }, random);
        var team = game.GetTeam(TeamId.A);
        team.Inventory.AddRange(new[] { ItemKind.Diagonal, ItemKind.AddWalls });
        Assert.True(game.TryMove(1, P("d8"), false, out _));
        Assert.Empty(game.RandomBoxes);
        Assert.Equal(2, team.Inventory.Count);
        Assert.Empty(random.Bounds);
    }

    [Fact]
    public void 대각선은_경유_박스를_획득하지_않는다()
    {
        var game = WithBoxes(new[] { "d8", "e8" }, new ControlledRandom());
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.Diagonal;
        Assert.True(game.TryMove(1, P("e8"), true, out _));
        Assert.Single(game.RandomBoxes);
        Assert.Contains(P("d8"), game.RandomBoxes);
        Assert.Single(game.GetTeam(TeamId.A).Inventory);
    }

    [Fact]
    public void 기본_점프는_뛰어넘은_칸의_박스를_획득하지_않는다()
    {
        var game = WithBoxes(new[] { "d8", "d7" }, new ControlledRandom());
        game.Players[2].Position = P("d8");
        Assert.True(game.TryMove(1, P("d7"), false, out _));
        Assert.Contains(P("d8"), game.RandomBoxes);
        Assert.Single(game.GetTeam(TeamId.A).Inventory);
    }

    [Fact]
    public void 인벤토리와_활성_중복_및_벽_없는_회수는_추첨에서_제외한다()
    {
        var random = new ControlledRandom();
        var game = WithBoxes(new[] { "d8" }, random);
        var team = game.GetTeam(TeamId.A);
        team.Inventory.Add(ItemKind.Diagonal);
        team.ActiveEffect = ItemKind.IgnoreWall;
        game.GetTeam(TeamId.B).Inventory.Add(ItemKind.DoubleMove);
        Assert.True(game.TryMove(1, P("d8"), false, out _));
        Assert.Equal(new[] { ItemKind.Diagonal, ItemKind.DoubleMove }, team.Inventory);
        Assert.Equal(new[] { 2 }, random.Bounds);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(3, 3)]
    [InlineData(6, 4)]
    public void 생성_거리는_1대2대3대4_가중치로_선정한다(int roll, int distance)
    {
        var original = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        var random = new ControlledRandom(roll, 0, 0, 0, 0, 0);
        var game = Game.FromSnapshot(original.ToSnapshot() with
        {
            CompletedRounds = 3, TurnCount = 4, CurrentIndex = 3
        }, random);
        Assert.True(game.TryMove(4, P("f2"), false, out _));
        Assert.Equal(2, game.RandomBoxes.Count);
        var aBox = game.RandomBoxes.First();
        int nearest = game.Players.Where(p => p.Team == TeamId.A)
            .Min(p => Math.Abs(p.Position.Row - aBox.Row) + Math.Abs(p.Position.Col - aBox.Col));
        Assert.Equal(distance, nearest);
        Assert.Equal(10, random.Bounds[0]);
    }

    [Fact]
    public void 네_칸_이내_후보가_없으면_도달_가능한_후보로_확장한다()
    {
        var original = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        original.Players[0].Position = P("a1");
        original.Players[2].Position = P("b1");
        original.Players[1].Position = P("a9");
        original.Players[3].Position = P("b9");
        foreach (var wall in new[] { "a1h", "c1h", "e1h", "g1h" })
            original.Board.AddWall(W(wall));
        var game = Game.FromSnapshot(original.ToSnapshot() with
        {
            CompletedRounds = 3, TurnCount = 4, CurrentIndex = 3
        }, new ControlledRandom());
        Assert.True(game.TryMove(4, P("b8"), false, out _));
        Assert.Equal(2, game.RandomBoxes.Count);
        // A팀은 i열을 거쳐야 중간 행에 닿으므로 모든 후보가 네 칸보다 멀다.
        Assert.All(game.RandomBoxes, box => Assert.InRange(box.Row, 1, 7));
        Assert.Equal(2, game.RandomBoxes.Distinct().Count());
    }

    [Fact]
    public void 갱신은_기존_박스를_없애고_인벤토리와_효과를_유지한다()
    {
        var game = WithBoxes(new[] { "a9" }, new ControlledRandom());
        var team = game.GetTeam(TeamId.A);
        team.Inventory.Add(ItemKind.AddWalls);
        team.ActiveEffect = ItemKind.IgnoreWall;
        game = Game.FromSnapshot(game.ToSnapshot() with
        {
            CompletedRounds = 7, TurnCount = 8, CurrentIndex = 3
        }, new ControlledRandom());
        Assert.True(game.TryMove(4, P("f2"), false, out _));
        Assert.DoesNotContain(P("a9"), game.RandomBoxes);
        Assert.Equal(2, game.RandomBoxes.Count);
        Assert.Contains(ItemKind.AddWalls, game.GetTeam(TeamId.A).Inventory);
        Assert.Equal(ItemKind.IgnoreWall, game.GetTeam(TeamId.A).ActiveEffect);
    }
}
