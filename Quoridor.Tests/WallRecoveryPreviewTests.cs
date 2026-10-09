using System.Text.Json;
using Quoridor.Client.UI;
using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

public class WallRecoveryPreviewTests
{
    [Theory]
    [InlineData(ConsoleKey.W, "d2h")]
    [InlineData(ConsoleKey.S, "d6h")]
    [InlineData(ConsoleKey.A, "b4v")]
    [InlineData(ConsoleKey.D, "f4v")]
    public void 모든_이동키는_해당_방향의_실제_벽만_선택한다(ConsoleKey key, string expected)
    {
        var game = RecoveryGame("d4h", "d2h", "d6h", "b4v", "f4v");
        var preview = Create(game, "d4h");
        preview.HandleKey(key);
        Assert.Equal(W(expected), preview.SelectedWall);
        Assert.Contains(preview.SelectedWall!.Value, game.Board.Walls);
    }

    [Fact]
    public void 가까운_벽을_우선하고_거리가_같으면_이동축에서_덜_벗어난_벽을_선택한다()
    {
        var game = RecoveryGame("d4h", "d1h", "b3h", "c2h");
        var preview = Create(game, "d4h");
        preview.HandleKey(ConsoleKey.W);
        Assert.Equal(W("c2h"), preview.SelectedWall);
    }

    [Fact]
    public void 동률인_벽은_추가된_순서와_무관하게_선택된다()
    {
        var firstGame = RecoveryGame("d4h", "e2h", "c2v");
        var secondGame = RecoveryGame("c2v", "e2h", "d4h");
        var first = Create(firstGame, "d4h");
        var second = Create(secondGame, "d4h");
        first.HandleKey(ConsoleKey.W);
        second.HandleKey(ConsoleKey.W);
        Assert.Equal(W("c2v"), first.SelectedWall);
        Assert.Equal(first.SelectedWall, second.SelectedWall);
    }

    [Theory]
    [InlineData(ConsoleKey.W)]
    [InlineData(ConsoleKey.S)]
    [InlineData(ConsoleKey.A)]
    [InlineData(ConsoleKey.D)]
    [InlineData(ConsoleKey.R)]
    [InlineData(ConsoleKey.Enter)]
    public void 이동할_벽이_없거나_지원하지_않는_키면_선택이_유지된다(ConsoleKey key)
    {
        var preview = Create(RecoveryGame("d4h"));
        preview.HandleKey(key);
        Assert.Equal(W("d4h"), preview.SelectedWall);
    }

    [Fact]
    public void 첫_선택은_마지막_설치된_벽을_우선한다()
    {
        var game = RecoveryGame("a1h");
        Assert.True(game.TryPlaceWall(W("d4v"), out _));
        Assert.True(game.TryDebugSkipTurn(out _));
        Assert.True(game.TryDebugSkipTurn(out _));
        Assert.True(game.TryDebugSkipTurn(out _));
        var preview = Create(game);
        Assert.Equal(W("d4v"), preview.SelectedWall);
        Assert.Equal("d4 세로", preview.Description);
    }

    [Fact]
    public void 마지막_벽이_없으면_좌표순으로_첫_벽을_선택한다()
    {
        var preview = Create(RecoveryGame("f6v", "b2v", "a2h"));
        Assert.Equal(W("a2h"), preview.SelectedWall);
    }

    [Fact]
    public void 갱신은_기존_선택을_유지하고_사라진_선택은_첫_벽으로_바꾼다()
    {
        var game = RecoveryGame("d4h", "b2v");
        var preview = Create(game, "d4h");
        game.Board.AddWall(W("a1h"));
        preview.Refresh(game);
        Assert.Equal(W("d4h"), preview.SelectedWall);
        game.Board.RemoveWall(W("d4h"));
        preview.Refresh(game);
        Assert.Equal(W("a1h"), preview.SelectedWall);
        game.Board.RemoveWall(W("a1h"));
        game.Board.RemoveWall(W("b2v"));
        preview.Refresh(game);
        Assert.Null(preview.SelectedWall);
        preview.HandleKey(ConsoleKey.D);
        Assert.False(preview.CanConfirm(game, 1, out _));
    }

    [Fact]
    public void 생성과_선택과_확정검사는_원본_차례_자원_벽을_소비하지_않는다()
    {
        var game = RecoveryGame("d4h", "d2h");
        string before = Snapshot(game);
        var preview = Create(game);
        preview.HandleKey(ConsoleKey.S);
        Assert.True(preview.CanConfirm(game, 1, out var error), error);
        Assert.True(preview.CanConfirm(game, 1, out error), error);
        Assert.Equal(before, Snapshot(game));
        Assert.Empty(game.History);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 아이템_사용제한은_시작과_확정에서_모두_검사한다(bool active)
    {
        var game = RecoveryGame("d4h");
        var preview = Create(game);
        var team = game.GetTeam(TeamId.A);
        team.ActiveEffect = active ? ItemKind.Diagonal : null;
        team.ItemUsedThisTurn = !active;
        Assert.False(WallRecoveryPreview.TryCreate(game, 1, 1, out _, out _));
        Assert.False(preview.CanConfirm(game, 1, out _));
    }

    [Fact]
    public void 인벤토리_번호가_다른_아이템으로_바뀌면_확정을_거절한다()
    {
        var game = RecoveryGame("d4h");
        var preview = Create(game);
        game.GetTeam(TeamId.A).Inventory[0] = ItemKind.AddWalls;
        Assert.False(preview.CanConfirm(game, 1, out _));
    }

    [Fact]
    public void 선택한_벽이_사라지면_갱신_전_확정을_거절한다()
    {
        var game = RecoveryGame("d4h");
        var preview = Create(game);
        game.Board.RemoveWall(W("d4h"));
        Assert.False(preview.CanConfirm(game, 1, out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void 없는_아이템_번호는_시작할_수_없다(int slot)
    {
        Assert.False(WallRecoveryPreview.TryCreate(RecoveryGame("d4h"), 1, slot, out var preview, out _));
        Assert.Null(preview);
    }

    [Fact]
    public void 설치된_벽이_없으면_친절한_안내와_함께_시작을_거절한다()
    {
        Assert.False(WallRecoveryPreview.TryCreate(RecoveryGame(), 1, 1, out _, out var error));
        Assert.Contains("설치된 벽", error);
    }

    [Fact]
    public void 다른_차례는_거절하고_연결이_끊긴_팀원의_대행은_허용한다()
    {
        var game = RecoveryGame("d4h");
        Assert.False(WallRecoveryPreview.TryCreate(game, 2, 1, out _, out _));
        Assert.False(WallRecoveryPreview.TryCreate(game, 3, 1, out _, out _));
        game.SetConnected(1, false);
        Assert.True(WallRecoveryPreview.TryCreate(game, 3, 1, out var preview, out _));
        Assert.True(preview!.CanConfirm(game, 3, out _));
    }

    private static Game RecoveryGame(params string[] walls)
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        game.GetTeam(TeamId.A).Inventory.Add(ItemKind.RecoverWall);
        foreach (string wall in walls) game.Board.AddWall(W(wall));
        return game;
    }

    private static WallRecoveryPreview Create(Game game, string? selectedWall = null)
    {
        if (selectedWall != null)
            game = Game.FromSnapshot(game.ToSnapshot() with { LastWall = W(selectedWall) });
        Assert.True(WallRecoveryPreview.TryCreate(game, 1, 1, out var preview, out var error), error);
        return preview!;
    }

    private static string Snapshot(Game game) => JsonSerializer.Serialize(game.ToSnapshot());
}
