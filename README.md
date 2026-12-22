<p align="center">
  <img src="assets/resflip.svg" width="88" alt="Resflip">
</p>
<h1 align="center">Resflip</h1>
<p align="center"><strong>Switch display settings when a game starts. Get your desktop back when it closes</strong></p>
<p align="center">
  <a href="https://github.com/hmakow99/resflip/releases/latest/download/Resflip.exe"><strong>Download Resflip.exe</strong></a> ·
  <a href="https://github.com/hmakow99/resflip/releases">Release notes</a> ·
  <a href="docs/README.ru.md">Русский</a>
</p>
<p align="center">Windows 10 / 11 x64 &nbsp; · &nbsp; .NET Framework 4.8 &nbsp; · &nbsp; Portable &nbsp; · &nbsp; <a href="LICENSE">MIT</a></p>

![Resflip profile editor showing two displays and a CS2 profile](docs/resflip.png)

## One profile per app

Keep both displays on for work. When `cs2.exe` starts, Resflip can turn off the secondary display and switch the ultrawide from **3440 × 1440** to **1920 × 1080**. When the last game process exits, Resflip restores the original layout

| Display | Desktop | While CS2 runs |
| --- | --- | --- |
| 1 · Full HD | 1920 × 1080 | Off |
| 2 · Ultrawide | 3440 × 1440 | 1920 × 1080 |

## Quick start

1. Download [Resflip.exe](https://github.com/hmakow99/resflip/releases/latest/download/Resflip.exe) and save it somewhere permanent. No installer is needed. The executable is unsigned. Each release includes a SHA-256 checksum
2. Open **New profile**, give it a name and choose the executable using **Browse**. Matching uses the file name, so apps with the same executable name share a profile
3. For each active display, choose **No change**, **Turn off** or a resolution offered by Windows. At least one display must stay on
4. Select **Test · 15 s**. The screens may briefly go dark. Wait for the original settings to return, then **Save profile**
5. Keep **Auto switching** on. Enable **Start with Windows** to launch in the system tray at sign-in

The language selector is at the bottom left. The default language is Russian. English, Spanish, French, Simplified Chinese and Brazilian Portuguese are also available

## Everyday use

- **Pause one profile** with the switch beside its name. The switch at the bottom pauses all profiles
- **Close the window** to keep Resflip running in the tray. Double-click the icon to reopen it. Choose **Exit** to restore your displays and quit
- **Multiple apps running?** Resflip checks once per second. The first matching enabled profile in the list takes priority
- **Changed hardware?** Select **Refresh** to rescan active displays. Use a single display or an extended desktop. Mirrored displays and enabling already disconnected screens are unsupported. Windows picks the refresh rate. Exclusive fullscreen games may override the resolution

<details>
<summary><strong>Recovery and local settings</strong></summary>

Choose **Restore displays and pause** from the tray to stop automatic changes. If Resflip closed unexpectedly, start it again to retry recovery

Resflip stores profiles in `%LOCALAPPDATA%\Resflip\profiles.xml` and saves the previous layout in `restore.xml` before switching. If hardware changes prevent recovery, check your layout in Windows Display Settings before choosing **Keep current display settings** in the tray. This discards the recovery snapshot

</details>

## Build and test

Run from the repository root in Windows PowerShell with .NET Framework 4.8 installed. The build uses the Windows C# compiler and WPF. No package restore is required

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
& .\bin\Resflip.exe --self-test --render | Out-Null
$LASTEXITCODE
```

The output is `bin\Resflip.exe`. Exit code `0` means the checks passed. Tests use simulated monitors and leave Windows display settings unchanged. Add `--ui-test` in an interactive Windows session to exercise animations

## Feedback

[Report a bug](https://github.com/hmakow99/resflip/issues/new) with your Windows version, monitor layout and the steps to reproduce it. Please remove device identifiers and personal paths before posting

Created by [Vyacheslav Hmakow](https://github.com/hmakow99)
