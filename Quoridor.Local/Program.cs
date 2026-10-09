using System.Diagnostics;
using System.Net;
using System.Text;
using Quoridor.Client;
using Quoridor.Net;
using Quoridor.Server;

// 혼자 테스트용 실행 파일 (Quoridor-Local.exe)
//   이 창          = 서버. 127.0.0.1 에서만 접속을 받으므로 방화벽 창이 뜨지 않는다.
//   게임 창 4개    = 이 프로그램을 "--client" 인자로 한 번씩 더 실행한 것
if (args.Length > 0 && args[0] == "--client")
{
    await ClientApp.RunAsync(args[1..]);
    return;
}

Console.OutputEncoding = Encoding.UTF8;
Console.Title = "QUORIDOR LOCAL - SERVER";
int port = Protocol.DefaultPort;

Console.ForegroundColor = ConsoleColor.Yellow;
Console.WriteLine();
Console.WriteLine("  QUORIDOR - 혼자 테스트 (로컬)");
Console.ResetColor();
Console.WriteLine("  이 창은 서버입니다. 게임 창 4개(A1, B1, A2, B2)가 자동으로 열립니다.");
Console.WriteLine("  이 창을 닫으면 게임도 끝납니다.  (종료: Ctrl + C)");
Console.WriteLine();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var server = new GameServer(port, IPAddress.Loopback, enableDebugActions: true).RunAsync(cts.Token);
await Task.WhenAny(server, Task.Delay(300));
if (server.IsFaulted)
{
    Log.Error("SERVER", $"서버를 시작할 수 없습니다: {server.Exception?.InnerException?.Message}");
    Log.Error("SERVER", "이미 쿼리도 서버나 방이 켜져 있는지 확인하세요. (Enter 를 누르면 종료)");
    Log.Flush();
    Console.ReadLine();
    return;
}

foreach (var name in new[] { "A1", "B1", "A2", "B2" })
{
    Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--client 127.0.0.1 {port} {name} {name[0]}")
    {
        UseShellExecute = true, // 게임마다 새 콘솔 창으로 연다
    });
    await Task.Delay(500);
}

await server;
Log.Flush();
