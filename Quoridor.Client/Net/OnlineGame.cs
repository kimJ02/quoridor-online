using System.Net.Sockets;
using System.Threading.Channels;
using Quoridor.Client.UI;
using Quoridor.Core;
using Quoridor.Net;

namespace Quoridor.Client.Net;

/// <summary>
/// 온라인 대전 진행.
///
/// 서버 수신, 키보드 입력, 하트비트, 화면 애니메이션이 각각 별도 작업으로 돌고
/// 모든 일을 하나의 이벤트 큐(Channel)에 넣는다. 메인 루프는 이 큐에서 하나씩 꺼내
/// 처리하므로 상태 변경이 한 곳(메인 루프)에서만 일어나 동기화 문제가 없다.
/// </summary>
public sealed class OnlineGame
{
    private abstract record Event;
    private sealed record PacketEvent(Packet Packet) : Event;
    private sealed record InputEvent(string? Line) : Event;
    private sealed record DisconnectedEvent(string Reason) : Event;
    private sealed record TickEvent : Event;

    private readonly Channel<Event> _events = Channel.CreateUnbounded<Event>();
    private readonly PacketStream _stream;
    private readonly string _server;
    private readonly CancellationTokenSource _cts = new();

    private Game? _game;
    private int _myId;
    private int _roomId;
    private string? _error;
    private bool _helpOpen;
    private int _waitingCount = 1;
    private int _tick;
    private GameOverNotice? _gameOver;
    private string? _disconnectReason;

    private OnlineGame(PacketStream stream, string server)
    {
        _stream = stream;
        _server = server;
    }

    /// <summary>서버에 접속하고 로그인한 뒤 게임을 진행한다.</summary>
    public static async Task RunAsync(string host, int port, string name)
    {
        using var tcp = new TcpClient { NoDelay = true };
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        {
            try
            {
                await tcp.ConnectAsync(host, port, timeout.Token);
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                Renderer.RenderConnectionError($"{host}:{port}", ex is SocketException se ? se.Message : "응답 시간 초과");
                Console.ReadLine();
                return;
            }
        }

        using var stream = new PacketStream(tcp.GetStream());
        await stream.SendAsync(new LoginRequest(name));

        var game = new OnlineGame(stream, $"{host}:{port}");
        await game.MainLoopAsync();
    }

    private async Task MainLoopAsync()
    {
        var ct = _cts.Token;
        _ = ReceiveLoopAsync(ct);
        _ = HeartbeatLoopAsync(ct);
        _ = TickLoopAsync(ct);
        StartInputThread();

        Redraw();
        await foreach (var ev in _events.Reader.ReadAllAsync(ct))
        {
            bool keepRunning = ev switch
            {
                PacketEvent p => HandlePacket(p.Packet),
                InputEvent i => await HandleInputAsync(i.Line),
                DisconnectedEvent d => HandleDisconnected(d.Reason),
                TickEvent => HandleTick(),
                _ => true,
            };

            if (!keepRunning) break;
        }

        _cts.Cancel();
    }

    // ------------------------------------------------------------------
    //  이벤트 처리 (메인 루프에서만 호출됨)
    // ------------------------------------------------------------------

    private bool HandlePacket(Packet packet)
    {
        // 게임이 끝난 뒤 늦게 도착한 패킷은 무시 (종료 화면이 이전 상태로 바뀌지 않도록)
        if (_gameOver != null) return true;

        switch (packet)
        {
            case WaitingNotice w:
                _waitingCount = w.WaitingCount;
                break;

            case GameStartNotice start:
                _roomId = start.RoomId;
                _myId = start.YourPlayerId;
                break;

            case StateUpdate state:
                _game = Game.FromSnapshot(state.State);
                _error = null;
                break;

            case ErrorNotice e:
                _error = e.Message;
                break;

            case GameOverNotice over:
                _gameOver = over;
                break;
        }

        Redraw();
        return true;
    }

