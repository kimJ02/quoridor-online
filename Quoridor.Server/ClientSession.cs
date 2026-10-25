using System.Net.Sockets;
using Quoridor.Net;

namespace Quoridor.Server;

/// <summary>
/// 접속한 클라이언트 하나. 수신 루프를 돌면서 받은 패킷을 처리한다.
/// </summary>
public sealed class ClientSession
{
    private readonly Socket _socket;
    private readonly PacketStream _stream;
    private readonly GameServer _server;
    private readonly CancellationTokenSource _cts = new();
    private long _lastReceivedTicks = DateTime.UtcNow.Ticks;
    private int _closed;

    public int Id { get; }
    public string RemoteAddress { get; }
    public string Name { get; private set; } = "";
    public bool IsLoggedIn { get; private set; }

    /// <summary>참가 중인 방 (매칭 전에는 null)</summary>
    public GameRoom? Room { get; set; }

    /// <summary>방 안에서의 플레이어 번호 (1, 2 ...)</summary>
    public int PlayerId { get; set; }
    public string ReconnectToken { get; set; } = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    public DateTime LastReceived => new(Interlocked.Read(ref _lastReceivedTicks), DateTimeKind.Utc);

    public string Label => IsLoggedIn ? $"#{Id} {Name}" : $"#{Id}";

    public ClientSession(int id, Socket socket, GameServer server)
    {
        Id = id;
        _socket = socket;
        _server = server;
        _stream = new PacketStream(socket);
        RemoteAddress = socket.RemoteEndPoint?.ToString() ?? "?";
    }

    public async Task RunAsync(CancellationToken serverToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(serverToken, _cts.Token);
        var ct = linked.Token;
        string reason = "연결 종료";

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var packet = await _stream.ReceiveAsync(ct);
                if (packet == null) break;

                Interlocked.Exchange(ref _lastReceivedTicks, DateTime.UtcNow.Ticks);
                await HandleAsync(packet);
            }
        }
        catch (OperationCanceledException)
        {
            reason = "서버에서 연결 종료";
        }
        catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException)
        {
            reason = "연결이 끊어짐";
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or NotSupportedException)
        {
            // NotSupportedException: "type" 필드가 없는 JSON 등
            reason = $"잘못된 패킷 ({ex.Message})";
        }
        catch (Exception ex)
        {
            reason = $"처리 중 오류 ({ex.GetType().Name}: {ex.Message})";
        }
        finally
        {
            Close();
            _server.OnDisconnected(this, reason);
        }
    }

    private async Task HandleAsync(Packet packet)
    {
        switch (packet)
        {
            case HeartbeatRequest:
                break;

            case LoginRequest login when !IsLoggedIn:
                Name = SanitizeName(login.Name, Id);
                IsLoggedIn = true;
                Log.Info("LOGIN", $"{Label} ({RemoteAddress})");
                await _server.OnLoggedInAsync(this, login.ReconnectToken);
                break;

            case MoveRequest move when Room != null:
                await Room.HandleMoveAsync(this, move.Target, move.PawnId, move.Special);
                break;

            case PlaceWallRequest place when Room != null:
                await Room.HandlePlaceWallAsync(this, place.Wall);
                break;

            case SelectTeamRequest select when IsLoggedIn:
                await _server.SelectTeamAsync(this, select.Team, select.RoomId);
                break;
            case UseItemRequest item when Room != null:
                await Room.HandleUseItemAsync(this, item.Item, item.TargetWall);
                break;
            case DebugSkipRequest when Room != null:
                await Room.HandleDebugSkipAsync(this);
                break;
            case DebugSpawnItemRequest spawn when Room != null:
                await Room.HandleDebugSpawnItemAsync(this, spawn.Item);
                break;
            case MoveRequest or PlaceWallRequest or UseItemRequest or DebugSkipRequest or DebugSpawnItemRequest:
                await SendAsync(new ErrorNotice("아직 게임이 시작되지 않았습니다."));
                break;

            default:
                await SendAsync(new ErrorNotice("처리할 수 없는 요청입니다."));
                break;
        }
    }

    /// <summary>패킷 전송. 실패하면 연결을 끊는다. (수신 루프가 정리 작업을 한다)</summary>
    public async Task SendAsync(Packet packet)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        try
        {
            await _stream.SendAsync(packet, _cts.Token);
        }
        catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException or OperationCanceledException)
        {
            Close();
        }
    }

    /// <summary>연결을 닫는다. 여러 번 호출해도 안전하다.</summary>
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        _cts.Cancel();
        try { _socket.Shutdown(SocketShutdown.Both); } // 상대에게 정상 종료(FIN)를 알린다
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        _socket.Close();
    }

    private static string SanitizeName(string? name, int id)
    {
        var trimmed = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (trimmed.Length == 0) return $"Player{id}";
        return trimmed.Length > Protocol.MaxNameLength ? trimmed[..Protocol.MaxNameLength] : trimmed;
    }
}
