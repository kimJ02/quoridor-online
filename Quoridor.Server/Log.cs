namespace Quoridor.Server;

/// <summary>스레드 안전한 컬러 콘솔 로그</summary>
public static class Log
{
    private static readonly object Sync = new();

    public static void Info(string tag, string message) => Write(tag, message, ConsoleColor.Gray);
    public static void Good(string tag, string message) => Write(tag, message, ConsoleColor.Green);
    public static void Warn(string tag, string message) => Write(tag, message, ConsoleColor.Yellow);
    public static void Error(string tag, string message) => Write(tag, message, ConsoleColor.Red);

    private static void Write(string tag, string message, ConsoleColor color)
    {
        lock (Sync)
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write($"[{DateTime.Now:HH:mm:ss}] ");
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.Write($"{tag,-8} ");
            Console.ForegroundColor = color;
            Console.WriteLine(message);
            Console.ResetColor();
        }
    }
}
