@echo off
rem Counterfly Sim: trains the Bomb Defusal flies without the game window, as fast as this PC allows.
rem   Train Counterfly.cmd             curriculum, short-match gate, then 3 full matches
rem   Train Counterfly.cmd train 5     the same with 5 full matches
rem   Train Counterfly.cmd resume      continue after Ctrl+C
rem   Train Counterfly.cmd status / evaluate / install / bench / help
setlocal
pushd "%~dp0"
if not exist CounterflySim.exe call Build.cmd
if not exist CounterflySim.exe (
 pause
 exit /b 1
)
CounterflySim.exe %*
set "CODE=%errorlevel%"
if "%~1"=="" pause
popd
exit /b %CODE%
