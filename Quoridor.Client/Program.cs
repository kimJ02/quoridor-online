using Quoridor.Client;

// 인자 없이 실행하면 메뉴(방 만들기 / 방 참가), 인자가 있으면 바로 접속:
//   QuoridorClient <주소> [포트] [닉네임]
await ClientApp.RunAsync(args);
