using Quoridor.Net;

namespace Quoridor.Server;

/// <summary>로그인한 순서대로 대기열에 넣고, 인원이 차면 방을 만든다.</summary>
public sealed class Matchmaker
{
    private readonly object _sync = new();
    private readonly List<ClientSession> _waiting = new();
    private readonly Dictionary<int, GameRoom> _rooms = new();
    private readonly int _playersPerRoom;
    private int _nextRoomId;

    public Matchmaker(int playersPerRoom)
    {
        _playersPerRoom = playersPerRoom;
    }

    public int RoomCount
    {
        get { lock (_sync) return _rooms.Count; }
    }

    public async Task EnqueueAsync(ClientSession session)
    {
        GameRoom? room = null;
        List<ClientSession> waiting;

        lock (_sync)
        {
            _waiting.Add(session);
            if (_waiting.Count >= _playersPerRoom)
            {
                var members = _waiting.Take(_playersPerRoom).ToList();
                _waiting.RemoveRange(0, _playersPerRoom);
                room = new GameRoom(++_nextRoomId, members, OnRoomClosed);
                _rooms[room.Id] = room;
            }
            waiting = _waiting.ToList();
        }

        if (room != null)
            await room.StartAsync();

        foreach (var s in waiting)
            await s.SendAsync(new WaitingNotice(waiting.Count));

        if (room == null)
            Log.Info("MATCH", $"{session.Label} 대기열 등록 ({waiting.Count}/{_playersPerRoom})");
    }

    public void Remove(ClientSession session)
    {
        lock (_sync)
        {
            if (_waiting.Remove(session))
                Log.Info("MATCH", $"{session.Label} 대기열에서 제거");
        }
    }

    private void OnRoomClosed(GameRoom room)
    {
        lock (_sync)
        {
            if (_rooms.Remove(room.Id))
                Log.Info($"ROOM {room.Id}", "방 정리 완료");
        }
    }
}
