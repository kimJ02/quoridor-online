using Quoridor.Client;

namespace Quoridor.Tests;

/// <summary>[방 참가]에서 입력한 서버 주소 해석</summary>
public class ClientAppTests
{
    [Theory]
    [InlineData("10.61.207.246", "10.61.207.246", 7777)]       // 포트 생략 → 기본 포트
    [InlineData("10.61.207.246:8000", "10.61.207.246", 8000)]  // 주소:포트
    [InlineData("  192.168.0.5  ", "192.168.0.5", 7777)]       // 앞뒤 공백
    public void 서버_주소_해석(string input, string host, int port)
    {
        Assert.Equal((host, port), ClientApp.ParseServerAddress(input));
    }
}
