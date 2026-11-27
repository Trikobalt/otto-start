Otto Start {{VERSION}}
======================

Otto Start is a replacement for the Windows Start menu: no ads, no web results, no
"recommended" feed. It searches only your Start Menu shortcuts. It runs in the
background (icon in the notification area) and opens from a taskbar button.

Windows 10 or 11, 64-bit.
{{REQUIREMENTS}}

CHECK THE DOWNLOAD
------------------
In PowerShell, run Get-FileHash -LiteralPath '.\OttoStart-{{VERSION}}-win-x64.zip' -Algorithm SHA256
using the actual name of your downloaded zip. Compare the Hash to the value next to
that filename in the SHA256SUMS.txt download.

HOW TO INSTALL
--------------
1. Extract this whole zip somewhere (right-click it > Extract All...).
   Do not run anything from inside the zip window.
2. Double-click Install.cmd.
   - Windows may show a blue "Windows protected your PC" (SmartScreen) box because
     this program is new and not signed. Click "More info", then "Run anyway".
   - Do not run it as administrator.
3. When it finishes, a File Explorer window opens with OttoStartLauncher.exe
   selected. Right-click it > "Pin to taskbar" (on Windows 11 choose "Show more
   options" first if you do not see it). Pin OttoStartLauncher.exe, not OttoStart.exe.
4. Click the pinned icon to open the menu; click it again or press Esc to close it.
   No taskbar pin? "Otto Start" is also in the Windows Start menu's app list.

Otto Start starts by itself when you sign in after a new install. To quit it, right-click its icon in the
notification area (maybe under the ^ arrow) > Exit. Settings are in the same menu.

Installing again (a newer version, or the other download variant) upgrades in place and
keeps your settings and start-at-sign-in choice.
Upgrade and uninstall remove all program-folder contents. Keep your own files elsewhere.

WHERE THINGS ARE
----------------
Program:            %LOCALAPPDATA%\Programs\OttoStart
Settings and log:   %LOCALAPPDATA%\OttoStart   (kept when you uninstall)

HOW TO UNINSTALL
----------------
Either Settings > Apps > Installed apps > Otto Start > Uninstall,
or double-click Uninstall.cmd in this folder.
Then unpin OttoStartLauncher.exe from the taskbar (right-click it > Unpin from taskbar).
To remove your settings too, delete the folder %LOCALAPPDATA%\OttoStart.
