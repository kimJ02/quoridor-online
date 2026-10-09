using System.Text.Json.Serialization;
using Quoridor.Core;

namespace Quoridor.Net;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(LoginRequest), "C_Login")]
[JsonDerivedType(typeof(HeartbeatRequest), "C_Heartbeat")]
[JsonDerivedType(typeof(SelectTeamRequest), "C_SelectTeam")]
[JsonDerivedType(typeof(MoveRequest), "C_Move")]
[JsonDerivedType(typeof(PlaceWallRequest), "C_PlaceWall")]
[JsonDerivedType(typeof(UseItemRequest), "C_UseItem")]
[JsonDerivedType(typeof(DebugSkipRequest), "C_DebugSkip")]
[JsonDerivedType(typeof(DebugSpawnItemRequest), "C_DebugSpawnItem")]
[JsonDerivedType(typeof(WelcomeResponse), "S_Welcome")]
[JsonDerivedType(typeof(WaitingNotice), "S_Waiting")]
[JsonDerivedType(typeof(LobbyNotice), "S_Lobby")]
[JsonDerivedType(typeof(GameStartNotice), "S_GameStart")]
[JsonDerivedType(typeof(StateUpdate), "S_State")]
[JsonDerivedType(typeof(ErrorNotice), "S_Error")]
[JsonDerivedType(typeof(GameOverNotice), "S_GameOver")]
public abstract record Packet;

// 닉네임이 같아도 슬롯을 탈취할 수 없도록 재접속은 비밀 토큰으로 인증한다.
public sealed record LoginRequest(string Name, string? ReconnectToken = null) : Packet;
public sealed record HeartbeatRequest : Packet;
public sealed record DebugSkipRequest : Packet;
public sealed record DebugSpawnItemRequest(ItemKind Item) : Packet;
public sealed record SelectTeamRequest(TeamId Team, int? RoomId = null) : Packet;
public sealed record MoveRequest(Position Target, int PawnId = 0, bool Special = false) : Packet;
public sealed record PlaceWallRequest(Wall Wall) : Packet;
public sealed record UseItemRequest(ItemKind Item, Wall? TargetWall = null) : Packet;
public sealed record WelcomeResponse(int SessionId, string? ReconnectToken = null, bool Reconnected = false, bool ReconnectPending = false) : Packet;
public sealed record WaitingNotice(int WaitingCount) : Packet;
public sealed record LobbyMember(int PlayerId, string Name, TeamId Team);
public sealed record LobbyNotice(int RoomId, List<LobbyMember> Members) : Packet;
public sealed record GameStartNotice(int RoomId, int YourPlayerId, bool DebugActionsEnabled = false) : Packet;
public sealed record StateUpdate(GameSnapshot State) : Packet;
public sealed record ErrorNotice(string Message) : Packet;
public sealed record GameOverNotice(int WinnerId, string Reason) : Packet;
