@echo off
rem Local test on this PC: build once, then open server + 2 clients in separate windows.
rem (Running several "dotnet run" at the same time makes the builds collide.)
cd /d "%~dp0"
dotnet build Quoridor.sln -v q -nologo || (pause & exit /b 1)

start "QUORIDOR SERVER" dotnet Quoridor.Server\bin\Debug\net10.0\QuoridorServer.dll
timeout /t 1 /nobreak >nul
start "QUORIDOR Player1" dotnet Quoridor.Client\bin\Debug\net10.0\QuoridorClient.dll 127.0.0.1 7777 Player1
start "QUORIDOR Player2" dotnet Quoridor.Client\bin\Debug\net10.0\QuoridorClient.dll 127.0.0.1 7777 Player2