    private async Task<bool> HandleInputAsync(string? line)
    {
        // 게임이 끝났거나 연결이 끊긴 화면에서는 Enter 로 종료
        if (line == null || _gameOver != null || _disconnectReason != null)
            return false;

        if (_helpOpen)
        {
            _helpOpen = false;
            Redraw();
            return true;
        }

        var command = CommandParser.Parse(line);
        _error = null;

        switch (command.Type)
        {
            case CommandType.Quit:
                return false;

            case CommandType.Help:
                _helpOpen = true;
                break;

            case CommandType.Invalid:
                _error = command.Error;
                break;

            case CommandType.Move or CommandType.PlaceWall when _game == null:
                _error = "아직 상대가 접속하지 않았습니다.";
                break;

            case CommandType.Move or CommandType.PlaceWall when !IsMyTurn:
                _error = "상대의 차례입니다. 기다려 주세요.";
                break;

            case CommandType.Move:
                await SendAsync(new MoveRequest(command.Target));
                break;

            case CommandType.PlaceWall:
                await SendAsync(new PlaceWallRequest(command.Wall));
                break;
        }

        Redraw();
        return true;
    }

    private bool HandleDisconnected(string reason)
    {
        if (_gameOver != null) return true; // 게임이 끝난 뒤 서버가 끊은 것은 무시
        _disconnectReason = reason;
        Redraw();
        return true;
    }

    private bool HandleTick()
    {
        _tick++;
        if (_game == null && !_helpOpen && _disconnectReason == null)
            Redraw(); // 대기 화면 애니메이션
        return true;
    }

    private bool IsMyTurn => _game != null && _game.Winner == null && _game.CurrentPlayer.Id == _myId;

    private void Redraw()
    {
        if (_disconnectReason != null)
        {
            Renderer.RenderDisconnected(_server, _disconnectReason);
            return;
        }
        if (_helpOpen)
        {
            HelpScreen.Render();
            return;
        }
        if (_game == null)
        {
            Renderer.RenderWaiting(_server, _waitingCount, _tick, _error);
            return;
        }

        var session = new SessionInfo(_myId, _roomId, _server);
        if (_gameOver != null)
        {
            Renderer.RenderGameOver(_game, session, _gameOver.WinnerId, _gameOver.Reason);
            return;
        }

        var hints = IsMyTurn ? _game.GetValidMoves(_game.CurrentPlayer) : new HashSet<Position>();
        Renderer.RenderGame(_game, session, hints, _error);
        Renderer.WritePrompt(_game, session);
    }

    // ------------------------------------------------------------------
    //  백그라운드 작업들 (이벤트 큐에 넣기만 한다)
    // ------------------------------------------------------------------

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        string reason = "서버가 연결을 종료했습니다.";
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var packet = await _stream.ReceiveAsync(ct);
                if (packet == null) break;
                _events.Writer.TryWrite(new PacketEvent(packet));
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            reason = $"서버와의 연결이 끊어졌습니다. ({ex.Message})";
        }
        _events.Writer.TryWrite(new DisconnectedEvent(reason));
    }

    private async Task HeartbeatLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Protocol.HeartbeatInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
                await SendAsync(new HeartbeatRequest());
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task TickLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(400));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
                _events.Writer.TryWrite(new TickEvent());
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Console.ReadLine 은 블로킹이므로 전용 스레드에서 읽는다.</summary>
    private void StartInputThread()
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                var line = Console.ReadLine();
                _events.Writer.TryWrite(new InputEvent(line));
                if (line == null) break;
            }
        })
        { IsBackground = true, Name = "ConsoleInput" };
        thread.Start();
    }

    private async Task SendAsync(Packet packet)
    {
        try
        {
            await _stream.SendAsync(packet, _cts.Token);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
        {
            _events.Writer.TryWrite(new DisconnectedEvent("서버로 데이터를 보낼 수 없습니다."));
        }
    }
}
