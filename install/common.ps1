# Shared by install.ps1 and uninstall.ps1 (dot-sourced). Works in Windows PowerShell 5.1 and PowerShell 7.

$ErrorActionPreference = 'Stop'

$OttoStartDefaultInstallDir = Join-Path $env:LOCALAPPDATA 'Programs\OttoStart'
$OttoStartDataDir = Join-Path $env:LOCALAPPDATA 'OttoStart'

if (-not ('OttoStartInstall.HostWindow' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace OttoStartInstall
{
    // Finds Otto Start's invisible host window ("Otto Start host", src/OttoStart/Host/HostWindow.cs) and asks it to exit.
    public static class HostWindow
    {
        private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam,
            uint flags, uint timeout, out IntPtr result);

        public static IntPtr Find(int processId)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((hwnd, _) =>
            {
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid != (uint)processId)
                    return true;
                var text = new StringBuilder(64);
                GetWindowText(hwnd, text, text.Capacity);
                if (text.ToString() != "Otto Start host")
                    return true;
                found = hwnd;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        // WM_ENDSESSION(TRUE): the app's own "session is ending" path. It saves the state and exits normally,
        // exactly as on a real sign-out. SMTO_ABORTIFHUNG, 5 s.
        public static bool RequestExit(IntPtr hwnd)
        {
            IntPtr result;
            return SendMessageTimeout(hwnd, 0x0016, new IntPtr(1), IntPtr.Zero, 0x0002, 5000, out result) != IntPtr.Zero;
        }
    }
}
'@
}

function Write-Step([string]$Text) {
    Write-Host "==> $Text" -ForegroundColor Cyan
}

# Otto Start processes in this session. -UnderPath: only those running from that folder.
# Processes whose path can't be read are left out: on this machine a protected snapshot copy of OttoStart.exe (antivirus /
# Windows Error Reporting) sometimes lingers for ~20 s after an OttoStart.exe ends. It runs none of our code, can't be
# stopped, and only matters because it holds the DLLs open.
function Get-OttoStartProcess([string]$UnderPath) {
    $session = (Get-Process -Id $PID).SessionId
    $all = @(Get-Process -Name 'OttoStart' -ErrorAction SilentlyContinue |
        Where-Object { $_.SessionId -eq $session -and $_.Path })
    if (-not $UnderPath) {
        return $all
    }
    $prefix = [IO.Path]::GetFullPath($UnderPath).TrimEnd('\') + '\'
    return @($all | Where-Object { $_.Path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) })
}

# Asks every running Otto Start (see Get-OttoStartProcess) to exit through its host window, the same path as a sign-out:
# it saves its state, then exits. Never kills. Returns $true when none is left running.
function Stop-OttoStart([string]$UnderPath) {
    $running = @(Get-OttoStartProcess $UnderPath)
    if ($running.Count -eq 0) {
        return $true
    }
    foreach ($p in $running) {
        $hwnd = [OttoStartInstall.HostWindow]::Find($p.Id)
        if ($hwnd -eq [IntPtr]::Zero) {
            # Still starting: its host window appears within a second or two.
            Write-Host "    Otto Start (process $($p.Id)) is still starting; waiting for it."
            continue
        }
        Write-Host "    Asking Otto Start (process $($p.Id), $($p.Path)) to exit..."
        [void][OttoStartInstall.HostWindow]::RequestExit($hwnd)
    }
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $deadline) {
        $left = @(Get-OttoStartProcess $UnderPath | Where-Object { -not $_.HasExited })
        if ($left.Count -eq 0) {
            return $true
        }
        # A process that had no host window a moment ago may have one now.
        foreach ($p in $left) {
            $hwnd = [OttoStartInstall.HostWindow]::Find($p.Id)
            if ($hwnd -ne [IntPtr]::Zero) {
                [void][OttoStartInstall.HostWindow]::RequestExit($hwnd)
            }
        }
        Start-Sleep -Milliseconds 250
    }
    return $false
}

