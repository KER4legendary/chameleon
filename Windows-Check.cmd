@echo off
setlocal EnableExtensions DisableDelayedExpansion
for %%P in ("%~dp0.") do set "PROJECT=%%~fP"
set "EDITOR=%ProgramFiles%\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe"
if /i "%~nx1"=="Unity.exe" set "EDITOR=%~f1"
if not exist "%EDITOR%" (
    echo Unity 6000.7.1f1 not found. Drag the matching Unity.exe onto this file.
    pause
    exit /b 1
)
if not exist "%PROJECT%\Logs" mkdir "%PROJECT%\Logs"
echo Checking Camp and running practice in Play Mode...
start "" /wait "%EDITOR%" -batchmode -buildTarget Win64 -projectPath "%PROJECT%" -executeMethod Chameleon.EditorTools.WindowsChecks.Practice -breathCheck practice -logFile "%PROJECT%\Logs\Practice.log"
if errorlevel 1 goto failed
findstr /L /C:"[MatchSmoke] PASS" "%PROJECT%\Logs\Practice.log" >nul
if errorlevel 1 goto failed
echo Checking two Windows players on 127.0.0.1 and building the release...
start "" /wait "%EDITOR%" -batchmode -quit -buildTarget Win64 -projectPath "%PROJECT%" -executeMethod Chameleon.EditorTools.WindowsChecks.BuildAndCheck -logFile "%PROJECT%\Logs\Windows.log"
if errorlevel 1 goto failed
if not exist "%PROJECT%\Builds\Windows\BreathGame.exe" goto failed
echo Starting the regular Windows build for manual checks.
start "" "%PROJECT%\Builds\Windows\BreathGame.exe" -logFile "%PROJECT%\Logs\Release.log"
if errorlevel 1 goto failed
exit /b 0

:failed
echo Check failed. See "%PROJECT%\Logs" and "Logs\Match".
pause
exit /b 1
