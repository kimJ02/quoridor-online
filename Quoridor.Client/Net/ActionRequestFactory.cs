using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Client.Net;

/// <summary>화면의 명령을 서버 요청으로 변환하며 로컬 게임 상태는 변경하지 않는다.</summary>
public static class ActionRequestFactory
{
    private const int InventoryCapacity = 2;

    public static bool TryCreate(Game game, int playerId, Command command, out Packet? request, out string error, bool debugActionsEnabled = false)
    {
        request = null;
        error = "";
        // 테스트용 아이템 주입은 턴을 소모하지 않아 현재 행동 차례와 독립적으로 검증한다.
        if (command.Type == CommandType.DebugSpawnItem)
            return TryCreateDebugSpawnItem(game, playerId, command, debugActionsEnabled, out request, out error);
        if (!game.CanAct(playerId))
        {
            error = "현재 내 행동 차례가 아닙니다. 기다려 주세요.";
            return false;
        }
        switch (command.Type)
        {
            case CommandType.DebugSkip:
                if (!debugActionsEnabled)
                {
                    error = "현재 사용할 수 없는 명령입니다.";
                    return false;
                }
                request = new DebugSkipRequest();
                return true;
            case CommandType.Move:
                return TryCreateMove(game, playerId, command, out request, out error);
            case CommandType.UseItem:
                return TryCreateItem(game, playerId, command, out request, out error);
            case CommandType.PlaceWall:
                request = new PlaceWallRequest(command.Wall);
                return true;
            default:
                error = "게임 행동 명령을 입력하세요.";
                return false;
        }
    }

    private static bool TryCreateDebugSpawnItem(Game game, int playerId, Command command,
        bool debugActionsEnabled, out Packet? request, out string error)
    {
        request = null;
        error = "현재 사용할 수 없는 명령입니다.";
        var actor = game.Players.FirstOrDefault(player => player.Id == playerId);
        if (!debugActionsEnabled || !game.IsTeamGame || game.Winner != null || game.WinningTeam != null
            || actor == null || !actor.Connected || command.Item is not { } item || !Enum.IsDefined(item))
            return false;
        request = new DebugSpawnItemRequest(item);
        error = "";
        return true;
    }

    private static bool TryCreateMove(Game game, int playerId, Command command, out Packet? request, out string error)
    {
        request = null;
        error = "";
        int pawnId = command.PawnId == 0 && !game.IsTeamGame ? playerId : command.PawnId;
        var actor = game.Players.First(p => p.Id == playerId);
        var pawn = game.Players.FirstOrDefault(p => p.Id == pawnId);
        if (pawn == null || pawn.Finished || (game.IsTeamGame ? pawn.Team != actor.Team : pawn.Id != actor.Id))
        {
            error = "이동 <우리 팀의 미완주 말 번호> <칸>으로 입력하세요.";
            return false;
        }
        // 기본 점프와 효과 이동이 겹쳐도 불필요하게 공용 효과를 소비하지 않도록 기본 이동을 우선한다.
        bool normal = !command.Special && game.GetValidMoves(pawn).Contains(command.Target);
        bool special = !normal && game.GetSpecialMoves(pawn).Contains(command.Target);
        if (!normal && !special)
        {
            error = "해당 칸으로 이동할 수 없습니다.";
            return false;
        }
        request = new MoveRequest(command.Target, pawnId, special);
        return true;
    }

    private static bool TryCreateItem(Game game, int playerId, Command command, out Packet? request, out string error)
    {
        request = null;
        error = "";
        if (command.Item is { } legacyItem)
        {
            request = new UseItemRequest(legacyItem, legacyItem == ItemKind.RecoverWall ? command.Wall : null);
            return true;
        }
        var actor = game.Players.First(p => p.Id == playerId);
        var inventory = game.GetTeam(actor.Team).Inventory;
        if (!game.IsTeamGame || command.ItemSlot is < 1 or > InventoryCapacity || command.ItemSlot > inventory.Count)
        {
            error = "현재 팀 인벤토리의 아이템 1 또는 아이템 2를 선택하세요.";
            return false;
        }
        ItemKind item = inventory[command.ItemSlot - 1];
        if (item == ItemKind.RecoverWall && command.ItemWall == null)
        {
            error = "벽 회수는 아이템 <번호> <칸> <가로/세로>로 입력하세요.";
            return false;
        }
        if (item != ItemKind.RecoverWall && command.ItemWall != null)
        {
            error = "이 아이템은 벽 대상을 지정할 수 없습니다.";
            return false;
        }
        request = new UseItemRequest(item, command.ItemWall);
        return true;
    }
}
