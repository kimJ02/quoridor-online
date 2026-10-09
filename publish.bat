@echo off
rem Build standalone exe files (no .NET install needed) into the "dist" folder.
rem   dist\Quoridor-Local.exe  : test alone on this PC (server + 4 game windows)
rem   dist\Quoridor-Online.exe : 2 vs 2 with four players (host a room / join a room)
cd /d "%~dp0"
set OPTS=-c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -v q -nologo

if exist dist rmdir /s /q dist
if exist publish-tmp rmdir /s /q publish-tmp
dotnet publish Quoridor.Client %OPTS% -o publish-tmp\online || goto :fail
dotnet publish Quoridor.Local %OPTS% -o publish-tmp\local || goto :fail

mkdir dist
copy /y publish-tmp\online\QuoridorClient.exe dist\Quoridor-Online.exe >nul
copy /y publish-tmp\local\Quoridor-Local.exe dist\Quoridor-Local.exe >nul
rmdir /s /q publish-tmp

echo.
echo Done: %~dp0dist
dir /b dist
pause
exit /b 0

:fail
echo Publish failed.
pause
exit /b 1
