<#
.SYNOPSIS
Removes Otto Start for the current user.

.DESCRIPTION
Asks the installed Otto Start to exit (it saves its state first; nothing is killed), deletes the install folder,
and removes start at login and the Start menu shortcut if they belong to this install. Your settings and the log in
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

Write-Step "Removing $InstallDir"
Remove-OttoStartInstallDir $InstallDir

Write-Step 'Removing start at login'
Remove-OttoStartRunValue $InstallDir
Write-Step 'Removing the Start menu shortcut'
Remove-OttoStartMenuShortcut 'Otto Start' $InstallDir

Write-Host ''
Write-Host 'Otto Start is uninstalled.' -ForegroundColor Green
Write-Host '  If OttoStartLauncher.exe is pinned to the taskbar, right-click it > Unpin from taskbar.'
Write-Host "  Your settings and the log were kept in $OttoStartDataDir. Delete that folder to remove them too."
