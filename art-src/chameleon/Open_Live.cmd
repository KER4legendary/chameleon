@echo off
setlocal
set "BLENDER=C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe"
if not exist "%BLENDER%" (
    echo Blender was not found at "%BLENDER%".
    pause
    exit /b 1
)
for %%f in (chameleon.py chameleon.blend chameleon.fbx chameleon_smooth.fbx live.py) do (
    if not exist "%~dp0%%f" (
        echo Extract all files from the ZIP before starting Open_Live.cmd.
        pause
        exit /b 1
    )
)
start "" "%BLENDER%" --factory-startup --python "%~dp0live.py" -- --chameleon-live
