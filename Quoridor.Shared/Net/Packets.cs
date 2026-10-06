using System.Text.Json.Serialization;
using Quoridor.Core;

namespace Quoridor.Net;

/// <summary>
/// 모든 패킷의 기반 타입. JSON 으로 직렬화될 때 "type" 필드로 종류를 구분한다.
///   C_ : 클라이언트 → 서버
///   S_ : 서버 → 클라이언트
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
// 클라이언트 → 서버
[JsonDerivedType(typeof(LoginRequest), "C_Login")]
[JsonDerivedType(typeof(HeartbeatRequest), "C_Heartbeat")]
[JsonDerivedType(typeof(MoveRequest), "C_Move")]
[JsonDerivedType(typeof(PlaceWallRequest), "C_PlaceWall")]
// 서버 → 클라이언트
[JsonDerivedType(typeof(WelcomeResponse), "S_Welcome")]
[JsonDerivedType(typeof(WaitingNotice), "S_Waiting")]
[JsonDerivedType(typeof(GameStartNotice), "S_GameStart")]
[JsonDerivedType(typeof(StateUpdate), "S_State")]
[JsonDerivedType(typeof(ErrorNotice), "S_Error")]
[JsonDerivedType(typeof(GameOverNotice), "S_GameOver")]
public abstract record Packet;

// ---------------- 클라이언트 → 서버 ----------------

/// <summary>접속 직후 닉네임 등록 + 매칭 요청</summary>
public sealed record LoginRequest(string Name) : Packet;

/// <summary>연결 유지 확인</summary>
public sealed record HeartbeatRequest : Packet;

/// <summary>말 이동</summary>
public sealed record MoveRequest(Position Target) : Packet;

/// <summary>벽 설치</summary>
public sealed record PlaceWallRequest(Wall Wall) : Packet;

// ---------------- 서버 → 클라이언트 ----------------

/// <summary>로그인 성공. 서버가 부여한 세션 번호</summary>
public sealed record WelcomeResponse(int SessionId) : Packet;

/// <summary>매칭 대기 중</summary>
public sealed record WaitingNotice(int WaitingCount) : Packet;

/// <summary>매칭 완료, 게임 시작. YourPlayerId 로 자신의 말을 구분한다.</summary>
public sealed record GameStartNotice(int RoomId, int YourPlayerId) : Packet;

/// <summary>게임 상태 전체 (행동이 처리될 때마다 전송)</summary>
public sealed record StateUpdate(GameSnapshot State) : Packet;

/// <summary>요청이 거절됨 (규칙 위반, 차례 아님 등)</summary>
public sealed record ErrorNotice(string Message) : Packet;

/// <summary>게임 종료</summary>
public sealed record GameOverNotice(int WinnerId, string Reason) : Packet;
