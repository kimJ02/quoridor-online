using System.Net.Sockets;
using System.Text;
using Quoridor.Net;
using Quoridor.Server;

Console.OutputEncoding = Encoding.UTF8;
Console.Title = "QUORIDOR SERVER";

var portArgument = args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));
int port = int.TryParse(portArgument, out var p) ? p : Protocol.DefaultPort;
// 개발용 명령은 기본 허용. 막으려면 --no-debug 로 실행한다
bool enableDebugActions = !args.Contains("--no-debug", StringComparer.OrdinalIgnoreCase);

Console.ForegroundColor = ConsoleColor.Yellow;
Console.WriteLine("""

   ___  _   _  ___  ____  ___ ____   ___  ____
  / _ \| | | |/ _ \|  _ \|_ _|  _ \ / _ \|  _ \
 | | | | | | | | | | |_) || || | | | | | | |_) |
 | |_| | |_| | |_| |  _ < | || |_| | |_| |  _ <
  \__\_\\___/ \___/|_| \_\___|____/ \___/|_| \_\   S E R V E R

""");
Console.ResetColor();

// 다른 컴퓨터에서 접속할 때 입력할 주소 안내
Console.WriteLine("  다른 PC 에서 아래 주소로 접속하세요:");
foreach (var address in NetworkInfo.LocalIPv4Addresses())
    Console.WriteLine($"    {address}:{port}");
Console.WriteLine($"    127.0.0.1:{port}  (이 PC 에서 테스트할 때)");
Console.WriteLine();
Console.WriteLine("  종료: Ctrl + C");
Console.WriteLine();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    await new GameServer(port, enableDebugActions: enableDebugActions).RunAsync(cts.Token);
}
catch (SocketException ex)
{
    Log.Error("SERVER", $"서버를 시작할 수 없습니다: {ex.Message}");
}
finally
{
    Log.Flush();
}
