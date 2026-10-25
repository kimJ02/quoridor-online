using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Quoridor.Net;

namespace Quoridor.Server;

/// <summary>
/// TCP 리스너. 접속을 받아 세션을 만들고, 하트비트가 끊긴 세션을 정리한다.
/// </summary>
public sealed class GameServer
{
    private readonly int _port;
    private readonly IPAddress _bindAddress;
    private readonly ConcurrentDictionary<int, ClientSession> _sessions = new();
    private readonly Matchmaker _matchmaker;
    private int _nextSessionId;

    /// <param name="port">대기할 포트</param>
    /// <param name="bindAddress">
    /// 접속을 받을 주소. 기본값 Any = 다른 PC 접속 허용.
    /// 테스트처럼 이 PC 안에서만 쓸 때는 IPAddress.Loopback.
    /// </param>
    public GameServer(int port, IPAddress? bindAddress = null, bool enableDebugActions = false)
    {
        _port = port;
        _matchmaker = new Matchmaker(enableDebugActions);
        _bindAddress = bindAddress ?? IPAddress.Any;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        // 소켓을 직접 만들어 Bind → Listen → Accept 순서로 접속을 받는다
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(_bindAddress, _port));
        listener.Listen(backlog: 16);
        Log.Good("SERVER", $"포트 {_port} 에서 접속 대기 중");

        _ = MonitorHeartbeatsAsync(ct);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                Socket socket = await listener.AcceptAsync(ct); // 접속 하나당 새 소켓
                socket.NoDelay = true; // 작은 패킷을 바로 보내도록 (Nagle 알고리즘 끔)

                var session = new ClientSession(Interlocked.Increment(ref _nextSessionId), socket, this);
                _sessions[session.Id] = session;
                Log.Info("CONNECT", $"#{session.Id} {session.RemoteAddress} (접속자 {_sessions.Count}명)");

                _ = session.RunAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C
        }
        finally
        {
            listener.Close();
            foreach (var s in _sessions.Values) s.Close();
            Log.Warn("SERVER", "서버 종료");
        }
    }

    internal Task OnLoggedInAsync(ClientSession session, string? token) => _matchmaker.LoginAsync(session, token);
    internal Task SelectTeamAsync(ClientSession session, Quoridor.Core.TeamId team, int? roomId) => _matchmaker.SelectTeamAsync(session, team, roomId);

    internal void OnDisconnected(ClientSession session, string reason)
    {
        if (!_sessions.TryRemove(session.Id, out _)) return;

        Log.Info("DISCONN", $"{session.Label} - {reason} (접속자 {_sessions.Count}명)");
        _ = _matchmaker.RemoveAsync(session);
    }

    /// <summary>일정 시간 패킷이 없는 세션(비정상 종료, 네트워크 단절)을 끊는다.</summary>
    private async Task MonitorHeartbeatsAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                var now = DateTime.UtcNow;
                foreach (var s in _sessions.Values)
                {
                    if (now - s.LastReceived > Protocol.HeartbeatTimeout)
                    {
                        Log.Warn("TIMEOUT", $"{s.Label} 응답 없음 ({Protocol.HeartbeatTimeout.TotalSeconds}초)");
                        s.Close();
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
