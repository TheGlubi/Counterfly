@echo off
setlocal
pushd "%~dp0"
set "COMPILER=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%COMPILER%" (
 echo Enable Windows .NET Framework 4.x and try again.
 exit /b 1
)
"%COMPILER%" /nologo /utf8output /codepage:65001 /optimize+ /platform:x64 /target:winexe /win32manifest:src\app.manifest /out:FlyWireArena.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\*.cs
exit /b %errorlevel%
