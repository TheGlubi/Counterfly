@echo off
setlocal
pushd "%~dp0"
start "" /wait "%~dp0FlyWireArena.exe" --counter-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --pickup-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --hiding-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --city-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --state-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --trench-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --equipment-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
start "" /wait "%~dp0FlyWireArena.exe" --learning-check
if errorlevel 1 (
 type validation\last-error.txt
 exit /b 1
)
echo Individual learning, credit attribution, checkpoint replay, frozen evaluation and reward caps passed.
echo Flight, ammunition, terrain, projectile, checkpoint and life-boundary checks passed.
echo Trench routing, camera, capture volume, transfer and checkpoint checks passed.
echo Individual controls, pacing and city navigation checks passed.
echo City control rules, camera, clock, map and respawn checks passed.
echo Data structure, neural dynamics, ablation, independence, learning and checkpoint checks passed.
echo Results are in validation\checks.json.