# The marker file install.ps1 writes into every install folder. Only a folder holding it (or an empty / missing folder) is
# ever emptied or removed: a file named OttoStart.exe alone proves nothing (e.g. a "dotnet publish -o C:\Tools" folder).
$OttoStartMarkerName = '.ottostart-install'

# True if the folder is missing, empty, or carries the install marker, so it is safe to replace or remove.
function Test-OttoStartInstallDir([string]$Dir) {
    if (-not (Test-Path -LiteralPath $Dir)) {
        return $true
    }
    $folder = Get-Item -LiteralPath $Dir -Force
    if (-not $folder.PSIsContainer -or ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        return $false
    }
    $items = @(Get-ChildItem -LiteralPath $Dir -Force)
    if ($items.Count -eq 0) {
        return $true
    }
    return Test-Path -LiteralPath (Join-Path $Dir $OttoStartMarkerName) -PathType Leaf
}

# Resolves -InstallDir against the PowerShell location (not the process's current directory, which "cd" doesn't change).
function Resolve-OttoStartDir([string]$Dir) {
    $full = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Dir)
    $full = [IO.Path]::GetFullPath($full).TrimEnd('\')
    if ($full -eq [IO.Path]::GetPathRoot($full).TrimEnd('\')) {
        throw 'Choose an install folder below the drive or share root.'
    }
    return $full
}

# Otto Start must run unelevated: an elevated instance can't be signalled by the taskbar launcher and can't be seen or
# stopped by a later, normal install or uninstall.
function Assert-NotElevated {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'This PowerShell window is running as administrator. Run this script from a normal (not elevated) PowerShell window.'
    }
}

# Starts OttoStart.exe with a literal working directory. For a switch, also wait and return the exit code.
function Start-OttoStart([string]$Exe, [string]$Switch = '') {
    $info = [Diagnostics.ProcessStartInfo]::new($Exe, $Switch)
    $info.WorkingDirectory = [IO.Path]::GetDirectoryName($Exe)
    $info.UseShellExecute = $false
    $p = [Diagnostics.Process]::Start($info)
    try {
        if ($Switch) {
            $p.WaitForExit()
            return $p.ExitCode
        }
    }
    finally { $p.Dispose() }
}

# Copy everything before touching the old install. Directory.Move renames these siblings without replacing a target.
function Install-OttoStartFiles([string]$InstallDir, [string]$AppSource, [string[]]$ExtraFiles) {
    $parent = [IO.Path]::GetDirectoryName($InstallDir)
    $id = [Guid]::NewGuid().ToString('N')
    $staging = Join-Path $parent ('.ottostart-stage-' + $id)
    $backup = Join-Path $parent ('.ottostart-backup-' + $id)
    if (Test-Path -LiteralPath $staging) { throw "Staging folder already exists: $staging" }
    [void][IO.Directory]::CreateDirectory($staging)
    try {
        Set-Content -LiteralPath (Join-Path $staging $OttoStartMarkerName) -Value 'Created by the Otto Start installer. Marks this folder as safe to replace or remove.'
        foreach ($item in Get-ChildItem -LiteralPath $AppSource -Force) {
            if ($item.Name -ne $OttoStartMarkerName) {
                Copy-Item -LiteralPath $item.FullName -Destination $staging -Recurse -Force
            }
        }
        if ($ExtraFiles) { Copy-Item -LiteralPath $ExtraFiles -Destination $staging -Force }
        foreach ($exe in 'OttoStart.exe', 'OttoStartLauncher.exe') {
            if (-not (Test-Path -LiteralPath (Join-Path $staging $exe) -PathType Leaf)) {
                throw "The staged install is missing $exe."
            }
        }

        $hadFolder = Test-Path -LiteralPath $InstallDir
        if ($hadFolder) {
            if (-not (Test-OttoStartInstallDir $InstallDir)) {
                throw "$InstallDir contains files that Otto Start did not put there (no $OttoStartMarkerName)."
            }
            # Windows can hold the folder for a moment after Otto Start exits (handles closing, antivirus scan): retry.
            # Apps started by Otto Start 1.0.1 inherited this folder as their working folder and keep it open for as long
            # as they run; then the folder cannot be renamed, but its files can be replaced: update in place instead.
            $moved = $false
            for ($attempt = 1; $attempt -le 6; $attempt++) {
                try { [IO.Directory]::Move($InstallDir, $backup); $moved = $true; break }
                catch { Start-Sleep -Milliseconds 500 }
            }
            if (-not $moved) {
                Update-OttoStartFilesInPlace $InstallDir $staging $backup
                return
            }
        }
        try {
            [IO.Directory]::Move($staging, $InstallDir)
        }
        catch {
            if ($hadFolder) {
                try { [IO.Directory]::Move($backup, $InstallDir) }
                catch { throw "Could not restore $InstallDir. The previous install is still in ${backup}: $($_.Exception.Message)" }
            }
            throw
        }
        if ($hadFolder) { Clear-OttoStartSwapDir $backup }
    }
    finally {
        Clear-OttoStartSwapDir $staging
    }
}

