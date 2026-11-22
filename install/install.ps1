<#
.SYNOPSIS
Builds Otto Start from this repository and installs it for the current user.

.DESCRIPTION
1. Checks for the .NET SDK and the .NET 10 Desktop Runtime.
2. Publishes OttoStart (Release, framework-dependent) and OttoStartLauncher (Release, Native AOT) to a staging folder.
3. Asks a running Otto Start to exit (it saves its state first; nothing is killed).
4. Replaces the contents of the install folder (default %LOCALAPPDATA%\Programs\OttoStart).
5. Registers start at login (OttoStart.exe --register-startup), unless -NoStartup.
6. Starts Otto Start and opens the install folder with OttoStartLauncher.exe selected, ready to pin.
Safe to run again: it upgrades in place. Settings and the log in %LOCALAPPDATA%\OttoStart are never touched.

.PARAMETER InstallDir
Where to install. Default: %LOCALAPPDATA%\Programs\OttoStart.

.PARAMETER NoStartup
Don't register start at login (an existing registration is left as it is).

.PARAMETER NoExplorer
Don't open the install folder at the end.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File install\install.ps1
#>
[CmdletBinding()]
param(
    [string]$InstallDir,
    [switch]$NoStartup,
    [switch]$NoExplorer
)

. (Join-Path $PSScriptRoot 'common.ps1')

if (-not $InstallDir) {
    $InstallDir = $OttoStartDefaultInstallDir
}
$InstallDir = Resolve-OttoStartDir $InstallDir
Assert-NotElevated
$root = Split-Path $PSScriptRoot -Parent

# --- 1. Prerequisites -------------------------------------------------------------------------------------------------
Write-Step 'Checking .NET'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET SDK not found (no "dotnet" command). Install the .NET 10 SDK from https://dotnet.microsoft.com/download and run this again.'
}
$runtimes = @(& dotnet --list-runtimes)
$desktop = @($runtimes | Where-Object { $_ -match '^Microsoft\.WindowsDesktop\.App 10\.' })
if ($desktop.Count -eq 0) {
    throw 'The .NET 10 Desktop Runtime is not installed (needed to run Otto Start). Install ".NET Desktop Runtime 10" (x64) from https://dotnet.microsoft.com/download/dotnet/10.0 and run this again.'
}
Write-Host "    Found $(($desktop[-1] -split ' ')[0..1] -join ' ')"

if (-not (Test-OttoStartInstallDir $InstallDir)) {
    throw "$InstallDir already contains files and was not created by this script (no $OttoStartMarkerName). Choose an empty or new folder with -InstallDir."
}

