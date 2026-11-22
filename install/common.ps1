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
# stopped, and only matters because it holds the DLLs open (the copy steps retry for that).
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
    $items = @(Get-ChildItem -LiteralPath $Dir -Force)
    if ($items.Count -eq 0) {
        return $true
    }
    return Test-Path -LiteralPath (Join-Path $Dir $OttoStartMarkerName) -PathType Leaf
}

# Resolves -InstallDir against the PowerShell location (not the process's current directory, which "cd" doesn't change).
function Resolve-OttoStartDir([string]$Dir) {
    $full = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Dir)
    return [IO.Path]::GetFullPath($full).TrimEnd('\')
}

# Otto Start must run unelevated: an elevated instance can't be signalled by the taskbar launcher and can't be seen or
# stopped by a later, normal install or uninstall.
function Assert-NotElevated {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'This PowerShell window is running as administrator. Run this script from a normal (not elevated) PowerShell window.'
    }
}

# Runs OttoStart.exe with one switch (--register-startup / --unregister-startup) and returns its exit code.
# OttoStart.exe is a GUI program, so it must be waited for explicitly.
function Invoke-OttoStartSwitch([string]$Exe, [string]$Switch) {
    $p = Start-Process -FilePath $Exe -ArgumentList $Switch -WorkingDirectory (Split-Path $Exe) -Wait -PassThru
    return $p.ExitCode
}

# Deletes the install folder (the caller has checked Test-OttoStartInstallDir). Retried: see the note in install.ps1.
function Remove-OttoStartInstallDir([string]$InstallDir) {
    if (-not (Test-Path -LiteralPath $InstallDir)) {
        return
    }
    for ($attempt = 1; ; $attempt++) {
        try {
            Remove-Item -LiteralPath $InstallDir -Recurse -Force
            return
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

# Removes the HKCU Run value "OttoStart" only if it points into the install folder. (Not "OttoStart.exe
# --unregister-startup": that removes the value whatever it points at, so uninstalling a test copy would remove the real
# install's start at login.)
function Remove-OttoStartRunValue([string]$InstallDir) {
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $value = (Get-ItemProperty -LiteralPath $runKey -Name 'OttoStart' -ErrorAction SilentlyContinue).OttoStart
    if ($value -and $value.Trim().Trim('"').StartsWith($InstallDir + '\', [StringComparison]::OrdinalIgnoreCase)) {
        Remove-ItemProperty -LiteralPath $runKey -Name 'OttoStart'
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
    New-Item -Path $key -Force | Out-Null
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

# Removes the shortcut, but only if it points into this folder (another copy's shortcut stays).
function Remove-OttoStartMenuShortcut([string]$Name, [string]$InstallDir) {
    $path = Join-Path $OttoStartProgramsDir "$Name.lnk"
    if (-not (Test-Path -LiteralPath $path)) {
        return
    }
    $target = (New-Object -ComObject WScript.Shell).CreateShortcut($path).TargetPath
    if ($target -and ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($target)).TrimEnd('\') -ieq $InstallDir)) {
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
