@echo off
rem Build once and open one server and four interactive team clients.
cd /d "%~dp0"
dotnet build Quoridor.sln -v q -nologo || (pause & exit /b 1)

start "QUORIDOR SERVER" dotnet Quoridor.Server\bin\Debug\net10.0\QuoridorServer.dll 7777 --debug
timeout /t 1 /nobreak >nul
start "QUORIDOR A1" dotnet Quoridor.Client\bin\Debug\net10.0\QuoridorClient.dll 127.0.0.1 7777 A1 A
start "QUORIDOR B1" dotnet Quoridor.Client\bin\Debug\net10.0\QuoridorClient.dll 127.0.0.1 7777 B1 B
start "QUORIDOR A2" dotnet Quoridor.Client\bin\Debug\net10.0\QuoridorClient.dll 127.0.0.1 7777 A2 A
start "QUORIDOR B2" dotnet Quoridor.Client\bin\Debug\net10.0\QuoridorClient.dll 127.0.0.1 7777 B2 B
