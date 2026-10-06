using static Quoridor.Client.UI.Ansi;

namespace Quoridor.Client.UI;

/// <summary>여러 화면에서 같이 쓰는 작은 UI 부품</summary>
public static class Widgets
{
    /// <summary>모든 화면의 왼쪽 여백</summary>
    public const string Margin = "  ";

    /// <summary>키보드 키 모양 ( e4 )</summary>
    public static string Key(string key) => Paint($" {key} ", Theme.Text, Theme.KeyCap, bold: true);

    /// <summary>흐린 가로 구분선</summary>
    public static string Rule(int width) => Paint(new string('-', width), Theme.Faint);

    /// <summary>빨간 " ! " 표시 + 오류 문장</summary>
    public static string ErrorMessage(string message) =>
        Paint(" ! ", Theme.PawnText, Theme.Error, bold: true) + " " + Paint(message, Theme.Error);
}
