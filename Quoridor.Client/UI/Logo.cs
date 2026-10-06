using System.Text;
using static Quoridor.Client.UI.Ansi;

namespace Quoridor.Client.UI;

/// <summary>"QUORIDOR" 픽셀 폰트 로고. '#' 자리를 배경색으로 칠해서 그린다.</summary>
public static class Logo
{
    private const string Title = "QUORIDOR";
    private const int Height = 5;

    private static readonly Dictionary<char, string[]> Font = new()
    {
        ['Q'] = new[] { ".##.", "#..#", "#..#", "#.##", ".###" },
        ['U'] = new[] { "#..#", "#..#", "#..#", "#..#", ".##." },
        ['O'] = new[] { ".##.", "#..#", "#..#", "#..#", ".##." },
        ['R'] = new[] { "###.", "#..#", "###.", "#.#.", "#..#" },
        ['I'] = new[] { "###", ".#.", ".#.", ".#.", "###" },
        ['D'] = new[] { "###.", "#..#", "#..#", "#..#", "###." },
    };

    /// <summary>로고를 줄 단위로 만든다. pixel = 픽셀 하나의 가로 문자 수 (1 = 작게, 2 = 크게)</summary>
    public static List<string> Lines(int pixel)
    {
        var lines = new List<string>();
        for (int row = 0; row < Height; row++)
        {
            var sb = new StringBuilder();
            var color = Theme.TitleGradient[row];
            foreach (char letter in Title)
            {
                foreach (char px in Font[letter][row])
                    sb.Append(px == '#' ? Block(pixel, color) : new string(' ', pixel));
                sb.Append(' ', pixel);
            }
            lines.Add(sb.ToString());
        }
        return lines;
    }
}
