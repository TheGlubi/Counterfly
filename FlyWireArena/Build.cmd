@echo off
setlocal
pushd "%~dp0"
set "COMPILER=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%COMPILER%" (
 echo Enable Windows .NET Framework 4.x and try again.
 exit /b 1
)
"%COMPILER%" /nologo /utf8output /codepage:65001 /optimize+ /platform:x64 /target:winexe /main:FlyWireArena.Program /win32manifest:src\app.manifest /out:FlyWireArena.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\*.cs
if errorlevel 1 exit /b %errorlevel%
rem Counterfly Sim: the same sources as a console program that trains without the game window.
"%COMPILER%" /nologo /utf8output /codepage:65001 /optimize+ /platform:x64 /target:exe /main:FlyWireArena.SimTrainer /out:CounterflySim.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\*.cs
exit /b %errorlevel%
