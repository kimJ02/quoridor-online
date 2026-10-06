using System.Text;
using Quoridor.Client.Net;
using Quoridor.Client.UI;
using Quoridor.Net;

PrepareConsole();
Renderer.RenderIntro();

// 실행 인자로 바로 접속할 수도 있다:  QuoridorClient 192.168.0.10 7777 닉네임
string host = args.Length > 0 ? args[0] : Ask("서버 주소", "127.0.0.1");
int port = args.Length > 1 && int.TryParse(args[1], out var p) ? p : AskPort();
string name = args.Length > 2 ? args[2] : Ask("닉네임", Environment.UserName);

await OnlineGame.RunAsync(host, port, name);
Console.Write(Ansi.Reset + Ansi.ClearScreen);

static string Ask(string label, string fallback)
{
    Renderer.WriteFieldPrompt(label, fallback);
    const char ByteOrderMark = (char)0xFEFF; // 파이프로 입력을 넘길 때 맨 앞에 붙을 수 있는 문자
    var input = Console.ReadLine()?.Trim(ByteOrderMark, ' ', '\t');
    return string.IsNullOrEmpty(input) ? fallback : input;
}

static int AskPort()
{
    string text = Ask("포트", Protocol.DefaultPort.ToString());
    return int.TryParse(text, out var port) && port is > 0 and < 65536 ? port : Protocol.DefaultPort;
}

static void PrepareConsole()
{
    Console.OutputEncoding = Encoding.UTF8;
    Ansi.EnableVirtualTerminal();

    if (!OperatingSystem.IsWindows()) return;
    try
    {
        Console.Title = "QUORIDOR";

        // 보드 + 사이드 패널이 한 화면에 들어오도록 창 크기 확보
        int width = Math.Min(122, Console.LargestWindowWidth);
        int height = Math.Min(38, Console.LargestWindowHeight);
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
