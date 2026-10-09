using System.Text.RegularExpressions;
using Quoridor.Client.UI;
using Quoridor.Core;

namespace Quoridor.Tests;

public class TeamPanelTests
{
    [Fact]
    public void 긴_한국어_이름과_공개_아이템을_고정폭으로_표시한다()
    {
        const string name = "가나다라마바사아자차카타";
        var game = Game.CreateTeamGame(name, name, name, name);
        var team = game.GetTeam(TeamId.A);
        team.Inventory.AddRange(new[] { ItemKind.AddWalls, ItemKind.RecoverWall });
        team.ActiveEffect = ItemKind.Diagonal;
        game.Players[2].Finished = true;
        game.Players[1].Connected = false;
        var lines = SidePanel.Build(game, new SessionInfo(1, 1, "127.0.0.1"), 30)
            .Select(line => Regex.Replace(line, @"\x1b\[[0-9;]*m", "")).ToList();
        Assert.All(lines, line => Assert.True(Ansi.DisplayWidth(line) <= SidePanel.Width, line));
        string text = string.Join("\n", lines);
        Assert.Contains("2/2", text);
        Assert.Contains("[1] 벽 +2", text);
        Assert.Contains("[2] 벽 회수", text);
        Assert.Contains("활성 효과: 대각선", text);
        Assert.Contains("완주", text);
        Assert.Contains("연결 종료", text);
    }
    [Fact]
    public void 박스와_같은_팀원의_승리_배너를_표시한다()
    {
        var game = Game.CreateTeamGame("A1", "B1", "A2", "B2");
        var snapshot = game.ToSnapshot() with { RandomBoxes = new() { new Position(4, 4) }, WinnerId = 1, WinningTeam = TeamId.A };
        game = Game.FromSnapshot(snapshot);
        var previous = Console.Out;
        using var output = new StringWriter();
        try
        {
            Console.SetOut(output);
            Renderer.RenderGameOver(game, new SessionInfo(3, 1, "127.0.0.1"), 1, "두 말 완주");
        }
        finally { Console.SetOut(previous); }
        string text = Regex.Replace(output.ToString(), @"\x1b\[[0-9;]*m", "");
        Assert.Contains("?", text);
        Assert.Contains("랜덤박스: e5", text);
        Assert.Contains("승리 1팀", text);
        Assert.Contains("V I C T O R Y", text);
    }
}
