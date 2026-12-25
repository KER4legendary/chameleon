@echo off
setlocal EnableExtensions DisableDelayedExpansion
rem Open this Unity project without saving the Editor log. The Unity Console still works.
rem Place this launcher next to Assets, Packages and ProjectSettings.
set "PROJECT=%USERPROFILE%\Desktop\chameleon"
if exist "%~dp0ProjectSettings\ProjectVersion.txt" for %%P in ("%~dp0.") do set "PROJECT=%%~fP"
if not exist "%PROJECT%\Assets\" goto noProject
if not exist "%PROJECT%\ProjectSettings\ProjectVersion.txt" goto noProject

set "VERSION="
for /f "usebackq tokens=1,2" %%A in ("%PROJECT%\ProjectSettings\ProjectVersion.txt") do if "%%A"=="m_EditorVersion:" set "VERSION=%%B"
if not defined VERSION goto noProject
set "EDITOR=%ProgramFiles%\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe"
rem For a custom Unity Hub install, drag the correct Unity.exe onto this launcher.
if /i "%~nx1"=="Unity.exe" set "EDITOR=%~f1"
if not exist "%EDITOR%" goto noEditor

rem A single dash sends Unity's Editor log to stdout. Discard stdout and stderr.
start "" /b "%EDITOR%" -projectPath "%PROJECT%" -logFile - 1>nul 2>&1
if errorlevel 1 goto failed
exit /b 0

:noProject
echo Place this file in the Unity project folder, next to Assets and ProjectSettings.
pause
exit /b 1

:noEditor
echo Cannot find Unity %VERSION% at "%EDITOR%".
echo Drag the matching Unity.exe onto this file to launch from a custom installation.
pause
exit /b 1

:failed
echo Could not launch Unity. Check the Editor path and close any open copy of the project.
pause
exit /b 1
