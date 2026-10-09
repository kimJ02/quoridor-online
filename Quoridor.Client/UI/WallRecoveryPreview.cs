using Quoridor.Core;

namespace Quoridor.Client.UI;

/// <summary>실제 설치된 벽 사이에서 회수 대상을 선택하고 확정 가능 여부를 검사한다.</summary>
public sealed class WallRecoveryPreview
{
    private const int InventoryCapacity = 2;
    private List<Wall> _walls = new();

    public int ItemSlot { get; }
    public Wall? SelectedWall { get; private set; }
    public string Description => SelectedWall is { } wall
        ? $"{new Position(wall.Row, wall.Col)} {(wall.Orientation == WallOrientation.Horizontal ? "가로" : "세로")}"
        : "회수할 벽이 없습니다.";

    private WallRecoveryPreview(int itemSlot, Game game)
    {
        ItemSlot = itemSlot;
        Refresh(game);
        if (game.LastWall is { } lastWall && _walls.Contains(lastWall)) SelectedWall = lastWall;
    }

    public static bool TryCreate(Game game, int playerId, int itemSlot,
        out WallRecoveryPreview? preview, out string error)
    {
        preview = null;
        if (!CanUseRecoveryItem(game, playerId, itemSlot, out error)) return false;
        if (game.Board.Walls.Count == 0)
        {
            error = "아직 설치된 벽이 없어 회수할 수 없습니다.";
            return false;
        }
        preview = new WallRecoveryPreview(itemSlot, game);
        return true;
    }

    public void Refresh(Game game)
    {
        // 보드의 저장 순서에 따라 선택이 바뀌지 않도록 일정한 순서로 정렬한다.
        _walls = game.Board.Walls.OrderBy(w => w.Row).ThenBy(w => w.Col)
            .ThenBy(w => w.Orientation).ToList();
        if (SelectedWall is not { } selected || !_walls.Contains(selected))
            SelectedWall = _walls.Count == 0 ? null : _walls[0];
    }

    public void HandleKey(ConsoleKey key)
    {
        if (SelectedWall is not { } selected) return;
        Func<Wall, bool>? isInDirection = key switch
        {
            ConsoleKey.W => wall => wall.Row < selected.Row,
            ConsoleKey.S => wall => wall.Row > selected.Row,
            ConsoleKey.A => wall => wall.Col < selected.Col,
            ConsoleKey.D => wall => wall.Col > selected.Col,
            _ => null,
        };
        if (isInDirection == null) return;
        bool vertical = key is ConsoleKey.W or ConsoleKey.S;
        var next = _walls.Where(isInDirection)
            .OrderBy(wall => SquaredDistance(selected, wall))
            .ThenBy(wall => Math.Abs(vertical ? wall.Col - selected.Col : wall.Row - selected.Row))
            .ThenBy(wall => wall.Row).ThenBy(wall => wall.Col).ThenBy(wall => wall.Orientation)
            .Select(wall => (Wall?)wall).FirstOrDefault();
        if (next.HasValue) SelectedWall = next;
    }

    public bool CanConfirm(Game game, int playerId, out string error)
    {
        if (!CanUseRecoveryItem(game, playerId, ItemSlot, out error)) return false;
        if (SelectedWall is not { } selected || !game.Board.Walls.Contains(selected))
        {
            error = "선택한 벽이 없어졌습니다. 다른 벽을 선택하세요.";
            return false;
        }
        // 아이템 사용을 복사본에서 검증하여 선택만으로 차례나 자원이 소비되지 않게 한다.
        var candidate = Game.FromSnapshot(game.ToSnapshot());
        return candidate.TryUseItem(ItemKind.RecoverWall, selected, out error);
    }

    private static bool CanUseRecoveryItem(Game game, int playerId, int itemSlot, out string error)
    {
        error = "";
        if (!game.CanAct(playerId))
        {
            error = "현재 내 행동 차례가 아닙니다. 기다려 주세요.";
            return false;
        }
        var actor = game.Players.First(p => p.Id == playerId);
        var team = game.GetTeam(actor.Team);
        if (!game.IsTeamGame || itemSlot is < 1 or > InventoryCapacity || itemSlot > team.Inventory.Count
            || team.Inventory[itemSlot - 1] != ItemKind.RecoverWall)
        {
            error = "선택한 번호에 벽 회수 아이템이 없습니다. 인벤토리를 확인하세요.";
            return false;
        }
        if (team.ActiveEffect != null || team.ItemUsedThisTurn)
        {
            error = "활성 효과가 남아 있거나 이번 턴에 아이템을 사용했습니다.";
            return false;
        }
        return true;
    }

    private static int SquaredDistance(Wall first, Wall second)
    {
        int row = first.Row - second.Row;
        int col = first.Col - second.Col;
        return row * row + col * col;
    }
}