# Replace the contents of a folder that cannot be renamed: copy the old files to $Backup first, so a failure can put them back.
function Update-OttoStartFilesInPlace([string]$InstallDir, [string]$Staging, [string]$Backup) {
    [void][IO.Directory]::CreateDirectory($Backup)
    try {
        foreach ($item in Get-ChildItem -LiteralPath $InstallDir -Force) {
            Copy-Item -LiteralPath $item.FullName -Destination $Backup -Recurse -Force
        }
        try {
            foreach ($item in Get-ChildItem -LiteralPath $InstallDir -Force) {
                if ($item.Name -ne $OttoStartMarkerName) { Remove-Item -LiteralPath $item.FullName -Recurse -Force }
            }
            foreach ($item in Get-ChildItem -LiteralPath $Staging -Force) {
                Copy-Item -LiteralPath $item.FullName -Destination $InstallDir -Recurse -Force
            }
        }
        catch {
            $reason = $_.Exception.Message
            try {
                foreach ($item in Get-ChildItem -LiteralPath $InstallDir -Force) {
                    if ($item.Name -ne $OttoStartMarkerName) { Remove-Item -LiteralPath $item.FullName -Recurse -Force }
                }
                foreach ($item in Get-ChildItem -LiteralPath $Backup -Force) {
                    Copy-Item -LiteralPath $item.FullName -Destination $InstallDir -Recurse -Force
                }
            }
            catch { throw "Could not restore $InstallDir. The previous install is still in ${Backup}: $($_.Exception.Message)" }
            Clear-OttoStartSwapDir $Backup
            throw ("A file in $InstallDir is in use, so it cannot be replaced ($reason). Exit Otto Start (tray icon > Exit) and " +
                "run this again. The installed version was not changed.")
        }
    }
    catch {
        # Copying the old files failed before anything was changed: drop the partial backup.
        if ($_.Exception.Message -notlike 'Could not restore*') { Clear-OttoStartSwapDir $Backup }
        throw
    }
    Clear-OttoStartSwapDir $Backup
}

function Clear-OttoStartSwapDir([string]$Dir) {
    try { Remove-OttoStartInstallDir $Dir -NoRetry }
    catch { Write-Warning "Could not remove ${Dir}: $($_.Exception.Message)" }
}

