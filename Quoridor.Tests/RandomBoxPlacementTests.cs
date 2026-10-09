using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public class RandomBoxPlacementTests
{
    private sealed class Rolls(params int[] values) : IGameRandom
    {
        private readonly Queue<int> _values = new(values);
        public List<int> Bounds { get; } = new();
        public int Next(int exclusiveMax)
        {
            Bounds.Add(exclusiveMax);
            int result = _values.Count == 0 ? 0 : _values.Dequeue();
            Assert.InRange(result, 0, exclusiveMax - 1);
            return result;
        }
    }

    private static Game Centered()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        game.Players[0].Position = P("e5");
        game.Players[1].Position = P("e4");
        game.Players[2].Finished = true;
        game.Players[3].Finished = true;
        return game;
    }

    [Theory]
    [InlineData(69, true)]
    [InlineData(70, false)]
    public void 같은_거리_내_70대30_분류는_동률을_기준팀에_포함한다(int favorRoll, bool favored)
    {
        var game = Centered();
        var boxes = new RandomBoxSpawner(game.Board, game.Players, new Rolls(1, favorRoll, 0)).Spawn();
        var box = boxes.First();
        int aDistance = Math.Abs(box.Row - 4) + Math.Abs(box.Col - 4);
        int bDistance = Math.Abs(box.Row - 3) + Math.Abs(box.Col - 4);
        Assert.Equal(2, aDistance);
        Assert.Equal(favored, aDistance <= bDistance);
    }

    [Fact]
    public void 선택한_조건의_후보가_없으면_반대_분류로_생성한다()
    {
        var game = Centered();
        // A와 거리 1인 빈칸은 모두 A가 더 가깝지만 반대 분류를 추첨한다.
        var boxes = new RandomBoxSpawner(game.Board, game.Players, new Rolls(0, 99, 0)).Spawn();
        var box = boxes.First();
        int aDistance = Math.Abs(box.Row - 4) + Math.Abs(box.Col - 4);
        int bDistance = Math.Abs(box.Row - 3) + Math.Abs(box.Col - 4);
        Assert.Equal(1, aDistance);
        Assert.True(aDistance <= bDistance);
    }

    [Fact]
    public void 완주한_말과_점유는_거리_계산에서_제외하되_점유칸에_생성하지_않는다()
    {
        var game = Centered();
        game.Players[2].Position = P("e4");
        var boxes = new RandomBoxSpawner(game.Board, game.Players, new Rolls(1, 0, 0)).Spawn();
        var box = boxes.First();
        Assert.Equal(2, Math.Abs(box.Row - 4) + Math.Abs(box.Col - 4));
        Assert.DoesNotContain(P("e4"), boxes);
        Assert.DoesNotContain(P("e5"), boxes);
        Assert.Equal(2, boxes.Count);
    }

    [Fact]
    public void 거리_제한_해제는_거리_가중치_추첨을_생략한다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        game.Players[0].Position = P("a1");
        game.Players[2].Position = P("b1");
        foreach (var wall in new[] { "a1h", "c1h", "e1h", "g1h" }) game.Board.AddWall(W(wall));
        var random = new Rolls();
        var boxes = new RandomBoxSpawner(game.Board, game.Players, random).Spawn();
        Assert.Equal(100, random.Bounds[0]);
        Assert.Equal(2, boxes.Count);
    }

    [Fact]
    public void 벽이_없어도_벽_무시는_추첨되며_회수는_제외한다()
    {
        var item = ItemDraw.Draw(new TeamState(TeamId.A), false, new Rolls(2));
        Assert.Equal(ItemKind.IgnoreWall, item);
        var random = new Rolls(4);
        Assert.Equal(ItemKind.RecoverWall, ItemDraw.Draw(new TeamState(TeamId.A), true, random));
        Assert.Equal(new[] { 5 }, random.Bounds);
    }
}
