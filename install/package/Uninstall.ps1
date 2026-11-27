<#
.SYNOPSIS
Removes Otto Start for the current user (run from Settings > Apps, or Uninstall.cmd in the download package).

.DESCRIPTION
Asks Otto Start to exit (it saves first; nothing is killed), deletes the install folder, then removes start at login,
the Settings > Apps entry and the shortcut for this install. Settings and the log in %LOCALAPPDATA%\OttoStart are kept.
Run from inside the install folder, it first copies itself to a temp folder, so it can delete the folder it came from.
-InstallDir / -UninstallKeyName are for testing; by default the folder holding this script (if it is an install folder)
or %LOCALAPPDATA%\Programs\OttoStart.
#>
[CmdletBinding()]
param(
    [string]$InstallDir,
    [string]$UninstallKeyName = 'OttoStart',
    [string]$ShortcutName = 'Otto Start',
    [switch]$Pause,
    [switch]$Relocated
)

$ErrorActionPreference = 'Stop'

# Step 0: running from the folder that is about to be deleted? Run a temp copy of this script (and common.ps1) instead.
if (-not $Relocated -and (Test-Path -LiteralPath (Join-Path $PSScriptRoot '.ottostart-install') -PathType Leaf)) {
    $tmp = Join-Path ([IO.Path]::GetTempPath()) ('OttoStartUninstall-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($tmp)
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall.ps1'), (Join-Path $PSScriptRoot 'common.ps1') -Destination $tmp
    $dir = if ($InstallDir) { $InstallDir } else { $PSScriptRoot }
    $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + (Join-Path $tmp 'Uninstall.ps1') + '"'),
        '-InstallDir', ('"' + $dir + '"'), '-UninstallKeyName', $UninstallKeyName, '-ShortcutName', ('"' + $ShortcutName + '"'), '-Relocated')
    if ($Pause) { $argList += '-Pause' }
    Set-Location -LiteralPath $tmp
    $p = Start-Process -FilePath (Get-Process -Id $PID).Path -ArgumentList $argList -WorkingDirectory $tmp -Wait -PassThru -NoNewWindow
    Set-Location -LiteralPath ([IO.Path]::GetTempPath())
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
    exit $p.ExitCode
}

. (Join-Path $PSScriptRoot 'common.ps1')

$exitCode = 0
try {
    if (-not $InstallDir) { $InstallDir = $OttoStartDefaultInstallDir }
    $InstallDir = Resolve-OttoStartDir $InstallDir
    Assert-NotElevated

    if (-not (Test-OttoStartInstallDir $InstallDir)) {
        throw "$InstallDir was not created by the Otto Start installer (no $OttoStartMarkerName). Nothing was removed."
    }

    Write-Step 'Stopping Otto Start if it is running'
    if (-not (Stop-OttoStart $InstallDir)) {
        throw 'Otto Start did not exit within 15 seconds. Exit it from its tray icon (right-click > Exit) and run this again.'
    }

    Write-Step "Removing $InstallDir"
    Remove-OttoStartInstallDir $InstallDir

    Write-Step 'Removing start at login'
    Remove-OttoStartRunValue $InstallDir

    Write-Step 'Removing the entry in Settings > Apps'
    Remove-OttoStartUninstallEntry $UninstallKeyName $InstallDir

    Write-Step 'Removing the Start menu shortcut'
    Remove-OttoStartMenuShortcut $ShortcutName $InstallDir

    Write-Host ''
    Write-Host 'Otto Start is uninstalled.' -ForegroundColor Green
    Write-Host '  If OttoStartLauncher.exe is pinned to the taskbar, right-click it > Unpin from taskbar.'
    Write-Host "  Your settings and the log were kept in $OttoStartDataDir. Delete that folder to remove them too."
}
catch {
    Write-Host ''
    Write-Host "Uninstalling failed: $($_.Exception.Message)" -ForegroundColor Red
    $exitCode = 1
}
if ($Pause) { Wait-AnyKey }
exit $exitCode
