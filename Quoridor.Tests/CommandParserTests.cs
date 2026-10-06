using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

/// <summary>클라이언트 명령어 해석</summary>
public class CommandParserTests
{
    [Theory]
    [InlineData("e4")]
    [InlineData("E4")]
    [InlineData("m e4")]
    [InlineData("move e4")]
    [InlineData("  e4  ")]
    public void 이동_명령(string input)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.Move, command.Type);
        Assert.Equal(new Position(3, 4), command.Target); // e4 = 4행(인덱스 3), e열(인덱스 4)
    }

    [Theory]
    [InlineData("e3h", WallOrientation.Horizontal)]
    [InlineData("e3v", WallOrientation.Vertical)]
    [InlineData("wall e3 h", WallOrientation.Horizontal)]
    [InlineData("w e3v", WallOrientation.Vertical)]
    [InlineData("e3 h", WallOrientation.Horizontal)] // 띄어 써도 됨
    [InlineData("e3 v", WallOrientation.Vertical)]
    public void 벽_명령(string input, WallOrientation orientation)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.PlaceWall, command.Type);
        Assert.Equal(new Wall(2, 4, orientation), command.Wall);
    }

    [Theory]
    [InlineData("help", CommandType.Help)]
    [InlineData("?", CommandType.Help)]
    [InlineData("quit", CommandType.Quit)]
    [InlineData("exit", CommandType.Quit)]
    [InlineData(null, CommandType.Quit)] // 입력 스트림 종료 (Ctrl+Z 등)
    public void 기타_명령(string? input, CommandType expected)
    {
        Assert.Equal(expected, CommandParser.Parse(input).Type);
    }

    [Theory]
    [InlineData("")]
    [InlineData("zz")]
    [InlineData("j1")]       // 보드 밖 열
    [InlineData("e0")]       // 보드 밖 행
    [InlineData("e3x")]      // 벽 방향 오류
    [InlineData("wall e3 x")]
    [InlineData("move")]
    public void 잘못된_입력은_오류_메시지와_함께_거절(string input)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandType.Invalid, command.Type);
        Assert.NotEmpty(command.Error);
    }
}
