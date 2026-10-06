@echo off
rem Quoridor server  (usage: run-server.bat [port])
cd /d "%~dp0"
dotnet run --project Quoridor.Server -- %*
pause
