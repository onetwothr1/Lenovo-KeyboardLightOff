# Builds the program from source into Program Files and runs it at every start of the PC.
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
    # The C# compiler that comes with Windows, so no ready-made exe has to be trusted.
    $csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (-not (Test-Path $csc)) { throw '.NET Framework 4 compiler not found' }
    $isNew = -not (Test-Path $target)
    New-Item -ItemType Directory -Force $target | Out-Null
    $new = Join-Path $target "$name.new.exe"
    & $csc /nologo /codepage:65001 /target:winexe /optimize+ "/out:$new" (Join-Path $PSScriptRoot "$name.cs")
    if ($LASTEXITCODE -ne 0) { throw 'build failed' }

    # Read-only check before anything is installed.
    $check = Start-Process $new -ArgumentList '--check' -Wait -PassThru
    $pc = Get-CimInstance Win32_ComputerSystem
    Write-Host "$($pc.Manufacturer) $($pc.SystemFamily) ($($pc.Model))"
    Get-Content $log -Encoding UTF8 -Tail 1 | Write-Host
    if ($check.ExitCode -ne 0) {
        Remove-Item $new
        if ($isNew) { Remove-Item $log; Remove-Item $target }
        Write-Host 'This laptop is not supported. Nothing was installed. Please report the two lines above.'
        $code = 2
    } else {
        Stop-Running
        Move-Item -Force $new $exe

        # Startup triggers can be skipped by Windows Fast Startup, so the Kernel-Boot 27
        # event is used too: it is logged on full boot, Fast Startup and hibernate resume.
        $ev = New-CimInstance -ClientOnly -CimClass (Get-CimClass -Namespace root/Microsoft/Windows/TaskScheduler -ClassName MSFT_TaskEventTrigger)
        $ev.Enabled = $true
        $ev.Subscription = '<QueryList><Query Id="0" Path="System"><Select Path="System">*[System[Provider[@Name="Microsoft-Windows-Kernel-Boot"] and EventID=27]]</Select></Query></QueryList>'
        $triggers = (New-ScheduledTaskTrigger -AtStartup), $ev, (New-ScheduledTaskTrigger -AtLogOn)
        $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -Priority 4 -ExecutionTimeLimit (New-TimeSpan -Minutes 5) -MultipleInstances IgnoreNew
        # SYSTEM, so that it also works on the lock screen before anyone signs in.
        $principal = New-ScheduledTaskPrincipal -UserId 'S-1-5-18' -LogonType ServiceAccount
        Register-ScheduledTask -Force -TaskName $name -Description 'Turns the keyboard backlight off when the PC starts' -Action (New-ScheduledTaskAction -Execute "`"$exe`"") -Trigger $triggers -Settings $settings -Principal $principal | Out-Null
        Start-ScheduledTask -TaskName $name
        Write-Host 'Installed. The backlight should go off now, and every time the PC starts.'
    }
} catch {
    $code = 1
    Write-Host "Failed: $_"
}
if (-not $NoPause) { Write-Host ''; Read-Host 'Press Enter to close' | Out-Null }
exit $code
