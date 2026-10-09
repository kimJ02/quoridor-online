using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

public class SimplifiedWallCommandTests
{
    [Theory]
    [InlineData("벽설치")]
    [InlineData("벽")]
    [InlineData("wall")]
    [InlineData("WALL")]
    [InlineData("w")]
    [InlineData("  wall  ")]
    public void 좌표_없는_벽_명령은_중앙의_가로_미리보기로_시작한다(string input)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.PlaceWall, command.Type);
        Assert.Equal(new Wall(3, 3, WallOrientation.Horizontal), command.Wall);
    }

    [Theory]
    [InlineData("벽설치 e3 가로", WallOrientation.Horizontal)]
    [InlineData("벽설치 E3V", WallOrientation.Vertical)]
    [InlineData("wall e3 h", WallOrientation.Horizontal)]
    [InlineData("벽 e3 세로", WallOrientation.Vertical)]
    public void 좌표를_지정한_입력도_그_위치에서_미리보기를_시작한다(string input, WallOrientation orientation)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.PlaceWall, command.Type);
        Assert.Equal(new Wall(2, 4, orientation), command.Wall);
    }

    [Theory]
    [InlineData("벽회수")]
    [InlineData("recoverwall")]
    [InlineData("사용 벽회수")]
    [InlineData("벽설치 e3")]
    [InlineData("wall 세로")]
    public void 대상이_필요한_기존_명령은_자동으로_중앙_대상을_지정하지_않는다(string input)
        => Assert.Equal(CommandType.Invalid, CommandParser.Parse(input).Type);

    [Fact]
    public void 번호로_선택한_벽_회수는_명시적인_대상이_있어야_한다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        game.GetTeam(TeamId.A).Inventory.Add(ItemKind.RecoverWall);
        var command = CommandParser.Parse("아이템 1");

        Assert.Equal(CommandType.UseItem, command.Type);
        Assert.Null(command.ItemWall);
        Assert.False(ActionRequestFactory.TryCreate(game, 1, command, out var request, out var error));
        Assert.Null(request);
        Assert.Contains("벽 회수", error);
    }

    [Theory]
    [InlineData("` 1")]
    [InlineData("` e3")]
    public void 숨긴_명령의_잘못된_인자에는_일반_오류만_안내한다(string input)
        => Assert.Equal("알 수 없는 명령입니다. (도움말)", CommandParser.Parse(input).Error);
}
