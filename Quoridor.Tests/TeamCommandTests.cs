using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

public class TeamCommandTests
{
    [Theory]
    [InlineData("move 1 d8", 1, false)]
    [InlineData("special 3 e7", 3, true)]
    public void 공동_말과_이동_방식을_구분한다(string input, int pawn, bool special)
    {
        var command = CommandParser.Parse(input);
        Assert.Equal(CommandType.Move, command.Type);
        Assert.Equal(pawn, command.PawnId);
        Assert.Equal(special, command.Special);
    }

    [Theory]
    [InlineData("use diagonal", ItemKind.Diagonal)]
    [InlineData("use double", ItemKind.DoubleMove)]
    [InlineData("use ignore", ItemKind.IgnoreWall)]
    [InlineData("use add", ItemKind.AddWalls)]
    [InlineData("use recover e3h", ItemKind.RecoverWall)]
    public void 아이템_요청을_구분한다(string input, ItemKind item)
    {
        var command = CommandParser.Parse(input);
        Assert.Equal(CommandType.UseItem, command.Type);
        Assert.Equal(item, command.Item);
        if (item == ItemKind.RecoverWall) Assert.Equal(new Wall(2, 4, WallOrientation.Horizontal), command.Wall);
    }

    [Fact]
    public void 방과_팀을_선택한다()
    {
        var command = CommandParser.Parse("team b 7");
        Assert.Equal(CommandType.SelectTeam, command.Type);
        Assert.Equal(TeamId.B, command.Team);
        Assert.Equal(7, command.RoomId);
    }

    [Theory]
    [InlineData("special e7")]
    [InlineData("move 5 e7")]
    [InlineData("use recover")]
    [InlineData("use add e3h")]
    [InlineData("team c")]
    [InlineData("team a -1")]
    public void 불완전한_팀_행동을_거절한다(string input)
        => Assert.Equal(CommandType.Invalid, CommandParser.Parse(input).Type);
}
