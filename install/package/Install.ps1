<#
.SYNOPSIS
Installs Otto Start from this download package for the current user (no building; see install\package.ps1 in the source).

.DESCRIPTION
Copies app\ into %LOCALAPPDATA%\Programs\OttoStart, registers start at login, adds the entry in Settings > Apps, starts
Otto Start and opens the folder with OttoStartLauncher.exe selected. Run it again to upgrade (or to switch between the two
package variants); settings in %LOCALAPPDATA%\OttoStart are kept.
The -NoStartup / -NoExplorer / -NoStart / -InstallDir / -UninstallKeyName switches exist for testing.
#>
[CmdletBinding()]
param(
    [string]$InstallDir,
    [switch]$NoStartup,
    [switch]$NoExplorer,
    [switch]$NoStart,
    [string]$UninstallKeyName = 'OttoStart',
    [string]$ShortcutName = 'Otto Start'
)

. (Join-Path $PSScriptRoot 'common.ps1')

function Test-DesktopRuntime10 {
    $roots = @($env:DOTNET_ROOT, (Join-Path $env:ProgramFiles 'dotnet')) | Where-Object { $_ }
    foreach ($r in $roots) {
        $d = Join-Path $r 'shared\Microsoft.WindowsDesktop.App'
        if ((Test-Path -LiteralPath $d) -and @(Get-ChildItem -LiteralPath $d -Directory -Filter '10.*').Count -gt 0) {
            return $true
        }
    }
    if (Get-Command dotnet -ErrorAction SilentlyContinue) {
        return @(& dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft\.WindowsDesktop\.App 10\.' }).Count -gt 0
    }
    return $false
}

try {
    $version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'version.txt') -TotalCount 1).Trim()
    $variant = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'variant.txt') -TotalCount 1).Trim()
    if (-not $InstallDir) { $InstallDir = $OttoStartDefaultInstallDir }
    $InstallDir = Resolve-OttoStartDir $InstallDir
    Assert-NotElevated
    Write-Host "Installing Otto Start $version" -ForegroundColor Green

    # --- Checks ---------------------------------------------------------------------------------------------------
    Write-Step 'Preparing the files'
    # Files from a downloaded zip carry the "mark of the web"; remove it so Windows doesn't warn about each file.
    Get-ChildItem -LiteralPath $PSScriptRoot -Recurse -File -Force | Unblock-File -ErrorAction SilentlyContinue
    $appSrc = Join-Path $PSScriptRoot 'app'
    if (-not (Test-Path -LiteralPath (Join-Path $appSrc 'OttoStart.exe'))) {
        throw 'The app folder is missing. Extract the whole zip first (do not run Install.cmd from inside the zip), then run it again.'
    }

    if ($variant -eq 'runtime') {
        Write-Step 'Checking the .NET 10 Desktop Runtime'
        if (-not (Test-DesktopRuntime10)) {
            Write-Host ''
            Write-Host 'Otto Start needs the ".NET Desktop Runtime 10" (x64), and it is not installed on this PC.' -ForegroundColor Yellow
            Write-Host 'It is a free download from Microsoft: https://dotnet.microsoft.com/download/dotnet/10.0'
            Write-Host 'Under ".NET Desktop Runtime", pick the Windows x64 installer, run it, then run Install.cmd again.'
            Write-Host '(Or use the other download, OttoStart-...-win-x64.zip, which needs nothing installed.)'
            $answer = Read-Host 'Open the download page now? (Y/N)'
            if ($answer -match '^\s*y') {
                Start-Process 'https://dotnet.microsoft.com/download/dotnet/10.0'
            }
            Write-Host 'Nothing was installed.'
            exit 1
        }
    }

    if (-not (Test-OttoStartInstallDir $InstallDir)) {
        throw "$InstallDir already contains files that Otto Start did not put there (no $OttoStartMarkerName). Nothing was changed."
    }

    # --- Stop a running Otto Start from this folder ---------------------------------------------------------------
    Write-Step 'Stopping Otto Start if it is running from the install folder'
    if (-not (Stop-OttoStart $InstallDir)) {
        throw 'Otto Start did not exit within 15 seconds. Exit it from its tray icon (right-click > Exit) and run this again.'
    }

    # --- Copy -----------------------------------------------------------------------------------------------------
    Write-Step "Installing to $InstallDir"
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    $marker = Join-Path $InstallDir $OttoStartMarkerName
    if (-not (Test-Path -LiteralPath $marker)) {
        Set-Content -LiteralPath $marker -Value 'Created by the Otto Start installer. Marks this folder as safe to replace or remove.'
    }
    for ($attempt = 1; ; $attempt++) {
        try {
            # Everything but the marker is replaced, so files of an older version (or of the other variant) don't linger.
            Get-ChildItem -LiteralPath $InstallDir -Force | Where-Object { $_.Name -ne $OttoStartMarkerName } |
                Remove-Item -Recurse -Force
            Copy-Item -Path (Join-Path $appSrc '*') -Destination $InstallDir -Recurse -Force
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall.ps1'), (Join-Path $PSScriptRoot 'common.ps1') -Destination $InstallDir -Force
            break
        }
        catch {
            if ($attempt -ge 120) { throw }
            if ($attempt -eq 1) { Write-Host '    Some files are still in use; waiting up to a minute for Windows to release them...' }
            Start-Sleep -Milliseconds 500
        }
    }

    $app = Join-Path $InstallDir 'OttoStart.exe'
    $launcher = Join-Path $InstallDir 'OttoStartLauncher.exe'

    # --- Apps list entry ------------------------------------------------------------------------------------------
    Write-Step 'Adding Otto Start to Settings > Apps'
    $uninstallCmd = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $InstallDir 'Uninstall.ps1') + '" -Pause'
    if ($UninstallKeyName -ne 'OttoStart') { $uninstallCmd += " -UninstallKeyName $UninstallKeyName" }
    if ($ShortcutName -ne 'Otto Start') { $uninstallCmd += " -ShortcutName ""$ShortcutName""" }
    Set-OttoStartUninstallEntry $UninstallKeyName $InstallDir $version $uninstallCmd

    # --- Start menu shortcut -----------------------------------------------------------------------------------
    Write-Step 'Adding Otto Start to the Windows Start menu'
    Set-OttoStartMenuShortcut $ShortcutName $InstallDir

    # --- Start at login -------------------------------------------------------------------------------------------
    if ($NoStartup) {
        Write-Step 'Skipping start at login (-NoStartup)'
    }
    else {
        Write-Step 'Registering start at login'
        $code = Invoke-OttoStartSwitch $app '--register-startup'
        if ($code -ne 0) {
            Write-Warning "Registering start at login failed (exit code $code); see $OttoStartDataDir\log.txt."
        }
    }

    # --- Start ----------------------------------------------------------------------------------------------------
    if ($NoStart) {
        Write-Step 'Not starting Otto Start (-NoStart)'
    }
    else {
        $others = @(Get-OttoStartProcess)
        if ($others.Count -gt 0) {
            # One Otto Start per session: a new one would only signal the running one and exit.
            Write-Warning "Not starting this copy: Otto Start is already running from $($others[0].Path). Exit that one (tray icon > Exit), then start $app."
        }
        else {
            Write-Step 'Starting Otto Start'
            Start-Process -FilePath $app -WorkingDirectory $InstallDir
        }
    }

    if (-not $NoExplorer) {
        Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList "/select,`"$launcher`""
    }

    Write-Host ''
    Write-Host "Otto Start $version is installed (its icon is in the notification area, possibly under the ^ arrow)." -ForegroundColor Green
    Write-Host ''
    Write-Host 'Next: pin it to the taskbar'
    Write-Host "  1. In File Explorer, right-click OttoStartLauncher.exe$(if (-not $NoExplorer) { ' (already selected in the window that just opened)' })."
    Write-Host "     Folder: $InstallDir"
    Write-Host '  2. Choose "Pin to taskbar". If it is not in the menu, choose "Show more options" first.'
    Write-Host '  3. Drag the new taskbar icon to where you want it.'
    Write-Host '  Pin OttoStartLauncher.exe, not OttoStart.exe: the launcher opens the menu much faster.'
    Write-Host ''
    Write-Host 'Click the pin to open the menu; click it again or press Esc to close it. Exit: tray icon > Exit.'
    if (-not $NoStartup) {
        Write-Host 'Otto Start will start by itself when you sign in.'
    }
    Write-Host "Settings and the log stay in $OttoStartDataDir. To remove Otto Start: Settings > Apps, or Uninstall.cmd."
}
catch {
    Write-Host ''
    Write-Host "Installing failed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
