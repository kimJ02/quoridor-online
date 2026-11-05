using System.Text;
using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;
using Quoridor.Server;

namespace Quoridor.Client;

/// <summary>
/// 클라이언트 시작 흐름.
///   인자 없이 실행 → 닉네임 입력 → [1] 방 만들기 / [2] 방 참가
///   인자와 함께 실행 → &lt;주소&gt; [포트] [닉네임] 으로 바로 접속 (bat 파일, 로컬 테스트에서 사용)
/// </summary>
public static class ClientApp
{
    public static async Task RunAsync(string[] args)
    {
        PrepareConsole();
        Renderer.RenderIntro();

        if (args.Length > 0)
        {
            int port = args.Length > 1 && int.TryParse(args[1], out var p) && p is > 0 and < 65536 ? p : Protocol.DefaultPort;
            string name = args.Length > 2 ? args[2] : Ask("닉네임", Environment.UserName);
            TeamId? team = args.Length > 3 && Enum.TryParse<TeamId>(args[3], true, out var selected) && Enum.IsDefined(selected) ? selected : null;
            int? roomId = args.Length > 4 && int.TryParse(args[4], out var room) && room > 0 ? room : null;
            await OnlineGame.RunAsync(args[0], port, name, initialTeam: team, initialRoom: roomId);
        }
        else
        {
            string name = Ask("닉네임", Environment.UserName);
            if (AskMenu() == 1)
            {
                await HostAsync(name);
            }
            else
            {
                var (host, port) = ParseServerAddress(Ask("서버 주소", "127.0.0.1"));
                await OnlineGame.RunAsync(host, port, name);
            }
        }

        Console.Write(Ansi.Reset + Ansi.ClearScreen);
    }

    /// <summary>
    /// 방 만들기: 이 프로그램 안에서 서버를 켜고 나도 그 서버에 접속한다.
    /// 상대는 [방 참가]에서 이 PC 의 주소를 입력하면 된다.
    /// </summary>
    private static async Task HostAsync(string name)
    {
        Log.Enabled = false; // 서버 로그가 게임 화면을 덮어쓰지 않도록 끈다

        using var cts = new CancellationTokenSource();
        // 테스트 편의를 위해 방 만들기에서도 개발용 명령(` 차례 넘김, `1~5 아이템 생성)을 허용한다
        var serverTask = new GameServer(Protocol.DefaultPort, enableDebugActions: true).RunAsync(cts.Token);

        // 다른 프로그램이 포트를 쓰고 있으면 서버가 바로 실패한다
        await Task.WhenAny(serverTask, Task.Delay(300));
        if (serverTask.IsFaulted)
        {
            Renderer.RenderHostError(serverTask.Exception?.InnerException?.Message ?? "알 수 없는 오류");
            Console.ReadLine();
            return;
        }

        var addresses = NetworkInfo.LocalIPv4Addresses();
        string share = addresses.Count > 0 ? string.Join(", ", addresses) : "127.0.0.1";
        await OnlineGame.RunAsync("127.0.0.1", Protocol.DefaultPort, name, shareAddress: share);

        // 호스트 플레이어의 이탈이 다른 참가자의 게임까지 종료시키지 않도록 서버를 유지한다.
        Console.WriteLine("호스트 서버를 유지합니다. 같은 주소와 닉네임으로 [방 참가]를 실행하면 복귀할 수 있습니다.");
        Console.WriteLine("서버를 종료하려면 Enter 또는 Ctrl + C를 누르세요.");
        Console.CancelKeyPress += StopServer;
        var inputTask = Task.Run(() => Console.ReadLine());
        await Task.WhenAny(serverTask, inputTask);
        cts.Cancel();
        await serverTask;
        Console.CancelKeyPress -= StopServer;

        void StopServer(object? sender, ConsoleCancelEventArgs e) { e.Cancel = true; cts.Cancel(); }
    }

    /// <summary>"10.0.0.5" 또는 "10.0.0.5:8000" → (주소, 포트). 포트가 없으면 기본 포트.</summary>
    public static (string Host, int Port) ParseServerAddress(string text)
    {
        text = text.Trim();
        int colon = text.LastIndexOf(':');
        if (colon > 0 && int.TryParse(text[(colon + 1)..], out int port) && port is > 0 and < 65536)
            return (text[..colon], port);
        return (text, Protocol.DefaultPort);
    }

    private static int AskMenu()
    {
        Renderer.WriteMenu();
        while (true)
        {
            var input = Console.ReadLine()?.Trim();
            if (input == null) return 2;
            if (input is "1" or "2") return input == "1" ? 1 : 2;
            Renderer.WriteMenuPrompt();
        }
    }

    private static string Ask(string label, string fallback)
    {
        Renderer.WriteFieldPrompt(label, fallback);
        const char ByteOrderMark = (char)0xFEFF; // 파이프로 입력을 넘길 때 맨 앞에 붙을 수 있는 문자
        var input = Console.ReadLine()?.Trim(ByteOrderMark, ' ', '\t');
        return string.IsNullOrEmpty(input) ? fallback : input;
    }

    private static void PrepareConsole()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Ansi.EnableVirtualTerminal();

        if (!OperatingSystem.IsWindows()) return;
        try
        {
            Console.Title = "QUORIDOR";

            // 보드 + 사이드 패널이 한 화면에 들어오도록 창 크기 확보
            int width = Math.Min(142, Console.LargestWindowWidth);
            int height = Math.Min(46, Console.LargestWindowHeight);
            if (Console.WindowWidth < width || Console.WindowHeight < height)
            {
                Console.SetBufferSize(Math.Max(Console.BufferWidth, width), Math.Max(Console.BufferHeight, height));
                Console.SetWindowSize(Math.Max(Console.WindowWidth, width), Math.Max(Console.WindowHeight, height));
            }
        }
        catch (Exception)
        {
            // 출력 리다이렉트, Windows Terminal 등 크기 조절이 불가능한 환경은 무시
        }
    }
}
