using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Server;

/// <summary>팀 선택을 직렬화하여 마지막 빈자리에 두 접속이 들어가는 경쟁을 방지한다.</summary>
public sealed class Matchmaker
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();
    private readonly Dictionary<int, GameRoom> _rooms = new();
    private int _nextRoomId;
    private readonly bool _enableDebugActions;

    public Matchmaker(bool enableDebugActions = false) => _enableDebugActions = enableDebugActions;

    public async Task LoginAsync(ClientSession session, string? token)
    {
        await _gate.WaitAsync();
        try
        {
            if (!string.IsNullOrEmpty(token))
            {
                GameRoom[] rooms;
                lock (_sync) rooms = _rooms.Values.ToArray();
                foreach (var room in rooms)
                    if (await room.TryReconnectAsync(session, token) != GameRoom.ReconnectResult.Unavailable) return;
                await session.SendAsync(new ErrorNotice("재접속 토큰이 유효하지 않습니다. 새 대기방에 참가할 수 있습니다."));
            }
            await session.SendAsync(new WelcomeResponse(session.Id, session.ReconnectToken));
            await session.SendAsync(new WaitingNotice(0));
        }
        finally { _gate.Release(); }
    }

    public async Task SelectTeamAsync(ClientSession session, TeamId team, int? roomId)
    {
        await _gate.WaitAsync();
        try
        {
            if (!Enum.IsDefined(team) || roomId is < 1)
            {
                await session.SendAsync(new ErrorNotice("팀 또는 방 번호가 올바르지 않습니다."));
                return;
            }
            // 게임 시작 전 대기실이면 지금 방에서 나온 뒤 다시 고를 수 있다
            if (session.Room != null && !await session.Room.LeaveLobbyAsync(session))
            {
                await session.SendAsync(new ErrorNotice("게임이 시작된 뒤에는 팀을 바꿀 수 없습니다."));
                return;
            }
            GameRoom room;
            lock (_sync)
            {
                var existing = roomId.HasValue ? _rooms.GetValueOrDefault(roomId.Value)
                    : _rooms.Values.OrderBy(r => r.Id).FirstOrDefault(r => r.HasSpace(team));
                if (existing != null)
                {
                    room = existing;
                }
                else
                {
                    // 방 번호를 지정했는데 아직 없으면 그 번호로 새로 만든다 (네 명이 같은 번호로 모이기)
                    int id = roomId ?? NextFreeRoomId();
                    room = new GameRoom(id, OnRoomClosed, _enableDebugActions);
                    _rooms.Add(id, room);
                    _nextRoomId = Math.Max(_nextRoomId, id);
                    Log.Info("MATCH", $"방 {id} 생성");
                }
            }
            await room.JoinAsync(session, team);
        }
        finally { _gate.Release(); }
    }

    public async Task RemoveAsync(ClientSession session)
    {
        await _gate.WaitAsync();
        try
        {
            if (session.Room != null) await session.Room.HandleDisconnectAsync(session);
        }
        finally { _gate.Release(); }
    }

    /// <summary>번호 없이 팀을 고른 경우 쓸 새 방 번호 (지정 번호로 만든 방과 겹치지 않게)</summary>
    private int NextFreeRoomId()
    {
        int id = _nextRoomId + 1;
        while (_rooms.ContainsKey(id)) id++;
        return id;
    }

    private void OnRoomClosed(GameRoom room)
    {
        lock (_sync)
        {
            if (_rooms.Remove(room.Id)) Log.Info($"ROOM {room.Id}", "방 정리 완료");
        }
    }
}
