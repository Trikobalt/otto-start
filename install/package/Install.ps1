<#
.SYNOPSIS
Installs Otto Start from this download package for the current user (no building; see install\package.ps1 in the source).

.DESCRIPTION
Copies app\ into %LOCALAPPDATA%\Programs\OttoStart, registers start at login on first install, adds the entry in Settings > Apps, starts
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
    $architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture
    if ($architecture -notin 'X64', 'Arm64') { return $false }
    $programFiles = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
    $dotnet = Join-Path $programFiles 'dotnet'
    if ($architecture -eq 'Arm64') { $dotnet = Join-Path $dotnet 'x64' }
    $desktop = Join-Path $dotnet 'shared\Microsoft.WindowsDesktop.App'
    if (-not (Test-Path -LiteralPath $desktop -PathType Container)) { return $false }
    return @(Get-ChildItem -LiteralPath $desktop -Directory | Where-Object {
        $_.Name -match '^10\.[0-9]+\.[0-9]+$' -and
            (Test-Path -LiteralPath (Join-Path $_.FullName 'Microsoft.WindowsDesktop.App.deps.json') -PathType Leaf)
    }).Count -gt 0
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
    Get-ChildItem -LiteralPath $PSScriptRoot -Recurse -File -Force |
        ForEach-Object { Unblock-File -LiteralPath $_.FullName -ErrorAction SilentlyContinue }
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
    $isUpgrade = Test-Path -LiteralPath (Join-Path $InstallDir $OttoStartMarkerName) -PathType Leaf
    Install-OttoStartFiles $InstallDir $appSrc @((Join-Path $PSScriptRoot 'Uninstall.ps1'), (Join-Path $PSScriptRoot 'common.ps1'))

    $app = Join-Path $InstallDir 'OttoStart.exe'
    $launcher = Join-Path $InstallDir 'OttoStartLauncher.exe'

    # --- Apps list entry ------------------------------------------------------------------------------------------
    Write-Step 'Adding Otto Start to Settings > Apps'
    $powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $uninstallCmd = '"' + $powershell + '" -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $InstallDir 'Uninstall.ps1') + '" -Pause'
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
    elseif ($isUpgrade) {
        Write-Step 'Keeping the existing start-at-login setting'
    }
    else {
        Write-Step 'Registering start at login'
        $code = Start-OttoStart $app '--register-startup'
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
            Start-OttoStart $app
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
    if (-not $NoStartup -and -not $isUpgrade -and $code -eq 0) {
        Write-Host 'Otto Start will start by itself when you sign in.'
    }
    Write-Host "Settings and the log stay in $OttoStartDataDir. To remove Otto Start: Settings > Apps, or Uninstall.cmd."
}
catch {
    Write-Host ''
    Write-Host "Installing failed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
