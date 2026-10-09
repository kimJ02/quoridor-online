using System.Text.Json;
using Quoridor.Client.UI;
using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public class WallPreviewTests
{
    [Theory]
    [InlineData(ConsoleKey.W, "e2h")]
    [InlineData(ConsoleKey.S, "e4h")]
    [InlineData(ConsoleKey.A, "d3h")]
    [InlineData(ConsoleKey.D, "f3h")]
    public void 이동키는_벽_기준점을_한_칸_옮긴다(ConsoleKey key, string expected)
    {
        var preview = new WallPreview(W("e3h"));
        preview.HandleKey(key);
        Assert.Equal(W(expected), preview.Wall);
    }

    [Theory]
    [InlineData("a1h", ConsoleKey.W)]
    [InlineData("a1v", ConsoleKey.A)]
    [InlineData("h8h", ConsoleKey.S)]
    [InlineData("h8v", ConsoleKey.D)]
    public void 이동은_벽_기준점_경계를_넘지_않는다(string wall, ConsoleKey key)
    {
        var preview = new WallPreview(W(wall));
        preview.HandleKey(key);
        Assert.Equal(W(wall), preview.Wall);
    }

    [Fact]
    public void 회전은_같은_기준점에서_방향만_바꾼다()
    {
        var preview = new WallPreview(W("e3h"));
        preview.HandleKey(ConsoleKey.R);
        Assert.Equal(W("e3v"), preview.Wall);
        Assert.Equal("세로 e3: e3·e4 오른쪽", preview.Description);
        preview.HandleKey(ConsoleKey.R);
        Assert.Equal(W("e3h"), preview.Wall);
        Assert.Equal("가로 e3: e3·f3 아래", preview.Description);
    }

    [Fact]
    public void 그외_키는_벽을_바꾸지_않는다()
    {
        var preview = new WallPreview(W("e3h"));
        preview.HandleKey(ConsoleKey.Enter);
        Assert.Equal(W("e3h"), preview.Wall);
    }

    [Fact]
    public void 설치_가능_검사는_자원_차례_기록_원본을_변경하지_않는다()
    {
        var game = TeamGame();
        game.GetTeam(TeamId.A).Inventory.Add(ItemKind.Diagonal);
        string before = Snapshot(game);
        var preview = new WallPreview(W("e3h"));
        Assert.True(preview.CanConfirm(game, 1, out var error), error);
        Assert.True(preview.CanConfirm(game, 1, out error), error);
        Assert.Equal(before, Snapshot(game));
        Assert.Empty(game.History);
        Assert.Null(game.LastWall);
    }

    [Fact]
    public void 다른_좌석의_차례에서는_확정할_수_없다()
    {
        var preview = new WallPreview(W("e3h"));
        Assert.False(preview.CanConfirm(TeamGame(), 2, out _));
        Assert.False(preview.CanConfirm(TeamGame(), 3, out _));
    }

    [Fact]
    public void 연결이_끊긴_팀원의_차례는_같은_팀이_대신_확정할_수_있다()
    {
        var game = TeamGame();
        game.SetConnected(1, false);
        Assert.True(new WallPreview(W("e3h")).CanConfirm(game, 3, out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 벽_자원이나_팀_설치_횟수가_부족하면_확정을_거절한다(bool alreadyUsed)
    {
        var game = TeamGame();
        game.GetTeam(TeamId.A).WallsLeft = alreadyUsed ? 10 : 0;
        game.GetTeam(TeamId.A).WallUsedThisTurn = alreadyUsed;
        var before = Snapshot(game);
        Assert.False(new WallPreview(W("e3h")).CanConfirm(game, 1, out var error));
        Assert.Equal(alreadyUsed ? "이번 턴에 팀의 벽을 이미 설치했습니다." : "남은 벽이 없습니다.", error);
        Assert.Equal(before, Snapshot(game));
    }

    [Theory]
    [InlineData("e3h")]
    [InlineData("d3h")]
    [InlineData("e3v")]
    public void 기존_벽과_겹치거나_교차하면_확정을_거절한다(string proposed)
    {
        var game = TeamGame();
        game.Board.AddWall(W("e3h"));
        var before = Snapshot(game);
        Assert.False(new WallPreview(W(proposed)).CanConfirm(game, 1, out _));
        Assert.Equal(before, Snapshot(game));
    }

    [Fact]
    public void 상대_말의_마지막_경로를_막는_벽은_확정을_거절한다()
    {
        var game = TeamGame();
        foreach (var wall in new[] { "a1h", "c1h", "e1h", "g1h" })
            game.Board.AddWall(W(wall));
        var before = Snapshot(game);
        Assert.False(new WallPreview(W("h1v")).CanConfirm(game, 1, out var error));
        Assert.Contains("길을 완전히 막을 수 없습니다", error);
        Assert.Equal(before, Snapshot(game));
    }

    private static Game TeamGame() => Game.CreateTeamGame("A1", "B1", "A2", "B2");
    private static string Snapshot(Game game) => JsonSerializer.Serialize(game.ToSnapshot());
}
