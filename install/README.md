# Installing Otto Start

Run these from the project root in a normal PowerShell window (Windows PowerShell 5.1 or PowerShell 7), not one
running as administrator: the scripts refuse, because an elevated Otto Start can't be opened from the taskbar.

## Install or upgrade

```powershell
powershell -ExecutionPolicy Bypass -File install\install.ps1
```

This builds Otto Start (Release), asks a running Otto Start to exit (it saves first; nothing is killed), installs into
`%LOCALAPPDATA%\Programs\OttoStart`, registers start at login, starts Otto Start, and opens the install folder with
`OttoStartLauncher.exe` selected. Run it again any time to upgrade in place.

Then pin the launcher: right-click `OttoStartLauncher.exe` → **Pin to taskbar** (on Windows 11, if the item isn't in the
menu, choose **Show more options** first). Pin the launcher, not `OttoStart.exe`.

Options:
- `-InstallDir <folder>`: install somewhere else: a new or empty folder (the script marks its folders with a
  `.ottostart-install` file and refuses to empty any other folder).
- `-NoStartup`: don't register start at login.
- `-NoExplorer`: don't open the install folder at the end.

Needs: the .NET 10 SDK (to build) and the .NET 10 Desktop Runtime (to run; the script checks and says so if it's
missing). The fast launcher is built with Native AOT, which needs Visual Studio's "Desktop development with C++" tools;
without them the script builds a slower launcher and warns.

## Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File install\uninstall.ps1
```

Stops Otto Start, removes start at login and deletes the install folder (`-InstallDir` if you used another one). Your
settings and the log in `%LOCALAPPDATA%\OttoStart` are kept. Unpin the launcher from the taskbar yourself.
