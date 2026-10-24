using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Server;

/// <summary>대기방과 게임의 변경·전송 순서를 하나의 잠금으로 보장한다.</summary>
public sealed class GameRoom
{
    public enum ReconnectResult { Unavailable, Pending, Restored }

    private sealed class Slot(int id, TeamId team, ClientSession session)
    {
        public int Id { get; } = id;
        public TeamId Team { get; } = team;
        public string Name { get; } = session.Name;
        public string Token { get; } = session.ReconnectToken;
        public ClientSession? Session { get; set; } = session;
    }

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<Slot> _slots = new();
    private readonly Action<GameRoom> _onClosed;
    private readonly bool _enableDebugActions;
    private Game? _game;
    private bool _finished;
    public int Id { get; }
    public bool IsStarted => _game != null;
    public bool IsFinished => _finished;

    public GameRoom(int id, Action<GameRoom> onClosed, bool enableDebugActions = false)
    {
        Id = id;
        _onClosed = onClosed;
        _enableDebugActions = enableDebugActions;
    }

    public bool HasSpace(TeamId team) => !IsStarted && !_finished && _slots.Count(s => s.Team == team) < 2;

    public async Task JoinAsync(ClientSession session, TeamId team)
    {
        await _gate.WaitAsync();
        try
        {
            if (!Enum.IsDefined(team) || !HasSpace(team))
            {
                await session.SendAsync(new ErrorNotice("선택한 팀에 빈자리가 없습니다."));
                return;
            }
            var first = team == TeamId.A ? 1 : 2;
            var id = _slots.Any(s => s.Id == first) ? first + 2 : first;
            _slots.Add(new Slot(id, team, session));
            session.Room = this;
            session.PlayerId = id;
            Log.Info($"ROOM {Id}", $"{session.Label} {TeamName(team)} 입장 ({_slots.Count}/4)");
            await BroadcastLobbyAsync();
            if (_slots.Count != 4) return;
            var ordered = _slots.OrderBy(s => s.Id).ToArray();
            var names = UniqueNames(ordered.Select(s => s.Name));
            _game = Game.CreateTeamGame(names[0], names[1], names[2], names[3]);
            Log.Good($"ROOM {Id}", "게임 시작: " + string.Join(", ", ordered.Select((s, i) => $"{names[i]}(말 {s.Id})")));
            foreach (var slot in ordered)
                if (slot.Session != null)
                    await slot.Session.SendAsync(new GameStartNotice(Id, slot.Id, _enableDebugActions));
            await BroadcastStateAsync();
        }
        finally { _gate.Release(); }
    }

    /// <summary>게임 시작 전이면 대기실에서 나간다 (팀 다시 고르기). 이미 시작했으면 false.</summary>
    public async Task<bool> LeaveLobbyAsync(ClientSession session)
    {
        await _gate.WaitAsync();
        try
        {
            if (IsStarted) return false;
            var slot = _slots.FirstOrDefault(s => ReferenceEquals(s.Session, session));
            if (slot != null)
            {
                _slots.Remove(slot);
                Log.Info($"ROOM {Id}", $"{session.Label} 대기실에서 나감 ({_slots.Count}/4)");
                if (_slots.Count == 0) { _finished = true; _onClosed(this); }
                else await BroadcastLobbyAsync();
            }
            session.Room = null;
            session.PlayerId = 0;
            return true;
        }
        finally { _gate.Release(); }
    }

    public async Task<ReconnectResult> TryReconnectAsync(ClientSession session, string token)
    {
        await _gate.WaitAsync();
        try
        {
            if (_finished || _game == null) return ReconnectResult.Unavailable;
            var slot = _slots.FirstOrDefault(s => s.Token == token);
            if (slot == null) return ReconnectResult.Unavailable;
            if (slot.Session != null)
            {
                // 이전 연결의 종료 감지가 늦어져도 원래 슬롯의 인증 토큰을 잃지 않게 한다.
                await session.SendAsync(new WelcomeResponse(session.Id, slot.Token, false, true));
                await session.SendAsync(new ErrorNotice("원래 접속의 종료를 확인 중입니다. 잠시 기다린 뒤 같은 이름으로 다시 접속해 주세요."));
                return ReconnectResult.Pending;
            }
            slot.Session = session;
            session.Room = this;
            session.PlayerId = slot.Id;
            session.ReconnectToken = slot.Token;
            _game.SetConnected(slot.Id, true);
            Log.Good($"ROOM {Id}", $"{session.Label} 말 {slot.Id} 자리로 복귀");
            await session.SendAsync(new WelcomeResponse(session.Id, slot.Token, true));
            await session.SendAsync(new GameStartNotice(Id, slot.Id, _enableDebugActions));
            await BroadcastStateAsync();
            return ReconnectResult.Restored;
        }
        finally { _gate.Release(); }
    }

