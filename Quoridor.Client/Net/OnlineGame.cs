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
    private sealed record KeyEvent(ConsoleKeyInfo Key) : Event;
    private sealed record DisconnectedEvent(string Reason) : Event;
    private sealed record TickEvent : Event;

    private readonly AutoResetEvent _inputHandled = new(false);
    private readonly Channel<Event> _events = Channel.CreateUnbounded<Event>();
    private readonly PacketStream _stream;
    private readonly string _server;
    private readonly string? _shareAddress; // 방을 만든 경우 상대에게 알려 줄 이 PC 의 주소
    private readonly CancellationTokenSource _cts = new();

    private Game? _game;
    private int _myId;
    private int _roomId;
    private string? _error;
    private bool _helpOpen;
    private bool _debugActionsEnabled;
    private WallPreview? _wallPreview;
    private WallRecoveryPreview? _recoveryPreview;
    private bool _wallPending;
    private string _inputBuffer = "";
    private int _waitingCount = 1;
    private int _tick;
    private (int Width, int Height) _drawnSize; // 마지막으로 그렸을 때의 창 크기
    private GameOverNotice? _gameOver;
    private string? _disconnectReason;
    private readonly TeamId? _initialTeam;
    private readonly int? _initialRoom;
    private readonly string _host;
    private readonly int _port;
    private readonly string _name;
    private string? _reconnectToken;
    private List<LobbyMember> _members = new();

    private OnlineGame(PacketStream stream, string server, string? shareAddress, string host, int port, string name, TeamId? initialTeam, int? initialRoom, string? reconnectToken)
    {
        _stream = stream;
        _server = server;
        _shareAddress = shareAddress;
        _host = host; _port = port; _name = name;
        _initialTeam = initialTeam; _initialRoom = initialRoom; _reconnectToken = reconnectToken;
    }

    /// <summary>서버에 접속하고 로그인한 뒤 게임을 진행한다.</summary>
    /// <param name="shareAddress">방을 만든 경우, 상대에게 알려 줄 이 PC 의 주소 (대기 화면에 크게 표시)</param>
    public static async Task RunAsync(string host, int port, string name, string? shareAddress = null, TeamId? initialTeam = null, int? initialRoom = null)
    {
        // 소켓을 직접 만들어 서버에 Connect 한다
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        {
            try
            {
                await socket.ConnectAsync(host, port, timeout.Token);
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                socket.Dispose();
                Renderer.RenderConnectionError($"{host}:{port}", ex is SocketException se ? se.Message : "응답 시간 초과");
                Console.ReadLine();
                return;
            }
        }

        using var stream = new PacketStream(socket); // stream 을 닫으면 소켓도 닫힌다
        string? reconnectToken = ReconnectStore.Read(host, port, name);
        await stream.SendAsync(new LoginRequest(name, reconnectToken));

        string server = shareAddress != null ? $"{shareAddress}:{port} (내가 만든 방)" : $"{host}:{port}";
        var game = new OnlineGame(stream, server, shareAddress, host, port, name, initialTeam, initialRoom, reconnectToken);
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
                KeyEvent k => await HandleKeyAsync(k.Key),
                DisconnectedEvent d => HandleDisconnected(d.Reason),
                TickEvent => HandleTick(),
                _ => true,
            };

            if (!keepRunning) _cts.Cancel();
            if (ev is InputEvent or KeyEvent) _inputHandled.Set();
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
            case WelcomeResponse welcome:
                // 기존 연결이 아직 살아 있는 동안 받은 토큰을 바꾸면 원래 슬롯에 복귀할 수 없게 된다.
                if (welcome.ReconnectPending)
                {
                    _disconnectReason = "이전 연결 정리 중입니다. 잠시 후 같은 서버 주소와 닉네임으로 재실행하세요. 복귀 토큰은 유지됩니다.";
                    break;
                }
                bool resuming = welcome.Reconnected;
                _reconnectToken = welcome.ReconnectToken;
                ReconnectStore.Save(_host, _port, _name, _reconnectToken);
                if (!resuming && _initialTeam is { } team) _ = SendAsync(new SelectTeamRequest(team, _initialRoom));
                break;

            case LobbyNotice lobby:
                _roomId = lobby.RoomId;
                _members = lobby.Members;
                _waitingCount = lobby.Members.Count;
                break;

            case WaitingNotice w:
                _waitingCount = w.WaitingCount;
                break;

            case GameStartNotice start:
                _roomId = start.RoomId;
                _myId = start.YourPlayerId;
                _debugActionsEnabled = start.DebugActionsEnabled;
                break;

            case StateUpdate state:
                if (_wallPending || (_game != null && (_game.CurrentIndex != state.State.CurrentIndex || _game.TurnCount != state.State.TurnCount)))
                    CloseWallPreview();
                _game = Game.FromSnapshot(state.State);
                if (!IsMyTurn) CloseWallPreview();
                _error = null;
                if (_recoveryPreview != null)
                {
                    _recoveryPreview.Refresh(_game);
                    if (_recoveryPreview.SelectedWall == null)
                    {
                        CloseWallPreview();
                        _error = "회수할 벽이 없습니다.";
                    }
                }
                break;

            case ErrorNotice e:
                _wallPending = false;
                _error = e.Message;
                break;

            case GameOverNotice over:
                CloseWallPreview();
                _helpOpen = false; // 도움말에 가려 승패 화면을 못 보고 Enter 로 바로 꺼지지 않도록
                _gameOver = over;
                ReconnectStore.Remove(_host, _port, _name);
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

        if (_recoveryPreview != null)
        {
            if (_wallPending) return true;
            _error = null;
            string selection = line.Trim().ToLowerInvariant();
            if (selection.Length == 0) return await ConfirmRecoveryAsync();
            if (selection is "취소" or "esc") CloseWallPreview();
            else if (TryDirectionKey(selection, out var direction)) _recoveryPreview.HandleKey(direction);
            else _error = "WASD 선택 | Enter 회수 | Esc 취소";
            Redraw();
            return true;
        }

        if (_wallPreview != null)
        {
            if (_wallPending) return true;
            _error = null;
            if (line.Trim().Length == 0) return await ConfirmWallAsync();
            if (line.Trim().ToLowerInvariant() is "취소" or "esc") CloseWallPreview();
            else if (line.Trim().ToLowerInvariant() is "w" or "a" or "s" or "d" or "r" or "/r")
                _wallPreview.HandleKey(line.Trim().TrimStart('/').ToUpperInvariant()[0] switch
                {
                    'W' => ConsoleKey.W, 'A' => ConsoleKey.A, 'S' => ConsoleKey.S,
                    'D' => ConsoleKey.D, _ => ConsoleKey.R,
                });
            else _error = "벽 미리보기: WASD 이동, R 회전, Enter 설치, Esc 취소";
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

            case CommandType.SelectTeam:
                if (_game != null) { _error = "게임이 시작된 뒤에는 팀을 바꿀 수 없습니다."; break; }
                await SendAsync(new SelectTeamRequest(command.Team!.Value, command.RoomId));
                break;

            case CommandType.Move or CommandType.PlaceWall or CommandType.UseItem or CommandType.DebugSkip or CommandType.DebugSpawnItem when _game == null:
                _error = "아직 팀 배정이 끝나지 않았습니다. 팀 1 / 팀 2로 선택하세요.";
                break;

            case CommandType.Move or CommandType.PlaceWall or CommandType.UseItem or CommandType.DebugSkip when !IsMyTurn:
                _error = "현재 내 행동 차례가 아닙니다. 기다려 주세요.";
                break;

            case CommandType.PlaceWall:
                _wallPreview = new WallPreview(command.Wall);
                break;

            case CommandType.UseItem when IsRecoverySelection(command):
                if (WallRecoveryPreview.TryCreate(_game!, _myId, command.ItemSlot, out var recovery, out var recoveryError))
                    _recoveryPreview = recovery;
                else _error = recoveryError;
                break;

            case CommandType.Move or CommandType.UseItem or CommandType.DebugSkip or CommandType.DebugSpawnItem:
                if (ActionRequestFactory.TryCreate(_game!, _myId, command, out var request, out var error, _debugActionsEnabled))
                    await SendAsync(request!);
                else
                    _error = error;
                break;
        }

        Redraw();
        return true;
    }

    private async Task<bool> HandleKeyAsync(ConsoleKeyInfo key)
    {
        if (_gameOver != null || _disconnectReason != null)
            return key.Key != ConsoleKey.Enter;
        if (_helpOpen)
        {
            _helpOpen = false;
            Redraw();
            return true;
        }
        if (_recoveryPreview != null)
        {
            if (_wallPending) return true;
            if (key.Key == ConsoleKey.Escape) CloseWallPreview();
            else if (key.Key == ConsoleKey.Enter) return await ConfirmRecoveryAsync();
            else _recoveryPreview.HandleKey(key.Key);
            _error = null;
            Redraw();
            return true;
        }
        if (_wallPreview != null)
        {
            if (_wallPending) return true;
            if (key.Key == ConsoleKey.Escape) CloseWallPreview();
            else if (key.Key == ConsoleKey.Enter) return await ConfirmWallAsync();
            else _wallPreview.HandleKey(key.Key);
            _error = null;
            Redraw();
            return true;
        }
        if (key.Key == ConsoleKey.Enter)
        {
            string line = _inputBuffer;
            _inputBuffer = "";
            return await HandleInputAsync(line);
        }
        if (key.Key == ConsoleKey.Escape) _inputBuffer = "";
        else if (key.Key == ConsoleKey.Backspace && _inputBuffer.Length > 0)
            _inputBuffer = _inputBuffer[..^1];
        else if (!char.IsControl(key.KeyChar)) _inputBuffer += key.KeyChar;
        Redraw();
        return true;
    }

    private bool IsRecoverySelection(Command command)
    {
        if (_game == null || command.Item != null || command.ItemWall != null || command.ItemSlot < 1)
            return false;
        var inventory = _game.GetTeam(_game.CurrentPlayer.Team).Inventory;
        return command.ItemSlot <= inventory.Count && inventory[command.ItemSlot - 1] == ItemKind.RecoverWall;
    }

    private static bool TryDirectionKey(string input, out ConsoleKey key)
    {
        key = input switch
        {
            "w" => ConsoleKey.W, "a" => ConsoleKey.A,
            "s" => ConsoleKey.S, "d" => ConsoleKey.D, _ => default,
        };
        return input is "w" or "a" or "s" or "d";
    }

    private async Task<bool> ConfirmRecoveryAsync()
    {
        if (_wallPending || _recoveryPreview == null) return true;
        string error = "아직 게임이 시작되지 않았습니다.";
        if (_game == null || !_recoveryPreview.CanConfirm(_game, _myId, out error))
        {
            _error = error;
            Redraw();
            return true;
        }
        _wallPending = true;
        await SendAsync(new UseItemRequest(ItemKind.RecoverWall, _recoveryPreview.SelectedWall));
        Redraw();
        return true;
    }

    private async Task<bool> ConfirmWallAsync()
    {
        if (_wallPending || _wallPreview == null) return true;
        string error = "아직 게임이 시작되지 않았습니다.";
        if (_game == null || !_wallPreview.CanConfirm(_game, _myId, out error))
        {
            _error = _game == null ? "아직 게임이 시작되지 않았습니다." : error;
            Redraw();
            return true;
        }
        // 서버 응답 전에는 추가 확정을 막아 키 반복으로 같은 요청이 쌓이지 않게 한다.
        _wallPending = true;
        await SendAsync(new PlaceWallRequest(_wallPreview.Wall));
        Redraw();
        return true;
    }

    private void CloseWallPreview()
    {
        _wallPreview = null;
        _recoveryPreview = null;
        _wallPending = false;
    }

    private bool HandleDisconnected(string reason)
    {
        if (_gameOver != null || _disconnectReason != null) return true; // 승패 또는 재접속 대기 안내를 유지한다
        CloseWallPreview();
        _disconnectReason = reason;
        Redraw();
        return true;
    }

    private bool HandleTick()
    {
        _tick++;
        bool waitingAnimation = _game == null && !_helpOpen && _disconnectReason == null;

        // 창 크기가 바뀌면 콘솔이 줄을 제멋대로 다시 배치해 화면이 깨지므로 새로 그린다
        if (waitingAnimation || ConsoleSize() != _drawnSize)
            Redraw();
        return true;
    }

    /// <summary>현재 콘솔 창 크기. 출력이 파일/파이프로 리다이렉트된 경우 (0, 0).</summary>
    private static (int Width, int Height) ConsoleSize()
    {
        if (Console.IsOutputRedirected) return (0, 0);
        try
        {
            return (Console.WindowWidth, Console.WindowHeight);
        }
        catch (IOException)
        {
            return (0, 0);
        }
    }

    private bool IsMyTurn => _game != null && _game.WinningTeam == null && _game.CanAct(_myId);

    private void Redraw()
    {
        _drawnSize = ConsoleSize();
        if (_drawnSize.Width > 0 && _drawnSize.Width < Renderer.MinWidth)
        {
            Renderer.RenderTooSmall(_drawnSize.Width);
            return;
        }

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
            Renderer.RenderWaiting(_server, _waitingCount, _tick, _error, _shareAddress);
            if (_roomId > 0) Console.WriteLine($"  방 #{_roomId}: " + string.Join(", ", _members.Select(m => $"{(m.Team == TeamId.A ? 1 : 2)}팀 {m.Name} (말 {m.PlayerId})")));
            Console.Write("  명령 > " + _inputBuffer);
            return;
        }

        var session = new SessionInfo(_myId, _roomId, _server);
        if (_gameOver != null)
        {
            Renderer.RenderGameOver(_game, session, _gameOver.WinnerId, _gameOver.Reason);
            return;
        }

        var hints = IsMyTurn
            ? _game.Players.Where(p => p.Team == _game.CurrentPlayer.Team && !p.Finished).SelectMany(p => _game.GetValidMoves(p).Union(_game.GetSpecialMoves(p))).ToHashSet()
            : new HashSet<Position>();
        if (_recoveryPreview != null)
        {
            bool recoveryValid = _recoveryPreview.CanConfirm(_game, _myId, out var recoveryError);
            Renderer.RenderGame(_game, session, hints, _error ?? (recoveryValid ? null : recoveryError),
                _recoveryPreview.SelectedWall, recoveryValid, Theme.Online);
            Console.WriteLine("  벽 회수: " + _recoveryPreview.Description);
            Console.WriteLine(_wallPending ? "  회수 결과를 기다리는 중..." : "  WASD 선택 | Enter 회수 | Esc 취소");
            return;
        }
        string previewError = "";
        bool previewValid = _wallPreview?.CanConfirm(_game, _myId, out previewError) ?? true;
        Renderer.RenderGame(_game, session, hints, _error ?? (previewValid ? null : previewError), _wallPreview?.Wall, previewValid);
        if (_wallPreview != null)
        {
            Console.WriteLine("  벽 미리보기: " + _wallPreview.Description + (previewValid ? " (설치 가능)" : " (설치 불가)"));
            Console.WriteLine(_wallPending ? "  설치 결과를 기다리는 중..." : "  WASD 이동 | R 회전 | Enter 설치 | Esc 취소");
            return;
        }
        Renderer.WritePrompt(_game, session);
        Console.Write(_inputBuffer);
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

    /// <summary>입력을 이벤트로 전달해 미리보기와 서버 상태를 같은 루프에서 처리한다.</summary>
    private void StartInputThread()
    {
        var thread = new Thread(() =>
        {
            while (!_cts.IsCancellationRequested)
            {
                if (Console.IsInputRedirected)
                {
                    var line = Console.ReadLine();
                    _events.Writer.TryWrite(new InputEvent(line));
                    _inputHandled.WaitOne();
                    if (line == null) break;
                }
                else
                {
                    var key = Console.ReadKey(intercept: true);
                    _events.Writer.TryWrite(new KeyEvent(key));
                    _inputHandled.WaitOne();
                }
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
        catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException or OperationCanceledException)
        {
            _events.Writer.TryWrite(new DisconnectedEvent("서버로 데이터를 보낼 수 없습니다."));
        }
    }
}
