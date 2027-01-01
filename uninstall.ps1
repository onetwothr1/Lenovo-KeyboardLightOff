# Removes the scheduled task and the program.
param([switch]$NoPause)
$ErrorActionPreference = 'Stop'

# Ask for administrator rights and continue in a new window.
$me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    try { Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`"" }
    catch { Write-Host 'Administrator rights are needed. Nothing was changed.'; Start-Sleep 4 }
    exit
}

$name = 'KeyboardLightOff'
$target = Join-Path $env:ProgramFiles $name
$exe = Join-Path $target "$name.exe"
$log = Join-Path $target 'log.txt'
function Stop-Running {
    Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
    Get-Process $name -ErrorAction SilentlyContinue | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
}

$code = 0
try {
    Stop-Running
    if (Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue) { Unregister-ScheduledTask -TaskName $name -Confirm:$false }
    foreach ($f in $exe, (Join-Path $target "$name.new.exe"), $log) { if (Test-Path $f) { Remove-Item $f } }
    # Only removed when nothing else is inside.
    if ((Test-Path $target) -and -not (Get-ChildItem $target -Force)) { Remove-Item $target }
    Write-Host 'Removed.'
} catch {
    $code = 1
    Write-Host "Failed: $_"
}
if (-not $NoPause) { Write-Host ''; Read-Host 'Press Enter to close' | Out-Null }
exit $code
