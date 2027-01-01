@echo off
setlocal
set "OUT=%TEMP%\KeyboardLightOff.Tests.exe"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /main:Tests "/out:%OUT%" "%~dp0Tests.cs" "%~dp0..\KeyboardLightOff.cs" || exit /b 1
"%OUT%" %*
