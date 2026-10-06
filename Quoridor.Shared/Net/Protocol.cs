namespace Quoridor.Net;

/// <summary>서버와 클라이언트가 공유하는 통신 상수</summary>
public static class Protocol
{
    public const int DefaultPort = 7777;

    /// <summary>패킷 헤더(본문 길이) 크기. 4바이트 빅엔디언 int.</summary>
    public const int HeaderSize = 4;

    /// <summary>비정상적으로 큰 패킷을 막기 위한 상한 (64KB)</summary>
    public const int MaxPacketSize = 64 * 1024;

    /// <summary>클라이언트가 하트비트를 보내는 주기</summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(5);

    /// <summary>이 시간 동안 아무 패킷도 오지 않으면 서버가 연결을 끊는다</summary>
    public static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromSeconds(15);

    public const int MaxNameLength = 12;
}
