using System.Text.Json;
using Quoridor.Core;

namespace Quoridor.Tests;

public sealed class DebugSpawnItemTests
{
    [Theory]
    [InlineData(ItemKind.Diagonal, 0)]
    [InlineData(ItemKind.DoubleMove, 0)]
    [InlineData(ItemKind.IgnoreWall, 0)]
    [InlineData(ItemKind.AddWalls, 0)]
    [InlineData(ItemKind.RecoverWall, 0)]
    [InlineData(ItemKind.Diagonal, 1)]
    [InlineData(ItemKind.DoubleMove, 1)]
    [InlineData(ItemKind.IgnoreWall, 1)]
    [InlineData(ItemKind.AddWalls, 1)]
    [InlineData(ItemKind.RecoverWall, 1)]
    [InlineData(ItemKind.Diagonal, 2)]
    [InlineData(ItemKind.DoubleMove, 2)]
    [InlineData(ItemKind.IgnoreWall, 2)]
    [InlineData(ItemKind.AddWalls, 2)]
    [InlineData(ItemKind.RecoverWall, 2)]
    public void 첫_슬롯만_추가하거나_교체한다(ItemKind item, int inventoryCount)
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        var team = game.GetTeam(TeamId.B);
        for (int i = 0; i < inventoryCount; i++) team.Inventory.Add(ItemKind.AddWalls);
        Assert.False(game.CanAct(2));
        Assert.True(game.TryDebugSpawnItem(2, item, out var error), error);
        Assert.Equal(Math.Max(1, inventoryCount), team.Inventory.Count);
        Assert.Equal(item, team.Inventory[0]);
        if (inventoryCount == 2) Assert.Equal(ItemKind.AddWalls, team.Inventory[1]);
        Assert.Empty(game.GetTeam(TeamId.A).Inventory);
    }

    [Fact]
    public void 주입은_다른_게임상태와_난수를_변경하지_않는다()
    {
        var random = new SeededGameRandom(123);
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2", random);
        for (int i = 0; i < 16; i++) Assert.True(game.TryDebugSkipTurn(out _));
        Assert.True(game.TryPlaceWall(new Wall(3, 3, WallOrientation.Horizontal), out _));
        var team = game.GetTeam(TeamId.A);
        team.ActiveEffect = ItemKind.IgnoreWall;
        team.ItemUsedThisTurn = true;
        team.Inventory.Add(ItemKind.Diagonal);
        var before = game.ToSnapshot();
        var seed = random.State;
        Assert.True(game.TryDebugSpawnItem(3, ItemKind.RecoverWall, out var error), error);
        var after = game.ToSnapshot();
        // 보관함 차이만 제거한 뒤 전체 스냅샷을 비교해 부수 효과를 검증한다.
        after.Teams![0].Inventory.Clear();
        after.Teams[0].Inventory.AddRange(before.Teams![0].Inventory);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(after));
        Assert.Equal(seed, random.State);
    }

    [Theory]
    [InlineData(0, ItemKind.Diagonal)]
    [InlineData(99, ItemKind.Diagonal)]
    [InlineData(1, (ItemKind)(-1))]
    [InlineData(1, (ItemKind)5)]
    public void 참가자와_아이템을_검증한다(int playerId, ItemKind item)
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        var before = JsonSerializer.Serialize(game.ToSnapshot());
        Assert.False(game.TryDebugSpawnItem(playerId, item, out var error));
        Assert.NotEmpty(error);
        Assert.Equal(before, JsonSerializer.Serialize(game.ToSnapshot()));
    }

    [Fact]
    public void 연결이_끊긴_참가자는_주입할_수_없다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        game.SetConnected(1, false);
        Assert.False(game.TryDebugSpawnItem(1, ItemKind.AddWalls, out _));
        Assert.Empty(game.GetTeam(TeamId.A).Inventory);
    }

    [Fact]
    public void 두_명_게임에서는_주입할_수_없다()
    {
        var game = Game.CreateTwoPlayer("1", "2");
        Assert.False(game.TryDebugSpawnItem(1, ItemKind.AddWalls, out _));
        Assert.Empty(game.GetTeam(TeamId.A).Inventory);
    }

    [Fact]
    public void 끝난_게임에서는_주입할_수_없다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        game.EndByForfeit(game.CurrentPlayer);
        Assert.False(game.TryDebugSpawnItem(1, ItemKind.AddWalls, out var error));
        Assert.Contains("끝난", error);
        Assert.Empty(game.GetTeam(TeamId.A).Inventory);
    }
}
