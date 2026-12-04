@echo off
setlocal
pushd "%~dp0"
set "COUNTERFLY_PYTHON=py -3"
py -3 -c "import sys; sys.exit(sys.version_info < (3, 10))" >nul 2>nul
if errorlevel 1 (
    set "COUNTERFLY_PYTHON=python"
    python -c "import sys; sys.exit(sys.version_info < (3, 10))" >nul 2>nul
    if errorlevel 1 (
        echo Install Python 3.10 or later and add it to PATH.
        popd
        exit /b 1
    )
)
call Build.cmd
if errorlevel 1 goto :failed
%COUNTERFLY_PYTHON% src\import_counter_map.py "..\de_dust2_c2\cstrike\maps\de_dust2_cs2.bsp" maps
if errorlevel 1 goto :failed
%COUNTERFLY_PYTHON% src\import_fly_model.py "..\models\fly_lowpoly" "data\fly-model\fly.mesh"
if errorlevel 1 goto :failed
rem Optional weapon models: downloaded with src\fetch_weapons.py (needs a Sketchfab API token).
if exist "data\weapons\source\*.glb" %COUNTERFLY_PYTHON% src\import_weapons.py "data\weapons\source" "data\weapons\weapons.mesh"
if errorlevel 1 goto :failed
start "" /wait "%CD%\FlyWireArena.exe" --build-counter-routes
if errorlevel 1 (
    if exist validation\last-error.txt type validation\last-error.txt
    goto :failed
)
if not exist data\graph.bin goto :prepareData
if not exist data\manifest.json goto :prepareData
goto :launchShortcut

:prepareData
%COUNTERFLY_PYTHON% src\prepare.py --download
if errorlevel 1 goto :failed

:launchShortcut
powershell.exe -NoProfile -Command "$path=(Get-Location).Path; $shell=New-Object -ComObject WScript.Shell; $link=$shell.CreateShortcut((Join-Path $path 'Play Bomb Defusal.lnk')); $link.TargetPath=Join-Path $path 'FlyWireArena.exe'; $link.Arguments='--counterfly --watch'; $link.WorkingDirectory=$path; $link.Save()"
if errorlevel 1 goto :failed
echo Setup is ready. Open "Play Bomb Defusal" in this folder.
popd
exit /b 0

:failed
popd
exit /b 1
