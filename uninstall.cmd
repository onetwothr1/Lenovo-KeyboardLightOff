@echo off
if not exist "%~dp0uninstall.ps1" (
  echo Extract the whole zip file first, then run this again.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1"
