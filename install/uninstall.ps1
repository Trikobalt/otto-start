<#
.SYNOPSIS
Removes Otto Start for the current user.

.DESCRIPTION
Asks the installed Otto Start to exit (it saves its state first; nothing is killed), removes start at login
(OttoStart.exe --unregister-startup), and deletes the install folder. Your settings and the log in
%LOCALAPPDATA%\OttoStart are kept. Safe to run again.

.PARAMETER InstallDir
The install folder. Default: %LOCALAPPDATA%\Programs\OttoStart.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File install\uninstall.ps1
#>
[CmdletBinding()]
param(
    [string]$InstallDir
)

. (Join-Path $PSScriptRoot 'common.ps1')

if (-not $InstallDir) {
    $InstallDir = $OttoStartDefaultInstallDir
}
$InstallDir = Resolve-OttoStartDir $InstallDir
Assert-NotElevated

if (-not (Test-OttoStartInstallDir $InstallDir)) {
    throw "$InstallDir was not created by install.ps1 (no $OttoStartMarkerName). Nothing was removed."
}

Write-Step 'Stopping Otto Start if it is running'
if (-not (Stop-OttoStart $InstallDir)) {
    throw 'Otto Start did not exit within 15 seconds. Exit it from its tray icon (right-click > Exit) and run this again.'
}

Write-Step 'Removing start at login'
# Only if the Run value points into this folder. (Not "OttoStart.exe --unregister-startup": that removes the value whatever
# it points at, so uninstalling a test copy would remove the real install's start at login.)
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$value = (Get-ItemProperty -LiteralPath $runKey -Name 'OttoStart' -ErrorAction SilentlyContinue).OttoStart
if ($value -and $value.Trim().Trim('"').StartsWith($InstallDir + '\', [StringComparison]::OrdinalIgnoreCase)) {
    Remove-ItemProperty -LiteralPath $runKey -Name 'OttoStart'
}
elseif ($value) {
    Write-Host "    Left as it is: start at login points at another copy ($value)."
}

Write-Step "Removing $InstallDir"
if (Test-Path -LiteralPath $InstallDir) {
    for ($attempt = 1; ; $attempt++) {
        try {
            Remove-Item -LiteralPath $InstallDir -Recurse -Force
            break
        }
        catch {
            # Up to 60 s: a short-lived snapshot copy of a just-exited OttoStart.exe (antivirus / Windows Error
            # Reporting; it can't be stopped) can hold its DLLs for 20 s or so.
            if ($attempt -ge 120) { throw }
            if ($attempt -eq 1) { Write-Host '    Some files are still in use; waiting up to a minute for Windows to release them...' }
            Start-Sleep -Milliseconds 500
        }
    }
}

Write-Host ''
Write-Host 'Otto Start is uninstalled.' -ForegroundColor Green
Write-Host '  If OttoStartLauncher.exe is pinned to the taskbar, right-click it > Unpin from taskbar.'
Write-Host "  Your settings and the log were kept in $OttoStartDataDir. Delete that folder to remove them too."
