@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0"
if not exist "ProjectSettings\ProjectVersion.txt" goto noProject
for /f "tokens=2" %%V in ('findstr /b "m_EditorVersion:" ProjectSettings\ProjectVersion.txt') do set "VERSION=%%V"
set "EDITOR=%ProgramFiles%\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe"
if /i "%~nx1"=="Unity.exe" set "EDITOR=%~f1"
if not exist "%EDITOR%" goto noEditor
if not exist Builds mkdir Builds
set "BETA_ZIP=Builds\Chameleon-beta-test-win-x64.zip"
set "BETA_LOG=%CD%\Builds\Windows-beta.log"
set "BETA_REV="
if exist "BetaRevision.txt" set /p BETA_REV=<BetaRevision.txt
if exist ".git" call :gitRevision
echo Building Chameleon for Windows x64 with Unity %VERSION%.
echo This will publish the verified ZIP to KER4legendary/chameleon if GitHub CLI is signed in.
echo Log: "%BETA_LOG%"
start "" /wait "%EDITOR%" -batchmode -quit -projectPath "%CD%" -buildTarget Win64 -executeMethod Chameleon.EditorTools.WindowsBeta.Build -logFile "%BETA_LOG%"
if errorlevel 1 goto failed
if not exist "%BETA_ZIP%" goto failed
findstr /l /c:"[Chameleon] Windows x64 beta ready at" "%BETA_LOG%" >nul || goto failed
echo Game package ready: "%CD%\%BETA_ZIP%"
if not defined BETA_REV goto manual
where gh.exe >nul 2>nul || goto manual
set "GH_HOST=github.com"
set "GH_PROMPT_DISABLED=1"
powershell.exe -NoProfile -Command ^
  "$ErrorActionPreference = 'Stop'; $repo = 'KER4legendary/chameleon'; $tag = 'beta-test';" ^
  "$zip = Get-Item -LiteralPath $env:BETA_ZIP; $sha = 'sha256:' + (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash;" ^
  "function Get-BetaDraft { $list = gh.exe api ('repos/' + $repo + '/releases') | ConvertFrom-Json;" ^
  "  $found = @($list | Where-Object { $_.tag_name -eq $tag -and $_.draft -and $_.name -eq 'beta test' });" ^
  "  if ($found.Count -ne 1 -or $env:BETA_REV -notmatch '^[0-9a-f]{40}$' -or $found[0].target_commitish -ne $env:BETA_REV) { throw 'No matching beta draft for this revision.' }; return $found[0] };" ^
  "$draft = Get-BetaDraft; if ($draft.assets.Count -eq 0) { gh.exe release upload $tag $zip.FullName --repo $repo; if ($LASTEXITCODE -ne 0) { throw 'Upload failed.' } };" ^
  "$check = Get-BetaDraft; $asset = $check.assets[0];" ^
  "if ($draft.id -ne $check.id -or $check.assets.Count -ne 1 -or $asset.state -ne 'uploaded' -or $asset.name -ne $zip.Name -or $asset.size -ne $zip.Length -or $asset.digest -ne $sha) { throw 'Asset verification failed. Draft left unchanged.' };" ^
  "gh.exe api --method PATCH ('repos/' + $repo + '/releases/' + $check.id) -F draft=false -F prerelease=true -f make_latest=false --jq .html_url; exit $LASTEXITCODE"
if errorlevel 1 goto manual
echo Published beta test.
pause
exit /b 0

:gitRevision
set "BETA_REV="
git status --porcelain -- Assets Packages ProjectSettings >"Builds\beta-status.txt"
if errorlevel 1 exit /b 0
for %%F in ("Builds\beta-status.txt") do if not "%%~zF"=="0" exit /b 0
for /f %%H in ('git rev-parse HEAD') do set "BETA_REV=%%H"
exit /b 0

:manual
echo The game was built but automatic publication was not confirmed.
echo Upload the selected ZIP to the beta test draft or send the ZIP back in chat.
echo https://github.com/KER4legendary/chameleon/releases
explorer.exe /select,"%CD%\%BETA_ZIP%"
pause
exit /b 2

:failed
echo Build failed. Close other Unity instances of this project and inspect "%BETA_LOG%".
pause
exit /b 1

:noEditor
echo Cannot find Unity %VERSION%. Install it via Unity Hub or drag Unity.exe onto this launcher.
pause
exit /b 1

:noProject
echo Extract the complete project before running this launcher.
pause
exit /b 1