# --- 2. Build ---------------------------------------------------------------------------------------------------------
$stage = Join-Path ([IO.Path]::GetTempPath()) ("OttoStartInstall-" + [Guid]::NewGuid().ToString('N'))
try {
    Write-Step 'Building Otto Start (Release)'
    & dotnet publish (Join-Path $root 'src\OttoStart\OttoStart.csproj') -c Release -o (Join-Path $stage 'app') --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Building Otto Start failed (dotnet publish exit code $LASTEXITCODE)." }

    Write-Step 'Building the taskbar launcher (Release, Native AOT)'
    $rid = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
    $launcherProject = Join-Path $root 'src\OttoStartLauncher\OttoStartLauncher.csproj'
    $launcherOut = Join-Path $stage 'launcher'
    # The AOT linker locates the C++ tools with vswhere.exe, which the Visual Studio installer does not put on PATH.
    $vsInstaller = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
    $savedPath = $env:PATH
    if (Test-Path -LiteralPath (Join-Path $vsInstaller 'vswhere.exe')) {
        $env:PATH = "$vsInstaller;$env:PATH"
    }
    try {
        & dotnet publish $launcherProject -c Release -r $rid -o $launcherOut --nologo -v quiet
        $aot = $LASTEXITCODE -eq 0
    }
    finally {
        $env:PATH = $savedPath
    }
    if (-not $aot) {
        # No C++ build tools ("Desktop development with C++"): a normal .NET build works too, it just starts slower.
        Write-Warning 'Native AOT build failed (are the "Desktop development with C++" tools installed?). Using a slower framework-dependent launcher instead.'
        if (Test-Path -LiteralPath $launcherOut) { Remove-Item -LiteralPath $launcherOut -Recurse -Force }
        & dotnet publish $launcherProject -c Release -r $rid -o $launcherOut --nologo -v quiet `
            -p:PublishAot=false -p:SelfContained=false -p:PublishReadyToRun=true
        if ($LASTEXITCODE -ne 0) { throw "Building the launcher failed (dotnet publish exit code $LASTEXITCODE)." }
    }

    # --- 3. Stop the running Otto Start -----------------------------------------------------------------------------
    # Only the one installed in this folder: a test install elsewhere must not stop Otto's real one.
    Write-Step 'Stopping Otto Start if it is running from this folder'
    if (-not (Stop-OttoStart $InstallDir)) {
        throw 'Otto Start did not exit within 15 seconds. Exit it from its tray icon (right-click > Exit) and run this again.'
    }

    # --- 4. Copy ----------------------------------------------------------------------------------------------------
    Write-Step "Installing to $InstallDir"
    # Checked again right before the wipe: the build above takes a while.
    if (-not (Test-OttoStartInstallDir $InstallDir)) {
        throw "$InstallDir now contains files that were not installed by this script. Nothing was changed."
    }
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    $marker = Join-Path $InstallDir $OttoStartMarkerName
    if (-not (Test-Path -LiteralPath $marker)) {
        Set-Content -LiteralPath $marker -Value 'Created by Otto Start install\install.ps1. Marks this folder as safe to replace or remove.'
    }
    # Replace everything, so files from an older version don't linger. Retried: a launcher that was just clicked may
    # hold its exe open for a few milliseconds.
    for ($attempt = 1; ; $attempt++) {
        try {
            # The marker stays, so a half-finished copy can still be retried or uninstalled.
            Get-ChildItem -LiteralPath $InstallDir -Force | Where-Object { $_.Name -ne $OttoStartMarkerName } |
                Remove-Item -Recurse -Force
            Copy-Item -Path (Join-Path $stage 'app\*') -Destination $InstallDir -Recurse -Force
            Get-ChildItem -LiteralPath $launcherOut -File | Where-Object { $_.Extension -ne '.pdb' } |
                Copy-Item -Destination $InstallDir -Force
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
finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue }
}

$app = Join-Path $InstallDir 'OttoStart.exe'
$launcher = Join-Path $InstallDir 'OttoStartLauncher.exe'

# --- Start menu shortcut (only for the normal install folder, so test installs never replace the real one) ----------
if ([IO.Path]::GetFullPath($InstallDir).TrimEnd('') -ieq [IO.Path]::GetFullPath($OttoStartDefaultInstallDir).TrimEnd('')) {
    Write-Step 'Adding Otto Start to the Windows Start menu'
    Set-OttoStartMenuShortcut 'Otto Start' $InstallDir
}

# --- 5. Start at login ------------------------------------------------------------------------------------------------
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

# --- 6. Start ---------------------------------------------------------------------------------------------------------
$others = @(Get-OttoStartProcess)
if ($others.Count -gt 0) {
    # One Otto Start per session: a new one would only signal the running one and exit.
    Write-Warning "Not starting this copy: Otto Start is already running from $($others[0].Path). Exit that one (tray icon > Exit), then start $app."
}
else {
    Write-Step 'Starting Otto Start'
    Start-Process -FilePath $app -WorkingDirectory $InstallDir
}

if (-not $NoExplorer) {
    Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList "/select,`"$launcher`""
}

Write-Host ''
Write-Host 'Otto Start is installed and running (its icon is in the notification area, possibly under the ^ arrow).' -ForegroundColor Green
Write-Host ''
Write-Host 'Next: pin it to the taskbar'
Write-Host "  1. In File Explorer, right-click OttoStartLauncher.exe$(if (-not $NoExplorer) { ' (already selected in the window that just opened)' })."
Write-Host "     Folder: $InstallDir"
Write-Host '  2. Choose "Pin to taskbar". If it is not in the menu, choose "Show more options" first.'
Write-Host '  3. Drag the new taskbar icon to where you want it.'
Write-Host '  Pin OttoStartLauncher.exe, not OttoStart.exe: the launcher opens the menu much faster.'
Write-Host '  If you pinned an older OttoStart.exe before, unpin that one (right-click it > Unpin from taskbar).'
Write-Host ''
Write-Host 'Click the pin to open the menu; click it again or press Esc to close it. Exit: tray icon > Exit.'
if (-not $NoStartup) {
    Write-Host 'Otto Start will start by itself when you sign in.'
}
Write-Host "Settings and the log stay in $OttoStartDataDir."
