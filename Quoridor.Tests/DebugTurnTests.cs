using Quoridor.Core;

namespace Quoridor.Tests;

public sealed class DebugTurnTests
{
    [Fact]
    public void 넘김은_말과_팀자원을_보존하고_다음_좌석으로_진행한다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        var team = game.GetTeam(TeamId.A);
        team.ActiveEffect = ItemKind.IgnoreWall;
        team.Inventory.Add(ItemKind.Diagonal);
        team.WallUsedThisTurn = true;
        team.ItemUsedThisTurn = true;
        var positions = game.Players.Select(p => p.Position).ToArray();
        Assert.True(game.TryDebugSkipTurn(out var error), error);
        Assert.Equal(1, game.CurrentIndex);
        Assert.Equal(0, game.CompletedRounds);
        Assert.Equal(positions, game.Players.Select(p => p.Position));
        Assert.Equal(10, team.WallsLeft);
        Assert.Equal(ItemKind.IgnoreWall, team.ActiveEffect);
        Assert.Equal(new[] { ItemKind.Diagonal }, team.Inventory);
        Assert.True(team.WallUsedThisTurn);
        Assert.True(team.ItemUsedThisTurn);
        Assert.Equal("차례 종료", Assert.Single(game.History).Text);
    }

    [Fact]
    public void 네_좌석을_넘기면_라운드_사용제한을_초기화한다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        foreach (var team in game.Teams)
        {
            team.WallUsedThisTurn = true;
            team.ItemUsedThisTurn = true;
        }
        for (int i = 0; i < 4; i++) Assert.True(game.TryDebugSkipTurn(out _));
        Assert.Equal(0, game.CurrentIndex);
        Assert.Equal(1, game.CompletedRounds);
        Assert.Equal(2, game.TurnCount);
        Assert.All(game.Teams, team =>
        {
            Assert.False(team.WallUsedThisTurn);
            Assert.False(team.ItemUsedThisTurn);
        });
    }

    [Fact]
    public void 네_라운드_넘김도_정상적으로_박스를_생성한다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        for (int i = 0; i < 16; i++) Assert.True(game.TryDebugSkipTurn(out _));
        Assert.Equal(4, game.CompletedRounds);
        Assert.Equal(2, game.RandomBoxes.Count);
        Assert.Equal(16, game.History.Count);
    }

    [Fact]
    public void 종료된_게임은_넘길_수_없다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        game.EndByForfeit(game.CurrentPlayer);
        Assert.False(game.TryDebugSkipTurn(out var error));
        Assert.Contains("끝난", error);
        Assert.Equal(0, game.CurrentIndex);
        Assert.Empty(game.History);
    }
}
