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
set "LOG=%PROJECT%\Logs\ReleaseBuild.log"
set "GAME=%PROJECT%\Builds\Windows\BreathGame.exe"
set "ARCHIVE=%PROJECT%\Builds\BreathGame-Windows-x64.zip"
type nul > "%LOG%"
if errorlevel 1 goto failed
echo Building BreathGame for Windows x64. First import may take several minutes.
start "" /wait "%EDITOR%" -batchmode -quit -buildTarget Win64 -projectPath "%PROJECT%" -executeMethod Chameleon.EditorTools.WindowsChecks.BuildRelease -logFile "%LOG%"
if not "%ERRORLEVEL%"=="0" goto failed
findstr /L /C:"[BreathGame] Windows release ready" "%LOG%" >nul
if errorlevel 1 goto failed
if not exist "%GAME%" goto failed
if not exist "%ARCHIVE%" goto failed
echo Game package ready at "%ARCHIVE%"
start "" /D "%PROJECT%\Builds\Windows" "%GAME%" -logFile "%PROJECT%\Logs\Release.log"
if errorlevel 1 goto launchFailed
exit /b 0

:failed
echo Build failed. Close the game and the Unity project before retrying.
echo Check the Unity license, Windows build support and "%LOG%".
pause
exit /b 1

:launchFailed
echo Could not start "%GAME%". See "%PROJECT%\Logs\Release.log".
pause
exit /b 1
