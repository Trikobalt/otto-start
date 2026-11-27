# Installing Otto Start

Run these from the project root in a normal PowerShell window (Windows PowerShell 5.1 or PowerShell 7), not one
running as administrator: the scripts refuse, because an elevated Otto Start can't be opened from the taskbar.

## Install or upgrade

```powershell
powershell -ExecutionPolicy Bypass -File install\install.ps1
```

This builds Otto Start (Release), asks a running Otto Start to exit (it saves first; nothing is killed), installs into
`%LOCALAPPDATA%\Programs\OttoStart`, registers start at login on first install, starts Otto Start, and opens the install folder with
`OttoStartLauncher.exe` selected. Run it again any time to upgrade in place and keep the existing start-at-login setting.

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

Stops Otto Start, deletes the install folder (`-InstallDir` if you used another one), and removes its start-at-login registration. Your
settings and the log in `%LOCALAPPDATA%\OttoStart` are kept. Unpin the launcher from the taskbar yourself.

## Release packages

For giving Otto Start to other people (Windows x64 only). From the project root, in PowerShell 7:

```powershell
pwsh install\package.ps1
```

The version comes from `Directory.Build.props` (`<Version>`; app, Core and launcher all use it; the app logs it at start-up
and shows it in the Settings footer). The script writes to `artifacts\` (gitignored):

- `OttoStart-<version>-win-x64.zip`: self-contained (`dotnet publish -r win-x64 --self-contained true`, no trimming, no
  single-file: WPF doesn't support trimming; a plain folder keeps the tray icon and icons safe). About 80 MB. Needs nothing installed.
- `OttoStart-<version>-win-x64-runtime.zip`: framework-dependent. About 7 MB. Needs the .NET 10 Desktop Runtime; its
  installer checks and offers the download page.
- `SHA256SUMS.txt`

To verify a download, run `Get-FileHash -LiteralPath '.\OttoStart-<version>-win-x64.zip' -Algorithm SHA256` in PowerShell.
Use the actual name of the zip you downloaded and compare the `Hash` to the value beside that filename in `SHA256SUMS.txt`.

Each zip holds a folder `OttoStart-<version>` with `app\` (published app + the Native AOT launcher), `Install.cmd`,
`Uninstall.cmd`, `Install.ps1`, `Uninstall.ps1`, `common.ps1`, `version.txt`, `variant.txt` and `README.txt` (for
non-technical users). Sources: `install\package\` and `common.ps1`. `Install.ps1` refuses an elevated shell, unblocks the
files, copies into `%LOCALAPPDATA%\Programs\OttoStart` (marker rules as above; installing the other variant over an
existing install replaces the files), registers start at login on first install, adds the Settings > Apps entry
(`HKCU\...\Uninstall\OttoStart`) and a Start menu shortcut (`%APPDATA%\...\Start Menu\Programs\Otto Start.lnk`, to the
launcher), starts Otto Start and opens Explorer on the launcher. `Uninstall.ps1` (also copied into
the install folder, and run from Settings > Apps) stops Otto Start and deletes the folder, then removes the Run value,
the Apps entry and the shortcut that belong to this install. When run from inside the install folder, it first copies itself to `%TEMP%`. Settings in
`%LOCALAPPDATA%\OttoStart` are kept.

Test switches (both scripts): `-InstallDir <dir>`, `-UninstallKeyName <name>` (use a test name, never the real
`OttoStart`); `Install.ps1` also `-NoStartup -NoExplorer -NoStart`. To start a test copy without signalling the real
instance, set `OTTOSTART_INSTANCE_SUFFIX` and `OTTOSTART_DATA_DIR` first.
