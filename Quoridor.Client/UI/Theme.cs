using Quoridor.Core;

namespace Quoridor.Client.UI;

/// <summary>화면 전체에서 쓰는 색상 팔레트</summary>
public static class Theme
{
    // 보드
    public static readonly Rgb Frame = Rgb.Hex("2b303b");
    public static readonly Rgb Groove = Rgb.Hex("12141a");
    public static readonly Rgb CellA = Rgb.Hex("3e4452");
    public static readonly Rgb CellB = Rgb.Hex("373c49");
    public static readonly Rgb Wall = Rgb.Hex("ffb347");
    public static readonly Rgb WallLast = Rgb.Hex("fff07a");
    public static readonly Rgb WallUsed = Rgb.Hex("3a3f4b");
    public static readonly Rgb PawnText = Rgb.Hex("10131a");

    // 텍스트
    public static readonly Rgb Text = Rgb.Hex("e6e9ef");
    public static readonly Rgb Dim = Rgb.Hex("8b93a5");
    public static readonly Rgb Faint = Rgb.Hex("596173");
    public static readonly Rgb Label = Rgb.Hex("9aa3b5");
    public static readonly Rgb Error = Rgb.Hex("ff6b6b");
    public static readonly Rgb Accent = Rgb.Hex("ffb347");
    public static readonly Rgb KeyCap = Rgb.Hex("2b303b");
    public static readonly Rgb Online = Rgb.Hex("4cd68f");

    // 타이틀 로고 그라데이션 (위 → 아래)
    public static readonly Rgb[] TitleGradient =
    {
        Rgb.Hex("ffe08a"), Rgb.Hex("ffc861"), Rgb.Hex("ffb347"), Rgb.Hex("ff9a3c"), Rgb.Hex("ff7f3a"),
    };

    // 플레이어 색 (4인 모드 대비 4색)
    private static readonly Rgb[] PlayerColors =
    {
        Rgb.Hex("4da3ff"), // 파랑
        Rgb.Hex("ff5d73"), // 빨강
        Rgb.Hex("4cd68f"), // 초록
        Rgb.Hex("c38cff"), // 보라
    };

    public static Rgb OfId(int playerId) => PlayerColors[(playerId - 1) % PlayerColors.Length];

    public static Rgb Of(Player p) => OfId(p.Id);
}
