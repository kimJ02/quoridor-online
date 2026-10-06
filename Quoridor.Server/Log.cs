using System.Threading.Channels;

namespace Quoridor.Server;

/// <summary>
/// 컬러 콘솔 로그 (비동기).
///
/// 로그는 큐에 넣기만 하고, 전용 스레드가 꺼내서 화면에 출력한다.
/// Windows 콘솔은 창을 마우스로 클릭하면(빠른 편집 모드) 출력이 멈추는데,
/// 게임 처리 중에 Console.Write 를 직접 부르면 그동안 서버 전체가 멈춘다.
/// 큐를 거치면 화면 출력이 늦어질 뿐 게임 처리는 계속된다.
/// </summary>
public static class Log
{
    private readonly record struct Entry(DateTime Time, string Tag, string Message, ConsoleColor Color);

    private static readonly Channel<Entry> Queue =
        Channel.CreateUnbounded<Entry>(new UnboundedChannelOptions { SingleReader = true });

    private static readonly Thread Writer = StartWriter();

    public static void Info(string tag, string message) => Enqueue(tag, message, ConsoleColor.Gray);
    public static void Good(string tag, string message) => Enqueue(tag, message, ConsoleColor.Green);
    public static void Warn(string tag, string message) => Enqueue(tag, message, ConsoleColor.Yellow);
    public static void Error(string tag, string message) => Enqueue(tag, message, ConsoleColor.Red);

    /// <summary>남은 로그를 모두 출력한다. (서버 종료 직전에 호출)</summary>
    public static void Flush()
    {
        Queue.Writer.TryComplete();
        Writer.Join(TimeSpan.FromSeconds(2));
    }

    /// <summary>false 면 로그를 버린다. (클라이언트에서 방을 만들 때 서버 로그가 게임 화면을 덮지 않도록)</summary>
    public static bool Enabled { get; set; } = true;

    private static void Enqueue(string tag, string message, ConsoleColor color)
    {
        if (Enabled)
            Queue.Writer.TryWrite(new Entry(DateTime.Now, tag, message, color));
    }

    private static Thread StartWriter()
    {
        var thread = new Thread(WriteLoop) { IsBackground = true, Name = "Log" };
        thread.Start();
        return thread;
    }

    private static void WriteLoop()
    {
        var reader = Queue.Reader;
        while (reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
        {
            while (reader.TryRead(out var entry))
                Print(entry);
        }
    }

    private static void Print(Entry e)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.Write($"[{e.Time:HH:mm:ss}] ");
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.Write($"{e.Tag,-8} ");
        Console.ForegroundColor = e.Color;
        Console.WriteLine(e.Message);
        Console.ResetColor();
    }
}