    public Task HandleMoveAsync(ClientSession from, Position target, int pawnId = 0, bool special = false) =>
        ApplyAsync(from, $"말 {(pawnId == 0 ? from.PlayerId : pawnId)} {(special ? "특수 " : "")}이동 -> {target}",
            game => game.TryMove(pawnId == 0 ? from.PlayerId : pawnId, target, special, out var error) ? null : error);
    public Task HandlePlaceWallAsync(ClientSession from, Wall wall) =>
        ApplyAsync(from, $"벽 {wall}", game => game.TryPlaceWall(wall, out var error) ? null : error);
    public Task HandleUseItemAsync(ClientSession from, ItemKind item, Wall? wall) =>
        ApplyAsync(from, $"아이템 {item}{(wall is { } w ? $" ({w})" : "")}",
            game => game.TryUseItem(item, wall, out var error) ? null : error);

    public Task HandleDebugSkipAsync(ClientSession from) =>
        ApplyAsync(from, "[개발용] 차례 넘김", game => !_enableDebugActions ? "현재 사용할 수 없는 명령입니다."
            : game.TryDebugSkipTurn(out var error) ? null : error);

    public Task HandleDebugSpawnItemAsync(ClientSession from, ItemKind item) =>
        ApplyAsync(from, $"[개발용] 아이템 생성 {item}", game => !_enableDebugActions ? "현재 사용할 수 없는 명령입니다."
            : game.TryDebugSpawnItem(from.PlayerId, item, out var error) ? null : error, requireTurn: false);

    private async Task ApplyAsync(ClientSession from, string description, Func<Game, string?> action, bool requireTurn = true)
    {
        await _gate.WaitAsync();
        try
        {
            string? error = _finished ? "이미 끝난 게임입니다."
                : _game == null ? "아직 게임이 시작되지 않았습니다."
                : !_slots.Any(s => s.Id == from.PlayerId && ReferenceEquals(s.Session, from)) ? "이 방의 참가자가 아닙니다."
                : requireTurn && !_game.CanAct(from.PlayerId) ? "자신 또는 연결이 끊긴 팀원의 차례에만 행동할 수 있습니다."
                : action(_game);
            if (error != null)
            {
                Log.Warn($"ROOM {Id}", $"{from.Label} 거절: {description} ({error})");
                await from.SendAsync(new ErrorNotice(error));
                return;
            }
            Log.Info($"ROOM {Id}", $"{from.Label} {description}");
            await BroadcastStateAsync();
            await FinishIfWonAsync("팀의 두 말이 모두 완주했습니다.");
        }
        finally { _gate.Release(); }
    }

    public async Task HandleDisconnectAsync(ClientSession left)
    {
        await _gate.WaitAsync();
        try
        {
            var slot = _slots.FirstOrDefault(s => ReferenceEquals(s.Session, left));
            if (slot == null || _finished) return;
            slot.Session = null;
            if (_game == null)
            {
                _slots.Remove(slot);
                if (_slots.Count == 0) { _finished = true; _onClosed(this); }
                else await BroadcastLobbyAsync();
                return;
            }
            _game.SetConnected(slot.Id, false);
            Log.Warn($"ROOM {Id}", $"{left.Label} 연결 끊김 (말 {slot.Id}, 팀원이 대행)");
            await BroadcastStateAsync();
            await FinishIfWonAsync("상대 팀의 모든 연결이 끊어졌습니다.");
        }
        finally { _gate.Release(); }
    }

    private async Task FinishIfWonAsync(string reason)
    {
        if (_game?.Winner == null) return;
        _finished = true;
        Log.Good($"ROOM {Id}", $"게임 종료 - {TeamName(_game.Winner.Team)} 승리 ({reason})");
        await BroadcastAsync(new GameOverNotice(_game.Winner.Id, reason));
        _onClosed(this);
    }
    private Task BroadcastStateAsync() => BroadcastAsync(new StateUpdate(_game!.ToSnapshot()));
    private Task BroadcastLobbyAsync() => BroadcastAsync(new LobbyNotice(Id,
        _slots.OrderBy(s => s.Id).Select(s => new LobbyMember(s.Id, s.Name, s.Team)).ToList()));
    private Task BroadcastAsync(Packet packet) => Task.WhenAll(_slots.Where(s => s.Session != null).Select(s => s.Session!.SendAsync(packet)));

    private static string TeamName(TeamId team) => team == TeamId.A ? "1팀" : "2팀";

    private static List<string> UniqueNames(IEnumerable<string> names)
    {
        var result = new List<string>();
        foreach (var name in names)
        {
            var unique = name;
            for (int n = 2; result.Contains(unique); n++) unique = $"{name}({n})";
            result.Add(unique);
        }
        return result;
    }
}
