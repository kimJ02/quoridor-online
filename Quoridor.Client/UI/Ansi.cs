using System.Runtime.InteropServices;
using System.Text;

namespace Quoridor.Client.UI;

/// <summary>24비트 RGB 색상</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Hex(string hex) => new(
        Convert.ToByte(hex[..2], 16),
        Convert.ToByte(hex[2..4], 16),
        Convert.ToByte(hex[4..6], 16));

    /// <summary>t = 0 이면 자기 자신, 1 이면 other</summary>
    public Rgb Blend(Rgb other, double t) => new(
        (byte)(R + (other.R - R) * t),
        (byte)(G + (other.G - G) * t),
        (byte)(B + (other.B - B) * t));
}

/// <summary>ANSI 이스케이프 시퀀스(트루컬러) 헬퍼</summary>
public static class Ansi
{
    public const string Reset = "\x1b[0m";
    public const string Bold = "\x1b[1m";
    public const string DefaultBg = "\x1b[49m";
    public const string ClearScreen = "\x1b[2J\x1b[3J\x1b[H";

    public static string Fg(Rgb c) => $"\x1b[38;2;{c.R};{c.G};{c.B}m";
    public static string Bg(Rgb c) => $"\x1b[48;2;{c.R};{c.G};{c.B}m";

    public static string Paint(string text, Rgb fg, Rgb? bg = null, bool bold = false)
    {
        var sb = new StringBuilder();
        if (bold) sb.Append(Bold);
        sb.Append(Fg(fg));
        if (bg.HasValue) sb.Append(Bg(bg.Value));
        sb.Append(text).Append(Reset);
        return sb.ToString();
    }

    /// <summary>배경색만 칠한 빈 블록 (그래픽 요소용)</summary>
    public static string Block(int width, Rgb bg) => Bg(bg) + new string(' ', width) + Reset;

    /// <summary>콘솔에 표시될 폭. 한글·한자 등 전각 문자는 2칸, 나머지는 1칸으로 센다.</summary>
    public static int DisplayWidth(string text) => text.Sum(ch => IsWide(ch) ? 2 : 1);

    private static bool IsWide(char ch) => (int)ch is
           >= 0x1100 and <= 0x115F   // 한글 자모
        or >= 0x2E80 and <= 0xA4CF   // 한중일 부수·한자·기호
        or >= 0xAC00 and <= 0xD7A3   // 한글 음절 (가 ~ 힣)
        or >= 0xF900 and <= 0xFAFF   // 한중일 호환 한자
        or >= 0xFF00 and <= 0xFF60;  // 전각 영문·기호

    public static string PadRight(string text, int width) =>
        text + new string(' ', Math.Max(0, width - DisplayWidth(text)));

    // ---- Windows 콘솔에서 ANSI 시퀀스 해석 활성화 ----

    private const int StdOutputHandle = -11;
    private const uint EnableVirtualTerminalProcessing = 0x0004;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll")]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

    [DllImport("kernel32.dll")]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);

    public static void EnableVirtualTerminal()
    {
        if (!OperatingSystem.IsWindows()) return;

        var handle = GetStdHandle(StdOutputHandle);
        if (GetConsoleMode(handle, out uint mode))
            SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing);
    }
}
