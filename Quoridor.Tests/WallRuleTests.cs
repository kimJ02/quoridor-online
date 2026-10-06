using Quoridor.Core;
using static Quoridor.Tests.TestHelper;

namespace Quoridor.Tests;

/// <summary>벽 설치 규칙: 개수, 겹침, 교차, 범위, 길 차단 금지</summary>
public class WallRuleTests
{
    [Fact]
    public void 벽을_놓으면_남은_벽이_줄고_차례가_넘어간다()
    {
        var game = NewGame();

        Assert.True(game.TryPlaceWall(W("e3h"), out _));

        Assert.Equal(9, game.Players[0].WallsLeft);
        Assert.Equal(2, game.CurrentPlayer.Id);
        Assert.Equal(W("e3h"), game.LastWall);
        Assert.Contains(W("e3h"), game.Board.Walls);
    }

    [Fact]
    public void 남은_벽이_없으면_놓을_수_없다()
    {
        var game = NewGame();
        game.Players[0].WallsLeft = 0;

        Assert.False(game.TryPlaceWall(W("e3h"), out var error));
        Assert.Equal("남은 벽이 없습니다.", error);
    }

    [Fact]
    public void 같은_자리에는_또_놓을_수_없다()
    {
        var game = NewGame();
        game.TryPlaceWall(W("e3h"), out _);

        Assert.False(game.TryPlaceWall(W("e3h"), out _));
    }

    [Theory]
    [InlineData("d3h")] // 왼쪽으로 반 칸 겹침
    [InlineData("f3h")] // 오른쪽으로 반 칸 겹침
    public void 가로벽끼리_겹치면_안_된다(string overlapping)
    {
        var game = NewGame();
        game.TryPlaceWall(W("e3h"), out _);

        Assert.False(game.TryPlaceWall(W(overlapping), out var error));
        Assert.StartsWith("다른 벽과 겹칩니다.", error);
        Assert.Contains("e3h", error); // 어느 벽과 겹쳤는지 알려준다
    }

    [Theory]
    [InlineData("e2v")] // 위로 반 칸 겹침
    [InlineData("e4v")] // 아래로 반 칸 겹침
    public void 세로벽끼리_겹치면_안_된다(string overlapping)
    {
        var game = NewGame();
        game.TryPlaceWall(W("e3v"), out _);

        Assert.False(game.TryPlaceWall(W(overlapping), out var error));
        Assert.StartsWith("다른 벽과 겹칩니다.", error);
        Assert.Contains("e3v", error);
    }

    [Fact]
    public void 바로_옆이면_겹치지_않으므로_놓을_수_있다()
    {
        var game = NewGame();
        game.TryPlaceWall(W("e3h"), out _);

        Assert.True(game.TryPlaceWall(W("g3h"), out _)); // e3h 는 e·f 열, g3h 는 g·h 열
    }

    [Fact]
    public void 같은_중심에서_십자로_교차하면_안_된다()
    {
        var game = NewGame();
        game.TryPlaceWall(W("e3h"), out _);

        Assert.False(game.TryPlaceWall(W("e3v"), out var error));
        Assert.StartsWith("다른 벽과 십자로 교차합니다.", error);
        Assert.Contains("e3h", error);
    }

    [Theory]
    [InlineData("a9h")] // 9행 아래는 보드 밖
    [InlineData("i1v")] // i열 오른쪽은 보드 밖
    public void 보드_가장자리에는_놓을_수_없다(string outside)
    {
        var game = NewGame();
        Assert.False(game.TryPlaceWall(W(outside), out _));
    }

    [Fact]
    public void 방향_값이_잘못된_벽은_거절한다()
    {
        // 조작된 클라이언트가 Orientation = 5 같은 값을 보내는 경우
        var game = NewGame();

        Assert.False(game.TryPlaceWall(new Wall(2, 4, (WallOrientation)5), out var error));
        Assert.Equal("벽 방향이 올바르지 않습니다.", error);
        Assert.Equal(10, game.Players[0].WallsLeft);
    }

    [Fact]
    public void 상대의_길을_완전히_막는_벽은_거절되고_아무것도_바뀌지_않는다()
    {
        var game = NewGame(); // 2번 말은 e1 에 있다
        foreach (var w in new[] { "a1h", "c1h", "e1h", "g1h" })
            game.Board.AddWall(W(w)); // 1행 a~h 아래를 막아 둠 (i열만 열림)

        // h1|i1 를 막으면 2번 말이 1행에 갇힌다
        Assert.False(game.TryPlaceWall(W("h1v"), out var error));

        Assert.Contains("길을 완전히 막을 수 없습니다", error);
        Assert.Equal(4, game.Board.Walls.Count);     // 임시로 놓았던 벽이 제거됨
        Assert.Equal(10, game.Players[0].WallsLeft); // 벽 개수 그대로
        Assert.Equal(1, game.CurrentPlayer.Id);      // 차례도 그대로
    }
}
