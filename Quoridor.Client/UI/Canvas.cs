using System.Text;

namespace Quoridor.Client.UI;

/// <summary>
/// 문자 + 전경색 + 배경색 단위로 그림을 그린 뒤 한 줄씩 ANSI 문자열로 변환하는 버퍼.
/// 반각(ASCII) 문자 전용이다.
/// </summary>
public class Canvas
{
    private struct Cell
    {
        public char Ch;
        public Rgb Fg;
        public Rgb? Bg;
        public bool Bold;
    }

    private readonly Cell[,] _cells;

    public int Width { get; }
    public int Height { get; }

    public Canvas(int width, int height)
    {
        Width = width;
        Height = height;
        _cells = new Cell[height, width];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            _cells[y, x] = new Cell { Ch = ' ', Fg = Theme.Text };
    }

    private bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    /// <summary>사각형 영역을 배경색으로 칠한다. (글자는 지움)</summary>
    public void Fill(int x, int y, int w, int h, Rgb bg)
    {
        for (int yy = y; yy < y + h; yy++)
        for (int xx = x; xx < x + w; xx++)
        {
            if (!InBounds(xx, yy)) continue;
            _cells[yy, xx].Ch = ' ';
            _cells[yy, xx].Bg = bg;
        }
    }

    /// <summary>글자를 쓴다. bg 를 생략하면 기존 배경색을 유지한다.</summary>
    public void Text(int x, int y, string text, Rgb fg, Rgb? bg = null, bool bold = false)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (!InBounds(x + i, y)) continue;
            ref var cell = ref _cells[y, x + i];
            cell.Ch = text[i];
            cell.Fg = fg;
            cell.Bold = bold;
            if (bg.HasValue) cell.Bg = bg;
        }
    }

    /// <summary>y 번째 줄을 색상이 바뀌는 지점에만 이스케이프 코드를 넣어 문자열로 만든다.</summary>
    public string Line(int y)
    {
        var sb = new StringBuilder();
        Rgb? fg = null, bg = null;
        bool bold = false;

        for (int x = 0; x < Width; x++)
        {
            var cell = _cells[y, x];

            if (x == 0 || cell.Bold != bold)
            {
                sb.Append(Ansi.Reset);
                if (cell.Bold) sb.Append(Ansi.Bold);
                bold = cell.Bold;
                fg = null;
                bg = null;
                if (cell.Bg == null) sb.Append(Ansi.DefaultBg);
            }

            if (cell.Bg != bg)
            {
                sb.Append(cell.Bg.HasValue ? Ansi.Bg(cell.Bg.Value) : Ansi.DefaultBg);
                bg = cell.Bg;
            }

            if (cell.Ch != ' ' && cell.Fg != fg)
            {
                sb.Append(Ansi.Fg(cell.Fg));
                fg = cell.Fg;
            }

            sb.Append(cell.Ch);
        }

        return sb.Append(Ansi.Reset).ToString();
    }
}
