# Quoridor Online (CLI)

C# 콘솔 기반 **1:1 온라인 쿼리도**. 전용 서버(TCP) + 콘솔 클라이언트 구조.

> 현재 단계: 표준 1:1 규칙 + 온라인 대전.
> 4인 모드 / 변형 규칙은 이후 적용 예정.

---

## 실행 환경

- **.NET 10 SDK** — https://dotnet.microsoft.com/download/dotnet/10.0
- IDE를 쓸 경우 **Visual Studio 2026** (VS 2022 는 .NET 10 프로젝트를 정식 지원하지 않음)
- Windows 10 이상 콘솔 (cmd / Windows Terminal). 트루컬러(ANSI) 출력 사용.

## 실행 방법

### Visual Studio
1. `Quoridor.sln` 열기
2. 상단 실행 버튼 옆 드롭다운에서 **`Server + Client`** 선택 → **F5**
3. 두 번째 클라이언트: 솔루션 탐색기에서 `Quoridor.Client` 우클릭 → **디버그 → 새 인스턴스 시작**
4. 클라이언트에서 서버 주소/포트는 Enter(기본값 `127.0.0.1:7777`)

### cmd
```
run-server.bat              (서버, 포트 지정: run-server.bat 8000)
run-client.bat              (클라이언트, 2개 실행)
run-client.bat 127.0.0.1 7777 닉네임   (입력 없이 바로 접속)
```

### 다른 PC 와 대전
1. 서버를 켜면 화면에 `192.168.x.x:7777` 같은 **접속 주소**가 표시됨
2. 다른 PC 의 클라이언트에서 그 주소 입력
3. 안 될 때
   - 서버 PC 방화벽에서 포트 허용 (관리자 PowerShell):
     `New-NetFirewallRule -DisplayName "Quoridor Server" -Direction Inbound -Protocol TCP -LocalPort 7777 -Action Allow`
   - 학교/카페 Wi-Fi 는 기기 간 통신이 막혀 있는 경우가 많음 → **휴대폰 핫스팟** 또는 Tailscale/ZeroTier 사용
   - 접속 확인: `Test-NetConnection <서버IP> -Port 7777` → `TcpTestSucceeded : True`

## 조작법

| 입력 | 동작 |
|---|---|
| `e4` | e4 칸으로 이동 (보드의 반투명한 칸이 이동 가능 위치) |
| `e3h` | e3 기준 **가로벽** — e3, f3 의 아래쪽을 막음 |
| `e3v` | e3 기준 **세로벽** — e3, e4 의 오른쪽을 막음 |
| `help` / `quit` | 도움말 / 종료 |

자기 색으로 칠해진 보드 테두리에 먼저 도착하면 승리.

---

## 프로젝트 구조

```
Quoridor.sln
├─ Quoridor.Shared      서버/클라이언트 공용
│  ├─ Core/             게임 규칙 (보드, 벽, 이동/점프, 경로 검사, 스냅샷)
│  └─ Net/              패킷 정의, 길이-프리픽스 패킷 스트림, 프로토콜 상수
├─ Quoridor.Server      전용 서버
│  ├─ GameServer.cs     TcpListener, 접속 수락, 하트비트 타임아웃 감시
│  ├─ ClientSession.cs  접속자 1명의 수신 루프 / 패킷 처리 / 송신
│  ├─ Matchmaker.cs     대기열 → 2명이 모이면 방 생성
│  ├─ GameRoom.cs       게임 1판. 서버가 상태 원본을 갖고 규칙 판정(Authoritative)
│  └─ Log.cs            컬러 로그
└─ Quoridor.Client      콘솔 클라이언트
   ├─ Net/OnlineGame.cs 서버 수신·입력·하트비트를 이벤트 큐(Channel)로 모아 메인 루프에서 처리
   └─ UI/               렌더러(보드/패널/화면), 명령어 파서, 색상 테마
```

## 서버 설계 요약

- **Authoritative Server**: 클라이언트는 요청만 보내고, 차례/규칙 검사와 적용은 서버가 함. 결과(전체 상태)를 양쪽에 전송.
- **비동기 I/O**: 접속자마다 스레드를 만들지 않고 `async/await` (Windows 에서는 IOCP) 사용.
- **동시성**: 게임 상태 변경은 `lock` 안에서 짧게, 네트워크 전송은 lock 밖에서. 소켓 쓰기는 `SemaphoreSlim` 으로 직렬화.
- **패킷 프레이밍**: `[4바이트 길이(빅엔디언)][UTF-8 JSON 본문]`. 최대 64KB.
- **하트비트**: 클라이언트가 5초마다 전송, 서버는 15초간 패킷이 없으면 연결 종료.
- **연결 끊김**: 게임 중 한쪽이 끊기면 남은 플레이어 승리 처리.

### 패킷 목록

| 방향 | type | 내용 |
|---|---|---|
| C→S | `C_Login` | 닉네임 등록 + 매칭 요청 |
| C→S | `C_Heartbeat` | 연결 유지 |
| C→S | `C_Move` | 말 이동 (`Target`) |
| C→S | `C_PlaceWall` | 벽 설치 (`Wall`) |
| S→C | `S_Welcome` | 로그인 성공 (세션 번호) |
| S→C | `S_Waiting` | 매칭 대기 중 |
| S→C | `S_GameStart` | 게임 시작 (방 번호, 내 플레이어 번호) |
| S→C | `S_State` | 게임 전체 상태 |
| S→C | `S_Error` | 요청 거절 사유 |
| S→C | `S_GameOver` | 승자, 종료 사유 |

## 테스트된 항목

로컬(같은 PC)에서 서버 + 클라이언트 2개로 검증:
매칭 / 선후공 배정 / 차례 아닐 때 거절 / 불법 이동·겹치는 벽 거절 / 정상 이동·벽 반영 /
게임 중 연결 끊김 → 상대 승리 / 15초 무응답 시 연결 종료.

**다른 PC 간 접속은 아직 실제로 테스트하지 않음.**

## TODO

- [ ] 다른 PC 간 접속 테스트
- [ ] 4인 모드 (`Matchmaker(playersPerRoom: 4)` + 4인 배치/규칙)
- [ ] 변형 규칙 (팀 차별점)
- [ ] 재대결 / 재접속
- [ ] (선택) 바이너리 직렬화, 델타 동기화