# Keep the marker and Apps uninstaller until the program files are gone, so a locked file can be retried.
function Remove-OttoStartInstallDir([string]$InstallDir, [switch]$NoRetry) {
    if (-not (Test-Path -LiteralPath $InstallDir)) {
        return
    }
    $retryNames = @($OttoStartMarkerName, 'Uninstall.ps1', 'common.ps1')
    for ($attempt = 1; ; $attempt++) {
        if (-not (Test-OttoStartInstallDir $InstallDir)) {
            throw "$InstallDir was not created by the Otto Start installer (no $OttoStartMarkerName)."
        }
        try {
            Get-ChildItem -LiteralPath $InstallDir -Force |
                Where-Object { $_.Name -notin $retryNames } |
                ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force }

            # The final folder removal can also fail after deleting some of these files.
            $retryFiles = @{}
            foreach ($name in $retryNames) {
                $path = Join-Path $InstallDir $name
                if (Test-Path -LiteralPath $path -PathType Leaf) { $retryFiles[$path] = [IO.File]::ReadAllBytes($path) }
            }
            try { Remove-Item -LiteralPath $InstallDir -Recurse -Force }
            catch {
                if (Test-Path -LiteralPath $InstallDir -PathType Container) {
                    foreach ($path in $retryFiles.Keys) {
                        if (-not (Test-Path -LiteralPath $path)) { [IO.File]::WriteAllBytes($path, $retryFiles[$path]) }
                    }
                }
                throw
            }
            return
        }
        catch {
            if ($NoRetry) { throw }
            # Up to 60 s: a short-lived snapshot copy of a just-exited OttoStart.exe (antivirus / Windows Error
            # Reporting; it can't be stopped) can hold its DLLs for 20 s or so.
            if ($attempt -ge 120) {
                throw "Could not remove $InstallDir. Close anything using its files and retry uninstalling. $($_.Exception.Message)"
            }
            if ($attempt -eq 1) { Write-Host '    Some files are still in use; waiting up to a minute for Windows to release them...' }
            Start-Sleep -Milliseconds 500
        }
    }
}

