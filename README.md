# Quoridor Online

C# / .NET 10 콘솔 기반 4인 온라인 2vs2 쿼리도입니다. (서버 권한형 TCP 서버 + 콘솔 클라이언트)

## 바로 실행하기 (.NET 설치 필요 없음)

저장소 오른쪽 **Releases → 최신 빌드 (자동)** 에서 exe 를 내려받아 더블클릭합니다.

- [Quoridor-Local.exe 내려받기](https://github.com/kimJ02/quoridor-online/releases/latest/download/Quoridor-Local.exe) — 이 PC 에서 혼자 테스트 (서버 창 + 게임 창 4개 자동 실행)
- [Quoridor-Online.exe 내려받기](https://github.com/kimJ02/quoridor-online/releases/latest/download/Quoridor-Online.exe) — 4명이 각자 PC 에서 2vs2

`main` 에 코드를 올리면 GitHub Actions(`.github/workflows/build-exe.yml`)가 **테스트 → exe 빌드 → Releases 교체**를 자동으로 합니다. 테스트가 하나라도 실패하면 배포하지 않습니다.

### 4명이 온라인으로 하기 (`Quoridor-Online.exe`)

1. 한 명: 닉네임 → `1` (방 만들기). 화면에 나온 **주소**를 나머지에게 알려 줍니다. 방화벽 창이 뜨면 **허용**.
2. 나머지: 닉네임 → `2` (방 참가) → 방 만든 사람의 주소 입력
3. 네 명 모두 같은 방 번호로 팀을 고릅니다: `팀 1 7` (1팀, 7번 방) / `팀 2 7` (2팀, 7번 방)
   - 없는 방 번호면 그 번호로 새로 만들어지므로, 아무 번호나 미리 정해 두면 됩니다
   - 게임 시작 전에는 `팀` 명령을 다시 입력해 팀·방을 바꿀 수 있습니다
4. 1팀 2명 + 2팀 2명이 모이면 자동으로 시작합니다.

### 다른 PC 와 연결이 안 될 때

- 같은 Wi-Fi 또는 **휴대폰 핫스팟**에 연결합니다. 학교·카페 Wi-Fi 는 기기끼리 통신을 막는 경우가 많습니다.
- 접속 확인 (참가하는 PC 의 PowerShell): `Test-NetConnection <방 만든 PC 주소> -Port 7777` → `TcpTestSucceeded : True`
- 방화벽 허용을 놓쳤다면 방 만든 PC 의 관리자 PowerShell:
  `New-NetFirewallRule -DisplayName "Quoridor Server" -Direction Inbound -Protocol TCP -LocalPort 7777 -Action Allow`
- "Windows의 PC 보호" 창이 뜨면 **추가 정보 → 실행**

## 개발

- 필요: .NET 10 SDK, (IDE) Visual Studio 2026
- `play-local.bat`: 빌드 후 서버(개발 명령 허용) + 게임 창 4개 실행
- `run-server.bat [포트] [--no-debug]`: 전용 서버만 실행 (개발용 명령은 기본 허용, `--no-debug` 로 끔) / `run-client.bat [주소] [포트] [닉네임] [A|B] [방번호]`
- `publish.bat`: exe 를 `dist` 폴더에 직접 만들기
- 자동 테스트: `dotnet test` (Visual Studio: 테스트 → 모든 테스트 실행)
- 게임 창을 켜 둔 채 코드를 고치고 빌드하면 MSB3027 오류가 납니다 → 게임 창을 모두 닫고 다시 빌드

## 문서

- [최종 구현 결과](Docs/FinalResult.md): 현재 게임 규칙, 조작법, 실행 방법, 구현 구조와 검증 결과를 정리한 기준 문서입니다.
- [기본 명세서](Docs/NewRule.md): 구현의 출발점이 된 원본 규칙서입니다.
