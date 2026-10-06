namespace Quoridor.Client.UI;

/// <summary>온라인 접속 정보 (화면 표시용)</summary>
public sealed record SessionInfo(int MyPlayerId, int RoomId, string Server);