# Removes the HKCU Run value "OttoStart" and its StartupApproved mark only if the Run value points into this install folder.
function Remove-OttoStartRunValue([string]$InstallDir) {
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $value = (Get-ItemProperty -LiteralPath $runKey -Name 'OttoStart' -ErrorAction SilentlyContinue).OttoStart
    if ($value -and $value.Trim().Trim('"').StartsWith($InstallDir + '\', [StringComparison]::OrdinalIgnoreCase)) {
        Remove-ItemProperty -LiteralPath $runKey -Name 'OttoStart'
        $approvalKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
        if ($null -ne (Get-ItemProperty -LiteralPath $approvalKey -Name 'OttoStart' -ErrorAction SilentlyContinue)) {
            Remove-ItemProperty -LiteralPath $approvalKey -Name 'OttoStart'
        }
    }
    elseif ($value) {
        Write-Host "    Left as it is: start at login points at another copy ($value)."
    }
}

# The "Apps" list entry (Settings > Apps > Installed apps). $KeyName is "OttoStart" except in tests, which pass another name
# so they never touch the real entry.
$OttoStartUninstallKeyParent = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'

function Set-OttoStartUninstallEntry([string]$KeyName, [string]$InstallDir, [string]$Version, [string]$UninstallCommand) {
    $key = Join-Path $OttoStartUninstallKeyParent $KeyName
    New-Item -Path $OttoStartUninstallKeyParent -Name $KeyName -Force | Out-Null
    $sizeKb = [int]((Get-ChildItem -LiteralPath $InstallDir -Recurse -File -Force | Measure-Object -Property Length -Sum).Sum / 1KB)
    $values = [ordered]@{
        DisplayName     = 'Otto Start'
        DisplayVersion  = $Version
        Publisher       = 'Otto Durant'
        DisplayIcon     = (Join-Path $InstallDir 'OttoStart.exe')
        InstallLocation = $InstallDir
        InstallDate     = (Get-Date).ToString('yyyyMMdd')
        UninstallString = $UninstallCommand
    }
    foreach ($name in $values.Keys) {
        New-ItemProperty -LiteralPath $key -Name $name -Value $values[$name] -PropertyType String -Force | Out-Null
    }
    New-ItemProperty -LiteralPath $key -Name 'NoModify' -Value 1 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -LiteralPath $key -Name 'NoRepair' -Value 1 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -LiteralPath $key -Name 'EstimatedSize' -Value $sizeKb -PropertyType DWord -Force | Out-Null
}

# Removes the entry, but only if its InstallLocation is this folder (another copy's entry stays).
function Remove-OttoStartUninstallEntry([string]$KeyName, [string]$InstallDir) {
    $key = Join-Path $OttoStartUninstallKeyParent $KeyName
    if (-not (Test-Path -LiteralPath $key)) {
        return
    }
    $location = (Get-ItemProperty -LiteralPath $key -Name 'InstallLocation' -ErrorAction SilentlyContinue).InstallLocation
    if ($location -and ([IO.Path]::GetFullPath($location).TrimEnd('\') -ieq $InstallDir)) {
        Remove-Item -LiteralPath $key -Recurse -Force
    }
    else {
        Write-Host '    Left as it is: the Apps entry belongs to another copy.'
    }
}

# The Start menu shortcut (per user, top level of Programs), so Otto Start can be found without a taskbar pin. It targets
# the launcher (opens the menu fast). $Name is "Otto Start" except in tests.
$OttoStartProgramsDir = [Environment]::GetFolderPath('Programs')

function Set-OttoStartMenuShortcut([string]$Name, [string]$InstallDir) {
    $path = Join-Path $OttoStartProgramsDir "$Name.lnk"
    $shell = New-Object -ComObject WScript.Shell
    $lnk = $shell.CreateShortcut($path)
    if ((Test-Path -LiteralPath $path) -and -not (Test-OttoStartShortcutTarget $lnk.TargetPath $InstallDir)) {
        Write-Warning "Leaving the existing Start menu shortcut at $path because it points outside $InstallDir."
        return
    }
    $lnk.TargetPath = Join-Path $InstallDir 'OttoStartLauncher.exe'
    $lnk.WorkingDirectory = $InstallDir
    $lnk.IconLocation = (Join-Path $InstallDir 'OttoStart.exe') + ',0'
    $lnk.Description = 'Otto Start menu'
    $lnk.Save()
    Update-ShellIcons
}

# Tells Windows that icons changed (SHCNE_ASSOCCHANGED), so it drops cached pictures of the shortcut. Without it an
# upgrade can keep showing the previous version's icon at some sizes (seen with 1.0.0 -> 1.0.1 at 48 px). Harmless if
# nothing changed; never fails the install.
function Update-ShellIcons {
    try {
        if (-not ('OttoStartInstall.Shell' -as [type])) {
            Add-Type -Namespace OttoStartInstall -Name Shell -MemberDefinition '[DllImport("shell32.dll")] public static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);'
        }
        [OttoStartInstall.Shell]::SHChangeNotify(0x08000000, 0x1000, [IntPtr]::Zero, [IntPtr]::Zero)
    }
    catch {
        Write-Host '    (Could not refresh the Windows icon cache; signing out and in again does it.)'
    }
}

function Test-OttoStartShortcutTarget([string]$Target, [string]$InstallDir) {
    if (-not $Target -or -not [IO.Path]::IsPathRooted($Target)) { return $false }
    try { return [IO.Path]::GetFullPath($Target).StartsWith($InstallDir + '\', [StringComparison]::OrdinalIgnoreCase) }
    catch [ArgumentException], [NotSupportedException] { return $false }
}

# Removes the shortcut, but only if it points into this folder (another copy's shortcut stays).
function Remove-OttoStartMenuShortcut([string]$Name, [string]$InstallDir) {
    $path = Join-Path $OttoStartProgramsDir "$Name.lnk"
    if (-not (Test-Path -LiteralPath $path)) {
        return
    }
    $target = (New-Object -ComObject WScript.Shell).CreateShortcut($path).TargetPath
    if (Test-OttoStartShortcutTarget $target $InstallDir) {
        Remove-Item -LiteralPath $path -Force
    }
    else {
        Write-Host '    Left as it is: the Start menu shortcut belongs to another copy.'
    }
}

function Wait-AnyKey {
    Write-Host ''
    Write-Host 'Press any key to close this window...'
    try { [void][Console]::ReadKey($true) } catch { }
}
