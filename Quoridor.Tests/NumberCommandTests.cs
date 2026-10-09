using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

public class NumberCommandTests
{
    [Theory]
    [InlineData("아이템 1", 1)]
    [InlineData("아이템 2", 2)]
    [InlineData("  아이템\t2  ", 2)]
    public void 번호로_선택한_아이템은_실제_인벤토리_조회에_필요한_슬롯만_전달한다(string input, int slot)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.UseItem, command.Type);
        Assert.Equal(slot, command.ItemSlot);
        Assert.Null(command.Item);
        Assert.Null(command.ItemWall);
    }

    [Theory]
    [InlineData("아이템 1 e3 가로", 1, WallOrientation.Horizontal)]
    [InlineData("아이템 2 e3 세로", 2, WallOrientation.Vertical)]
    [InlineData("아이템 1 e3h", 1, WallOrientation.Horizontal)]
    [InlineData("아이템 2 E3V", 2, WallOrientation.Vertical)]
    public void 벽_회수_대상은_슬롯과_함께_전달한다(string input, int slot, WallOrientation orientation)
    {
        var command = CommandParser.Parse(input);
        var expectedWall = new Wall(2, 4, orientation);

        Assert.Equal(CommandType.UseItem, command.Type);
        Assert.Equal(slot, command.ItemSlot);
        Assert.Null(command.Item);
        Assert.Equal(expectedWall, command.Wall);
        Assert.Equal(expectedWall, command.ItemWall);
    }

    [Theory]
    [InlineData("아이템")]
    [InlineData("아이템 0")]
    [InlineData("아이템 3")]
    [InlineData("아이템 -1")]
    [InlineData("아이템 대각선")]
    [InlineData("아이템 1 e3")]
    [InlineData("아이템 1 e3 대각선")]
    [InlineData("아이템 1 j3 가로")]
    [InlineData("아이템 1 i3 가로")]
    [InlineData("아이템 1 e9 가로")]
    [InlineData("아이템 1 e3 가로 더")]
    [InlineData("아이템 1 e3h 더 더")]
    public void 잘못된_번호와_벽_대상은_거절한다(string input)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.Invalid, command.Type);
        Assert.NotEmpty(command.Error);
    }

    [Theory]
    [InlineData("팀 1", TeamId.A, null)]
    [InlineData("팀 2", TeamId.B, null)]
    [InlineData("팀 1 5", TeamId.A, 5)]
    [InlineData("팀 2 5", TeamId.B, 5)]
    public void 팀_번호와_방_번호는_각각_전달한다(string input, TeamId expectedTeam, int? expectedRoom)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.SelectTeam, command.Type);
        Assert.Equal(expectedTeam, command.Team);
        Assert.Equal(expectedRoom, command.RoomId);
    }

    [Theory]
    [InlineData("팀 3")]
    [InlineData("팀 1 0")]
    [InlineData("팀 2 방")]
    [InlineData("팀 1 2 더")]
    public void 잘못된_팀_번호와_방_번호는_거절한다(string input)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.Invalid, command.Type);
        Assert.NotEmpty(command.Error);
    }
}
