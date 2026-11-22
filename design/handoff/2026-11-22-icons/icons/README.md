# Otto Start icons ("The strip")

| File | Use | Sizes |
|---|---|---|
| `OttoStart.ico` | App icon: exe, Start menu shortcut, taskbar, settings window | 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 |
| `OttoStart-tray-light.ico` | Tray icon on a **dark** taskbar (white glyph) | 16, 20, 24, 32 |
| `OttoStart-tray-dark.ico` | Tray icon on a **light** taskbar (dark glyph) | 16, 20, 24, 32 |

16–24 px of the app icon use a simplified drawing (`svg/app-small.svg`); 32 px and up use `svg/app.svg`.
Each size is drawn at its own size, not downscaled. `png/` has every size as a separate PNG; `svg/` has the sources.

## Wiring it up (WPF, .NET 8)
- **Exe / shortcut / taskbar:** `<ApplicationIcon>Assets\OttoStart.ico</ApplicationIcon>` in the .csproj.
  Add the .ico files as `Resource` (or `Content`, copy if newer).
- **Settings window:** `Icon="pack://application:,,,/Assets/OttoStart.ico"`. The menu window has no icon (no taskbar button).
- **Tray (`NotifyIcon`):** choose the tray file from the taskbar theme:
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\SystemUsesLightTheme`
  (1 = light taskbar → `OttoStart-tray-dark.ico`; 0 or missing → `OttoStart-tray-light.ico`).
  Re-check and swap on `WM_SETTINGCHANGE` with `lParam` = `"ImmersiveColorSet"`.
- **Tray size per DPI:** load at the system small-icon size so Windows picks the matching frame
  (16 @ 100 %, 20 @ 125 %, 24 @ 150 %, 32 @ 200 %), e.g.
  `new System.Drawing.Icon(path, SystemInformation.SmallIconSize)` or `LoadIconWithScaleDown`
  with `GetSystemMetricsForDpi(SM_CXSMICON, dpi)`. Reload when the DPI changes.
- **High contrast:** use `OttoStart-tray-light.ico` on dark high-contrast themes and `-dark` on light ones (same registry/system check).
