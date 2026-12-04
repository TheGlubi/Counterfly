@echo off
setlocal
pushd "%~dp0"
where py >nul 2>nul || (echo Install Python 3.10 or newer with the Windows py launcher. & pause & exit /b 1)
if "%~1"=="" (
 py -3 src\prepare.py --download
) else (
 py -3 src\prepare.py --source "%~1"
)
if errorlevel 1 pause
