@echo off
setlocal
pushd "%~dp0"
if not exist FlyWireArena.exe call Build.cmd
if not exist FlyWireArena.exe (
 pause
 exit /b 1
)
start "" "%~dp0FlyWireArena.exe" --trenches
