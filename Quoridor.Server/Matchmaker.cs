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
            if (session.Room != null || !Enum.IsDefined(team))
            {
                await session.SendAsync(new ErrorNotice("이미 방에 참가했거나 팀 선택이 올바르지 않습니다."));
                return;
            }
            GameRoom? room;
            lock (_sync)
            {
                room = roomId.HasValue ? _rooms.GetValueOrDefault(roomId.Value)
                    : _rooms.Values.OrderBy(r => r.Id).FirstOrDefault(r => r.HasSpace(team));
                if (room == null && !roomId.HasValue)
                {
                    room = new GameRoom(++_nextRoomId, OnRoomClosed, _enableDebugActions);
                    _rooms.Add(room.Id, room);
                }
            }
            if (room == null)
            {
                await session.SendAsync(new ErrorNotice("해당 방을 찾을 수 없습니다."));
                return;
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

    private void OnRoomClosed(GameRoom room)
    {
        lock (_sync) _rooms.Remove(room.Id);
    }
}
