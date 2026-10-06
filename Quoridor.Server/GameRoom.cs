using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Server;

/// <summary>
/// 게임 한 판. 서버가 게임 상태의 유일한 원본(Authoritative)을 가지고
/// 클라이언트의 요청을 규칙대로 검사한 뒤 결과를 모든 참가자에게 보낸다.
/// </summary>
public sealed class GameRoom
{
    private readonly object _sync = new();
    private readonly List<ClientSession> _members;
    private readonly Game _game;
    private readonly Action<GameRoom> _onClosed;
    private bool _finished;

    public int Id { get; }

    public GameRoom(int id, IReadOnlyList<ClientSession> members, Action<GameRoom> onClosed)
    {
        Id = id;
        _members = members.ToList();
        _onClosed = onClosed;
        _game = Game.CreateTwoPlayer(_members[0].Name, _members[1].Name);

        for (int i = 0; i < _members.Count; i++)
        {
            _members[i].Room = this;
            _members[i].PlayerId = _game.Players[i].Id;
        }
    }

    public async Task StartAsync()
    {
        Log.Good($"ROOM {Id}", $"게임 시작: {string.Join(" vs ", _members.Select(m => m.Label))}");

        GameSnapshot snapshot;
        lock (_sync) snapshot = _game.ToSnapshot();

        foreach (var m in _members)
            await m.SendAsync(new GameStartNotice(Id, m.PlayerId));
        await BroadcastAsync(new StateUpdate(snapshot));
    }

    public Task HandleMoveAsync(ClientSession from, Position target) =>
        ApplyAsync(from, $"이동 -> {target}", game =>
            game.TryMove(target, out var error) ? null : error);

    public Task HandlePlaceWallAsync(ClientSession from, Wall wall) =>
        ApplyAsync(from, $"벽 {wall}", game =>
            game.TryPlaceWall(wall, out var error) ? null : error);

    /// <summary>
    /// 요청 처리 공통 흐름
    ///   1. 잠금 안에서: 종료 여부 / 차례 확인 → 규칙 검사 및 적용 → 스냅샷 생성
    ///   2. 잠금 밖에서: 결과 전송 (네트워크 대기 중에 잠금을 잡고 있지 않도록)
    /// </summary>
    private async Task ApplyAsync(ClientSession from, string description, Func<Game, string?> action)
    {
        string? error;
        GameSnapshot? snapshot = null;
        Player? winner = null;

        lock (_sync)
        {
            if (_finished)
                error = "이미 끝난 게임입니다.";
            else if (_game.CurrentPlayer.Id != from.PlayerId)
                error = "상대의 차례입니다. 기다려 주세요.";
            else
                error = action(_game);

            if (error == null)
            {
                snapshot = _game.ToSnapshot();
                winner = _game.Winner;
                if (winner != null) _finished = true;
            }
        }

        if (error != null)
        {
            Log.Warn($"ROOM {Id}", $"{from.Label} 거절: {description} ({error})");
            await from.SendAsync(new ErrorNotice(error));
            return;
        }

        Log.Info($"ROOM {Id}", $"{from.Label} {description}");
        await BroadcastAsync(new StateUpdate(snapshot!));

        if (winner != null)
        {
            Log.Good($"ROOM {Id}", $"게임 종료 - 승자: {winner.Name}");
            await BroadcastAsync(new GameOverNotice(winner.Id, $"{winner.Name} 님이 목표 지점에 도착했습니다."));
            _onClosed(this);
        }
    }

    /// <summary>참가자 한 명의 연결이 끊기면 남은 사람의 승리로 끝낸다.</summary>
    public async Task HandleDisconnectAsync(ClientSession left)
    {
        Player? winner;
        GameSnapshot snapshot;

        lock (_sync)
        {
            _members.Remove(left);
            if (_finished || _members.Count == 0)
            {
                _finished = true;
                return;
            }

            _finished = true;
            winner = _game.Players.First(p => p.Id == _members[0].PlayerId);
            _game.EndByForfeit(winner);
            snapshot = _game.ToSnapshot();
        }

        Log.Warn($"ROOM {Id}", $"{left.Label} 연결 끊김 -> {winner.Name} 승리 처리");
        await BroadcastAsync(new StateUpdate(snapshot));
        await BroadcastAsync(new GameOverNotice(winner.Id, $"{left.Name} 님의 연결이 끊어졌습니다."));
        _onClosed(this);
    }

    private async Task BroadcastAsync(Packet packet)
    {
        List<ClientSession> targets;
        lock (_sync) targets = _members.ToList();

        await Task.WhenAll(targets.Select(m => m.SendAsync(packet)));
    }
}
