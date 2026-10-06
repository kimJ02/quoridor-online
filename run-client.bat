@echo off
rem Quoridor client  (usage: run-client.bat [host] [port] [name])
cd /d "%~dp0"
dotnet run --project Quoridor.Client -- %*
