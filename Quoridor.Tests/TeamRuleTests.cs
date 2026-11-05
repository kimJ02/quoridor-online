using System.Text.Json;
using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public class TeamRuleTests
{
    private static Game NewTeamGame() => Game.CreateTeamGame("A1", "B1", "A2", "B2");

    private static void Move(Game game, int pawn, string destination, bool special = false)
    {
        Assert.True(game.TryMove(pawn, P(destination), special, out var error), error);
    }

[Fact]
    public void 시작은_네_좌석과_팀당_두_말_열_벽이다()
    {
        var game = NewTeamGame();
        Assert.True(game.IsTeamGame);
        Assert.Equal(new[] { "d9", "d1", "f9", "f1" }, game.Players.Select(p => p.Position.ToString()));
        Assert.Equal(new[] { TeamId.A, TeamId.B, TeamId.A, TeamId.B }, game.Players.Select(p => p.Team));
        Assert.All(game.Teams, t => Assert.Equal(10, t.WallsLeft));
        Assert.Empty(game.RandomBoxes);
        Assert.Equal(1, game.TurnCount);
    }

    [Fact]
    public void 팀원은_동일한_말을_조작하며_B2_이후에만_턴이_증가한다()
    {
        var game = NewTeamGame();
        Move(game, 3, "f8");
        Move(game, 2, "d2");
        Move(game, 3, "f7");
        Assert.Equal(1, game.TurnCount);
        Move(game, 4, "f2");
        Assert.Equal(2, game.TurnCount);
        Assert.Equal(1, game.CurrentPlayer.Id);
        Assert.Equal(P("f7"), game.Players[2].Position);
    }

    [Fact]
    public void 상대_말과_잘못된_번호는_상태를_변경하지_않는다()
    {
        var game = NewTeamGame();
        var before = JsonSerializer.Serialize(game.ToSnapshot());
        Assert.False(game.TryMove(2, P("d2"), false, out _));
        Assert.False(game.TryMove(99, P("d8"), false, out _));
        Assert.False(game.TryMove(1, P("d7"), false, out _));
        Assert.Equal(before, JsonSerializer.Serialize(game.ToSnapshot()));
    }

    [Fact]
    public void 완주한_말은_제거되고_다른_말까지_완주해야_승리한다()
    {
        var game = NewTeamGame();
        game.Players[0].Position = P("d2");
        game.Players[2].Position = P("f2");
        game.Players[3].Position = P("i5");
        game.Players[1].Position = P("a1");
        Move(game, 1, "d1");
        Assert.True(game.Players[0].Finished);
        Assert.Null(game.GetPlayerAt(P("d1")));
        Assert.Null(game.Winner);
        Move(game, 2, "a2");
        Move(game, 3, "f1");
        Assert.Equal(TeamId.A, game.WinningTeam);
        Assert.NotNull(game.Winner);
        Assert.False(game.TryPlaceWall(W("a4h"), out _));
    }

    [Fact]
    public void 같은_팀의_벽은_한_턴에_한_번만_놓는다()
    {
        var game = NewTeamGame();
        Assert.True(game.TryPlaceWall(W("a4h"), out _));
        Move(game, 2, "d2");
        Assert.False(game.TryPlaceWall(W("c4h"), out _));
        Assert.Equal(9, game.GetTeam(TeamId.A).WallsLeft);
        Assert.Single(game.Board.Walls);
        Move(game, 3, "f8");
        Move(game, 4, "f2");
        Assert.True(game.TryPlaceWall(W("c4h"), out _));
        Assert.Equal(8, game.GetTeam(TeamId.A).WallsLeft);
    }

    [Fact]
    public void 벽은_현재_조작하지_않는_상대_말의_경로도_보장한다()
    {
        var game = NewTeamGame();
        foreach (var wall in new[] { "a1h", "c1h", "e1h", "g1h" })
            game.Board.AddWall(W(wall));
        Assert.False(game.TryPlaceWall(W("h1v"), out _));
        Assert.Equal(4, game.Board.Walls.Count);
        Assert.Equal(10, game.GetTeam(TeamId.A).WallsLeft);
        Assert.Equal(1, game.CurrentPlayer.Id);
    }

    [Fact]
    public void 대각선_활성화는_행동을_사용하며_일반_이동에_소모되지_않는다()
    {
        var game = NewTeamGame();
        var team = game.GetTeam(TeamId.A);
        team.Inventory.Add(ItemKind.Diagonal);
        Assert.True(game.TryUseItem(ItemKind.Diagonal, null, out _));
        Assert.Empty(team.Inventory);
        Assert.Equal(ItemKind.Diagonal, team.ActiveEffect);
        Assert.Equal(2, game.CurrentPlayer.Id);
        Move(game, 2, "d2");
        Move(game, 1, "d8");
        Assert.Equal(ItemKind.Diagonal, team.ActiveEffect);
        Move(game, 4, "f2");
        Move(game, 1, "e7", true);
        Assert.Null(team.ActiveEffect);
    }

    [Fact]
    public void 대각선은_두_경로_모두_열려야_하고_경유_말은_무시한다()
    {
        var game = NewTeamGame();
        game.Players[0].Position = P("e5");
        game.Players[2].Position = P("f5");
        game.Players[1].Position = P("e4");
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.Diagonal;
        Assert.Contains(P("f4"), game.GetSpecialMoves(game.Players[0]));
        game.Board.AddWall(W("e4h"));
        Assert.DoesNotContain(P("f4"), game.GetSpecialMoves(game.Players[0]));
        Assert.False(game.TryMove(1, P("f4"), true, out _));
        Assert.Equal(ItemKind.Diagonal, game.GetTeam(TeamId.A).ActiveEffect);
    }

    [Fact]
    public void 두_칸_이동은_중간_말과_벽을_뛰어넘지_못한다()
    {
        var game = NewTeamGame();
        game.Players[0].Position = P("e5");
        game.Players[2].Position = P("e4");
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.DoubleMove;
        Assert.False(game.TryMove(1, P("e3"), true, out _));
        game.Players[2].Position = P("f9");
        game.Board.AddWall(W("e3h"));
        Assert.False(game.TryMove(1, P("e3"), true, out _));
        game.Board.RemoveWall(W("e3h"));
        Move(game, 1, "e3", true);
        Assert.Null(game.GetTeam(TeamId.A).ActiveEffect);
    }

    [Fact]
    public void 벽_무시는_실제_벽을_넘을_때만_성공한다()
    {
        var game = NewTeamGame();
        game.GetTeam(TeamId.A).ActiveEffect = ItemKind.IgnoreWall;
        Assert.False(game.TryMove(1, P("d8"), true, out _));
        Assert.Equal(1, game.CurrentPlayer.Id);
        game.Board.AddWall(W("d8h"));
        Move(game, 1, "d8", true);
        Assert.Null(game.GetTeam(TeamId.A).ActiveEffect);
        Assert.Single(game.Board.Walls);
    }

    [Fact]
    public void 벽_추가는_상한_없이_즉시_적용하고_같은_턴의_재사용은_거절한다()
    {
        var game = NewTeamGame();
        var team = game.GetTeam(TeamId.A);
        team.WallsLeft = 100;
        team.Inventory.Add(ItemKind.AddWalls);
        team.Inventory.Add(ItemKind.Diagonal);
        Assert.True(game.TryUseItem(ItemKind.AddWalls, null, out _));
        Assert.Equal(102, team.WallsLeft);
        Assert.Null(team.ActiveEffect);
        Move(game, 2, "d2");
        Assert.False(game.TryUseItem(ItemKind.Diagonal, null, out _));
        Assert.Contains(ItemKind.Diagonal, team.Inventory);
        Assert.Equal(3, game.CurrentPlayer.Id);
    }

    [Fact]
    public void 벽_회수는_대상이_없으면_아무것도_소모하지_않는다()
    {
        var game = NewTeamGame();
        var team = game.GetTeam(TeamId.A);
        team.Inventory.Add(ItemKind.RecoverWall);
        Assert.False(game.TryUseItem(ItemKind.RecoverWall, W("a4h"), out _));
        Assert.Contains(ItemKind.RecoverWall, team.Inventory);
        Assert.False(team.ItemUsedThisTurn);
        Assert.Equal(1, game.CurrentPlayer.Id);
        game.Board.AddWall(W("h7v"));
        Assert.True(game.TryUseItem(ItemKind.RecoverWall, W("h7v"), out _));
        Assert.Empty(game.Board.Walls);
        Assert.Equal(11, team.WallsLeft);
        Assert.Empty(team.Inventory);
        Assert.Null(team.ActiveEffect);
        Assert.Equal(2, game.CurrentPlayer.Id);
    }

    [Fact]
    public void 활성_효과가_남아_있으면_즉발도_거절한다()
    {
        var game = NewTeamGame();
        var team = game.GetTeam(TeamId.A);
        team.ActiveEffect = ItemKind.Diagonal;
        team.Inventory.Add(ItemKind.AddWalls);
        Assert.False(game.TryUseItem(ItemKind.AddWalls, null, out _));
        Assert.Equal(10, team.WallsLeft);
        Assert.Contains(ItemKind.AddWalls, team.Inventory);
        Assert.False(team.ItemUsedThisTurn);
    }

    [Fact]
    public void 이전_턴의_효과를_소모하면_같은_턴의_다른_팀원이_활성화한다()
    {
        var game = NewTeamGame();
        var team = game.GetTeam(TeamId.A);
        team.ActiveEffect = ItemKind.Diagonal;
        team.Inventory.Add(ItemKind.DoubleMove);
        Move(game, 1, "e8", true);
        Move(game, 2, "d2");
        Assert.True(game.TryUseItem(ItemKind.DoubleMove, null, out _));
        Assert.Equal(ItemKind.DoubleMove, team.ActiveEffect);
    }

    [Fact]
    public void 아군도_점프하며_세_말을_연속으로_뛰어넘지_않는다()
    {
        var game = NewTeamGame();
        game.Players[0].Position = P("e5");
        game.Players[2].Position = P("e4");
        game.Players[1].Position = P("e3");
        var moves = game.GetValidMoves(game.Players[0]);
        Assert.Contains(P("d4"), moves);
        Assert.Contains(P("f4"), moves);
        Assert.DoesNotContain(P("e2"), moves);
        Assert.DoesNotContain(P("e3"), moves);
    }

    [Fact]
    public void 한_팀원_이탈은_대리_행동을_허용하고_복귀하면_해제한다()
    {
        var game = NewTeamGame();
        game.SetConnected(1, false);
        Assert.Null(game.Winner);
        Assert.True(game.CanAct(3));
        Assert.False(game.CanAct(1));
        Assert.False(game.CanAct(2));
        game.SetConnected(1, true);
        Assert.True(game.CanAct(1));
        Assert.False(game.CanAct(3));
        game.SetConnected(1, false);
        game.SetConnected(3, false);
        Assert.Equal(TeamId.B, game.WinningTeam);
    }

    [Fact]
    public void 모든_팀_상태는_JSON_왕복에도_유지된다()
    {
        var game = NewTeamGame();
        var team = game.GetTeam(TeamId.A);
        team.Inventory.Add(ItemKind.DoubleMove);
        Assert.True(game.TryUseItem(ItemKind.DoubleMove, null, out _));
        game.SetConnected(3, false);
        game.Players[0].Finished = true;
        var json = JsonSerializer.Serialize(game.ToSnapshot());
        var copy = Game.FromSnapshot(JsonSerializer.Deserialize<GameSnapshot>(json)!);
        Assert.True(copy.IsTeamGame);
        Assert.Equal(ItemKind.DoubleMove, copy.GetTeam(TeamId.A).ActiveEffect);
        Assert.True(copy.GetTeam(TeamId.A).ItemUsedThisTurn);
        Assert.True(copy.Players[0].Finished);
        Assert.False(copy.Players[2].Connected);
        Assert.Equal(game.CurrentPlayer.Id, copy.CurrentPlayer.Id);
    }

    [Fact]
    public void 최초_박스는_두_턴_종료_후_빈_중간_행에_두_개_생긴다()
    {
        var game = NewTeamGame();
        for (int round = 0; round < 2; round++)
        {
            Move(game, 1, round % 2 == 0 ? "d8" : "d9");
            Move(game, 2, round % 2 == 0 ? "d2" : "d1");
            Move(game, 3, round % 2 == 0 ? "f8" : "f9");
            if (round < 1) Assert.Empty(game.RandomBoxes);
            Move(game, 4, round % 2 == 0 ? "f2" : "f1");
            if (round < 1) Assert.Empty(game.RandomBoxes); // 첫 주기 끝에는 아직 없음
        }
        Assert.Equal(3, game.TurnCount);
        Assert.Equal(2, game.RandomBoxes.Count);
        Assert.Equal(2, game.RandomBoxes.Distinct().Count());
        Assert.All(game.RandomBoxes, box =>
        {
            Assert.InRange(box.Row, 1, 7);
            Assert.Null(game.GetPlayerAt(box));
        });
    }
}
