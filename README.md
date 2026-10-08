# Quoridor Online (CLI)

C# 콘솔 기반 **1:1 온라인 쿼리도**. 전용 서버(TCP) + 콘솔 클라이언트 구조.

> 현재 단계: 표준 1:1 규칙 + 온라인 대전.
> 4인 모드 / 변형 규칙은 이후 적용 예정.

---

## 실행 환경

- **.NET 10 SDK** — https://dotnet.microsoft.com/download/dotnet/10.0
  (`global.json` 이 정식 버전 SDK 를 쓰도록 고정. 미리 보기 SDK 는 사용하지 않음)
- IDE를 쓸 경우 **Visual Studio 2026** (VS 2022 는 .NET 10 프로젝트를 정식 지원하지 않음)
- Windows 10 이상 콘솔 (cmd / Windows Terminal). 트루컬러(ANSI) 출력 사용.

## 실행 방법

### 가장 쉬운 방법: 최신 exe 내려받기 (.NET 설치 필요 없음)
저장소 오른쪽 **Releases → 최신 빌드 (자동)** 에서 exe 를 내려받아 더블클릭하면 된다.
- [Quoridor-Local.exe 내려받기](https://github.com/kimJ02/quoridor-online/releases/latest/download/Quoridor-Local.exe) — 이 PC 에서 혼자 테스트
- [Quoridor-Online.exe 내려받기](https://github.com/kimJ02/quoridor-online/releases/latest/download/Quoridor-Online.exe) — 두 PC 로 1:1

`main` 에 코드를 올리면 GitHub Actions(`.github/workflows/build-exe.yml`)가 **테스트 → exe 빌드 → Releases 교체**를 자동으로 한다.
(테스트가 하나라도 실패하면 배포하지 않는다. 진행 상황은 저장소의 **Actions** 탭에서 볼 수 있다)

### exe 파일 (설치 없이 실행) — 시연·팀원 배포용
`publish.bat` 을 실행하면 `dist` 폴더에 .NET 설치 없이 실행되는 파일 2개가 만들어진다. (1~2분)

| 파일 | 용도 | 사용법 |
|---|---|---|
| `Quoridor-Local.exe` | 이 PC 에서 혼자 테스트 | 더블클릭 → 서버 창 + 게임 창 2개(Player1, Player2)가 자동으로 열림 |
| `Quoridor-Online.exe` | 두 PC 로 1:1 대전 | 두 사람 모두 더블클릭 → 닉네임 → 한 명은 **1 (방 만들기)**, 다른 한 명은 **2 (방 참가)** 후 방 만든 사람 화면에 나온 주소 입력 |

- 방을 만들 때 Windows 방화벽 창이 뜨면 **허용** (다른 PC 가 접속하려면 필요)
- exe 파일 하나만 다른 PC 로 복사해도 실행된다. 용량이 커서(각 수십 MB) git 에는 올리지 않는다
- 메신저 등으로 받은 exe 는 "Windows의 PC 보호" 창이 뜰 수 있다 → **추가 정보 → 실행**

### Visual Studio
1. `Quoridor.sln` 열기
2. 상단 실행 버튼 옆 드롭다운에서 **`Server + Client`** 선택 → **F5**
3. 두 번째 클라이언트: 솔루션 탐색기에서 `Quoridor.Client` 우클릭 → **디버그 → 새 인스턴스 시작**
4. 클라이언트 창: 닉네임 입력 → `2` (방 참가) → 서버 주소는 Enter (기본값 `127.0.0.1`)

### cmd (bat 파일 더블클릭)
| 파일 | 용도 |
|---|---|
| `play-local.bat` | **이 PC 에서 혼자 테스트** — 한 번 빌드한 뒤 서버 + 클라이언트 2개를 각각 새 창으로 실행 |
| `run-server.bat [포트]` | 서버만 실행 (다른 PC 와 대전할 때 서버 PC 에서) |
| `run-client.bat [주소] [포트] [닉네임]` | 클라이언트만 실행. 인자 없이 실행하면 메뉴(방 만들기 / 방 참가), 인자를 주면 바로 접속 (예: `run-client.bat 192.168.0.10 7777 민준`) |
| `publish.bat` | exe 파일 만들기 (위 표 참고) |

> 처음 받은 직후 `run-*.bat` 여러 개를 **동시에** 실행하면 빌드끼리 충돌해 실패한다.
> 혼자 테스트할 땐 `play-local.bat`, 아니면 서버 창이 완전히 뜬 뒤에 클라이언트를 실행할 것.

### 다른 PC 와 대전
1. 서버를 켜면 화면에 `192.168.x.x:7777` 같은 **접속 주소**가 표시됨
2. 다른 PC 의 클라이언트에서 그 주소 입력
3. 안 될 때
   - 서버 PC 방화벽에서 포트 허용 (관리자 PowerShell):
     `New-NetFirewallRule -DisplayName "Quoridor Server" -Direction Inbound -Protocol TCP -LocalPort 7777 -Action Allow`
   - 학교/카페 Wi-Fi 는 기기 간 통신이 막혀 있는 경우가 많음 → **휴대폰 핫스팟** 또는 Tailscale/ZeroTier 사용
   - 접속 확인: `Test-NetConnection <서버IP> -Port 7777` → `TcpTestSucceeded : True`

### 빌드 오류 MSB3027 / MSB3021 ("다른 프로세스에서 사용 중")
게임(서버/클라이언트) 창을 켜 둔 채 코드를 고치고 다시 빌드하면 발생한다.
**열려 있는 게임 창을 모두 닫고** 다시 빌드하면 된다.

## 조작법

| 입력 | 동작 |
|---|---|
| `e4` | e4 칸으로 이동 (보드의 반투명한 칸이 이동 가능 위치) |
| `e3h` | e3 기준 **가로벽** — e3, f3 의 아래쪽을 막음 (`e3 h` 처럼 띄어 써도 됨) |
| `e3v` | e3 기준 **세로벽** — e3, e4 의 오른쪽을 막음 |
| `help` / `quit` | 도움말 / 종료 |

**벽 기준**: 벽은 항상 두 칸 길이이고, **기준 칸의 오른쪽 아래 모서리**가 벽의 중심이다.
그래서 `e3h` 와 `e3v` 는 중심이 같아 십자(+)가 되므로 함께 놓을 수 없고,
`e3h` 와 `f3h` 는 f3 아래에서 반 칸 겹쳐서 안 된다 (`e3h` 와 `g3h` 는 가능). 게임 안에서 `help` 로 그림을 볼 수 있다.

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
├─ Quoridor.Client      콘솔 클라이언트
│  ├─ ClientApp.cs      시작 흐름: 메뉴(방 만들기 = 클라이언트 안에서 서버 실행 / 방 참가)
│  ├─ Net/OnlineGame.cs 서버 수신·입력·하트비트를 이벤트 큐(Channel)로 모아 메인 루프에서 처리
│  └─ UI/
│     ├─ Renderer.cs        화면 단위 출력 (시작·대기·게임·승패·연결 오류)
│     ├─ BoardRenderer.cs   보드 그리기
│     ├─ SidePanel.cs       오른쪽 정보 패널
│     ├─ HelpScreen.cs      도움말 화면
│     ├─ Logo.cs / Widgets.cs  로고, 공용 부품(키캡·구분선·오류 표시)
│     ├─ Canvas.cs / Ansi.cs / Theme.cs  문자+색 버퍼, ANSI 색 출력, 색상표
│     └─ CommandParser.cs   입력 명령어 해석
├─ Quoridor.Local       혼자 테스트용 exe (이 창은 서버, 게임 창 2개를 자동으로 띄움)
└─ Quoridor.Tests       자동 테스트 (xUnit)
```

**처음 코드를 읽는다면** 이 순서를 추천:
`Shared/Core/Game.cs`(규칙) → `Shared/Net/Packets.cs`(주고받는 데이터) →
`Server/GameRoom.cs`(서버가 요청을 처리하는 곳) → `Client/Net/OnlineGame.cs`(클라이언트 흐름)

## 서버 설계 요약

- **Authoritative Server**: 클라이언트는 요청만 보내고, 차례/규칙 검사와 적용은 서버가 함. 결과(전체 상태)를 양쪽에 전송.
- **비동기 I/O**: 접속자마다 스레드를 만들지 않고 `async/await` (Windows 에서는 IOCP) 사용.
- **동시성**: 방마다 `SemaphoreSlim` 으로 작업(시작·요청·연결 끊김)을 하나씩 처리. 상태 변경과 전송을 한 묶음으로 처리하므로 참가자는 항상 일어난 순서대로 패킷을 받는다. 소켓 쓰기도 `SemaphoreSlim` 으로 직렬화.
- **비동기 로그**: 로그는 큐에 넣고 전용 스레드가 출력. 서버 창을 마우스로 클릭해 콘솔 출력이 멈춰도(Windows 콘솔 빠른 편집 모드) 게임 처리는 멈추지 않는다.
- **닉네임 중복**: 같은 방에 같은 닉네임이 있으면 뒤 사람에게 `(2)` 를 붙여 구분.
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

## 자동 테스트

**코드를 고친 뒤에는 꼭 테스트를 돌릴 것.** 규칙이나 통신을 망가뜨리면 어떤 항목이 깨졌는지 바로 알려준다.

- Visual Studio: **테스트 → 모든 테스트 실행** (Ctrl+R, A)
- cmd: `dotnet test`

| 파일 | 확인하는 것 |
|---|---|
| `BoardTests` | 가로/세로벽이 막는 범위, 목표까지 길 찾기 |
| `MoveRuleTests` | 기본 이동, 벽, 점프, 대각선(벽/보드 끝), 승리, 종료 후 행동 금지 |
| `WallRuleTests` | 벽 개수, 겹침, 십자 교차, 보드 밖, 조작된 방향 값, 길 완전 차단 금지 |
| `SnapshotTests` | 서버 → 클라이언트 상태 복원 |
| `CommandParserTests` | 입력 명령어 해석 (`e4`, `e3h`, `e3 h`, `wall e3 v`, 잘못된 입력) |
| `PacketStreamTests` | 실제 TCP 위에서 패킷 경계·한글·비정상 길이·연결 끊김 |
| `ServerTests` | 실제 서버를 띄워 매칭, 차례 검사, 상태 전달, 규칙 위반 거절, 연결 끊김 승리, 닉네임 중복, 잘못된 패킷 후에도 정상 동작 |

테스트 코드는 `P("e5")`, `W("e3h")` 처럼 게임 표기법으로 쓴다 (`TestHelper.cs`).
규칙을 바꾸거나 4인 모드를 만들 때는 **테스트를 먼저 추가/수정**하고 코드를 고치면 안전하다.

수동으로 확인한 것: 15초 무응답 시 서버가 연결 종료 (자동 테스트에 넣으면 15초가 걸려서 제외).
**다른 PC 간 접속은 아직 실제로 테스트하지 않음.**

## TODO

- [ ] 다른 PC 간 접속 테스트
- [ ] 4인 모드 (`Matchmaker(playersPerRoom: 4)` + 4인 배치/규칙)
- [ ] 변형 규칙 (팀 차별점)
- [ ] 재대결 / 재접속
- [ ] (선택) 바이너리 직렬화, 델타 동기화
