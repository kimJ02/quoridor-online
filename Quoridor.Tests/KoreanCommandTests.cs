using Quoridor.Client.UI;

namespace Quoridor.Tests;

public class KoreanCommandTests
{
    [Theory]
    [InlineData("팀 1", "team a")]
    [InlineData("팀 2 3", "team b 3")]
    [InlineData("팀 파랑", "team a")]
    [InlineData("팀 빨강 2", "team b 2")]
    [InlineData("팀 A 1", "team a 1")]
    [InlineData("팀 비", "team b")]
    [InlineData("팀 에이", "team a")]
    [InlineData("이동 1 d8", "move 1 d8")]
    [InlineData("특수 4 e7", "special 4 e7")]
    [InlineData("벽 e3 가로", "wall e3 h")]
    [InlineData("벽 e3 세로", "wall e3 v")]
    [InlineData("e3 가로", "e3h")]
    [InlineData("e3 세로", "e3v")]
    [InlineData("대각선", "use diagonal")]
    [InlineData("두칸", "use double")]
    [InlineData("2칸", "use double")]
    [InlineData("벽무시", "use ignore")]
    [InlineData("벽추가", "use add")]
    [InlineData("벽+2", "use add")]
    [InlineData("벽회수 e3 가로", "use recover e3h")]
    [InlineData("회수 e3 세로", "use recover e3v")]
    [InlineData("사용 대각선", "use diagonal")]
    [InlineData("사용 두칸", "use double")]
    [InlineData("사용 벽무시", "use ignore")]
    [InlineData("사용 벽추가", "use add")]
    [InlineData("사용 벽회수 e3 세로", "use recover e3v")]
    [InlineData("벽회수 e3h", "use recover e3h")]
    [InlineData("도움말", "help")]
    [InlineData("종료", "quit")]
    [InlineData("  이동\t1\tD8  ", "move 1 d8")]
    public void 한글_명령은_영문과_동일한_동작을_만든다(string korean, string english)
    {
        var expected = CommandParser.Parse(english);
        Assert.NotEqual(CommandType.Invalid, expected.Type);
        Assert.Equal(expected, CommandParser.Parse(korean));
    }

    [Theory]
    [InlineData("이동 d8")]
    [InlineData("이동 0 d8")]
    [InlineData("이동 5 d8")]
    [InlineData("이동 말 d8")]
    [InlineData("이동 1")]
    [InlineData("이동 1 d8 더")]
    [InlineData("특수 e7")]
    [InlineData("특수 1 j7")]
    [InlineData("팀")]
    [InlineData("팀 초록")]
    [InlineData("팀 0")]
    [InlineData("팀 파랑 -1")]
    [InlineData("팀 빨강 0")]
    [InlineData("팀 빨강 방")]
    [InlineData("팀 파랑 1 더")]
    [InlineData("벽 e3 대각선")]
    [InlineData("벽 e3 가로 더")]
    [InlineData("대각선 1")]
    [InlineData("사용")]
    [InlineData("사용 없는아이템")]
    [InlineData("사용 두칸 e3")]
    [InlineData("벽회수")]
    [InlineData("벽회수 e3")]
    [InlineData("벽회수 e3 대각선")]
    [InlineData("벽회수 j3 가로")]
    [InlineData("벽회수 e3 가로 더")]
    [InlineData("사용 벽회수 e3h 더 더")]
    public void 잘못된_한글_명령은_설명과_함께_거절한다(string input)
    {
        var command = CommandParser.Parse(input);
        Assert.Equal(CommandType.Invalid, command.Type);
        Assert.NotEmpty(command.Error);
    }
}
