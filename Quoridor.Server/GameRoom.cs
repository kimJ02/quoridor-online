using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Server;

/// <summary>
/// 게임 한 판. 서버가 게임 상태의 유일한 원본(Authoritative)을 가지고
/// 클라이언트의 요청을 규칙대로 검사한 뒤 결과를 모든 참가자에게 보낸다.
///
/// 방 안의 작업(시작 / 요청 처리 / 연결 끊김)은 _gate 로 한 번에 하나씩만 실행한다.
/// 상태 변경과 전송을 한 묶음으로 처리하므로 참가자는 항상 일어난 순서대로 패킷을 받는다.
/// (예: "게임 종료" 알림 뒤에 이전 상태가 도착하는 일이 생기지 않는다)
/// </summary>
public sealed class GameRoom
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<ClientSession> _members;
    private readonly Game _game;
    private readonly Action<GameRoom> _onClosed;
    private bool _started;
    private bool _finished;

    public int Id { get; }

    public GameRoom(int id, IReadOnlyList<ClientSession> members, Action<GameRoom> onClosed)
    {
        Id = id;
        _members = members.ToList();
        _onClosed = onClosed;

        var names = UniqueNames(_members.Select(m => m.Name));
        _game = Game.CreateTwoPlayer(names[0], names[1]);

        for (int i = 0; i < _members.Count; i++)
        {
            _members[i].Room = this;
            _members[i].PlayerId = _game.Players[i].Id;
        }
    }

    public async Task StartAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_finished) return; // 시작하기 전에 누군가 나가서 이미 종료 처리됨

            _started = true;
            Log.Good($"ROOM {Id}", $"게임 시작: {string.Join(" vs ", _members.Select(m => m.Label))}");
            await SendStartNoticesAsync();
            await BroadcastAsync(new StateUpdate(_game.ToSnapshot()));
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task HandleMoveAsync(ClientSession from, Position target) =>
        ApplyAsync(from, $"이동 -> {target}", game =>
            game.TryMove(target, out var error) ? null : error);

    public Task HandlePlaceWallAsync(ClientSession from, Wall wall) =>
        ApplyAsync(from, $"벽 {wall}", game =>
            game.TryPlaceWall(wall, out var error) ? null : error);

    /// <summary>
    /// 요청 처리 공통 흐름: 종료 여부 / 차례 확인 → 규칙 검사 및 적용 → 결과 전송
    /// </summary>
    private async Task ApplyAsync(ClientSession from, string description, Func<Game, string?> action)
    {
        await _gate.WaitAsync();
        try
        {
            string? error = _finished ? "이미 끝난 게임입니다."
                : _game.CurrentPlayer.Id != from.PlayerId ? "상대의 차례입니다. 기다려 주세요."
                : action(_game);

            if (error != null)
            {
                Log.Warn($"ROOM {Id}", $"{from.Label} 거절: {description} ({error})");
                await from.SendAsync(new ErrorNotice(error));
                return;
            }

            Log.Info($"ROOM {Id}", $"{from.Label} {description}");
            await BroadcastAsync(new StateUpdate(_game.ToSnapshot()));

            var winner = _game.Winner;
            if (winner == null) return;

            _finished = true;
            Log.Good($"ROOM {Id}", $"게임 종료 - 승자: {winner.Name}");
            await BroadcastAsync(new GameOverNotice(winner.Id, $"{winner.Name} 님이 목표 지점에 도착했습니다."));
            _onClosed(this);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>참가자 한 명의 연결이 끊기면 남은 사람의 승리로 끝낸다.</summary>
    public async Task HandleDisconnectAsync(ClientSession left)
    {
        await _gate.WaitAsync();
        try
        {
            _members.Remove(left);
            if (_finished || _members.Count == 0)
            {
                _finished = true;
                return;
            }

            _finished = true;
            var winner = _game.Players.First(p => p.Id == _members[0].PlayerId);
            _game.EndByForfeit(winner);
            Log.Warn($"ROOM {Id}", $"{left.Label} 연결 끊김 -> {winner.Name} 승리 처리");

            // 시작 알림을 보내기도 전에 나간 경우, 남은 사람이 자기 번호를 알 수 있게 먼저 보낸다
            if (!_started)
                await SendStartNoticesAsync();

            await BroadcastAsync(new StateUpdate(_game.ToSnapshot()));
            await BroadcastAsync(new GameOverNotice(winner.Id, $"{left.Name} 님의 연결이 끊어졌습니다."));
            _onClosed(this);
        }
        finally
        {
            _gate.Release();
        }
    }

    // 아래는 _gate 안에서만 호출한다

    private async Task SendStartNoticesAsync()
    {
        foreach (var m in _members)
            await m.SendAsync(new GameStartNotice(Id, m.PlayerId));
    }

    private Task BroadcastAsync(Packet packet) =>
        Task.WhenAll(_members.Select(m => m.SendAsync(packet)));

    /// <summary>같은 닉네임이 있으면 뒤 사람에게 (2), (3)... 을 붙여 화면에서 구분할 수 있게 한다.</summary>
    private static List<string> UniqueNames(IEnumerable<string> names)
    {
        var result = new List<string>();
        foreach (var name in names)
        {
            var unique = name;
            for (int n = 2; result.Contains(unique); n++)
                unique = $"{name}({n})";
            result.Add(unique);
        }
        return result;
    }
}
