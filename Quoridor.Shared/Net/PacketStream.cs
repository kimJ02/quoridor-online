using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Quoridor.Net;

/// <summary>
/// TCP 스트림 위에서 패킷 단위로 주고받는다.
///
/// TCP 는 경계가 없는 바이트 스트림이라 한 번의 Read 로 패킷이 잘려서 오거나
/// 여러 개가 붙어서 올 수 있다. 그래서 각 패킷 앞에 본문 길이를 붙여 보낸다.
///
///   +----------------+------------------------------+
///   | 길이 (4 byte)  | 본문 (UTF-8 JSON, 길이 byte) |
///   +----------------+------------------------------+
/// </summary>
public sealed class PacketStream : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public PacketStream(NetworkStream stream)
    {
        _stream = stream;
    }

    /// <summary>
    /// 패킷 하나를 보낸다. 여러 스레드에서 동시에 호출해도
    /// 패킷이 섞이지 않도록 쓰기 잠금을 건다.
    /// </summary>
    public async Task SendAsync(Packet packet, CancellationToken ct = default)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(packet, JsonOptions);
        if (body.Length > Protocol.MaxPacketSize)
            throw new InvalidOperationException($"패킷이 너무 큽니다: {body.Length} bytes");

        byte[] frame = new byte[Protocol.HeaderSize + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, Protocol.HeaderSize);

        await _writeLock.WaitAsync(ct);
        try
        {
            await _stream.WriteAsync(frame, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>패킷 하나를 받는다. 상대가 연결을 정상 종료하면 null.</summary>
    public async Task<Packet?> ReceiveAsync(CancellationToken ct = default)
    {
        byte[] header = new byte[Protocol.HeaderSize];
        if (!await ReadExactAsync(header, ct))
            return null;

        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length <= 0 || length > Protocol.MaxPacketSize)
            throw new InvalidDataException($"잘못된 패킷 길이: {length}");

        byte[] body = new byte[length];
        if (!await ReadExactAsync(body, ct))
            return null;

        return JsonSerializer.Deserialize<Packet>(body, JsonOptions)
               ?? throw new InvalidDataException("빈 패킷");
    }

    /// <summary>buffer 가 가득 찰 때까지 읽는다. 도중에 연결이 끊기면 false.</summary>
    private async Task<bool> ReadExactAsync(byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await _stream.ReadAsync(buffer.AsMemory(offset), ct);
            if (read == 0) return false;
            offset += read;
        }
        return true;
    }

    public void Dispose()
    {
        _stream.Dispose();
        _writeLock.Dispose();
    }
}
