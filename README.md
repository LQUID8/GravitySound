# Gravity Sound

**Developed by LQUID8**  
Lightweight Windows 10 & Windows 11 per-application volume mixer and drag-and-drop audio output router.

## Features
- **Instant Drag-and-Drop Audio Routing**: Grab any app (by its grip handle, icon, or name) and drop it directly onto another output device card or onto any device pill in the top **Quick Output Drop Bar** to switch its audio output immediately.
- **Per-App & Per-Device Volume + Live Peak Meters**: Smooth custom volume sliders with mute toggles, live peak level meters, and optional logarithmic volume scaling.
- **Ultra-Lightweight Background Operation**: Runs quietly in the Windows system tray with a crisp dynamic speaker icon that adapts to volume level, mute state, and light/dark Windows taskbar themes.
- **Start with Windows**: Automatically launches minimized to the taskbar when Windows starts (configurable in Settings).
- **About & Branding**: Stamped with the **LQUID8** developer logo and application icon.

## Installation (Windows 10 & Windows 11)
1. Double-click **`GravitySoundSetup.exe`** to install Gravity Sound to `%LocalAppData%\LQUID8\GravitySound`, create Start Menu / Desktop shortcuts, and optionally enable Windows startup.
2. Or run **`GravitySound.exe`** directly as a portable executable.
3. To uninstall cleanly, use **Windows Settings → Apps → Installed apps → Gravity Sound → Uninstall**.

## Building from Source
On Windows (no SDK download required — uses built-in .NET Framework 4.x `csc.exe`):
```bat
build.bat
```
Or with the .NET SDK:
```bash
dotnet build GravitySound.csproj -c Release
dotnet build GravitySoundSetup.csproj -c Release
```

<<<<<<< HEAD
=======

<img width="506" height="811" alt="image" src="https://github.com/user-attachments/assets/f6dc1942-2ecc-4bda-b1b2-e8b3ffab2895" />
<img width="540" height="236" alt="image" src="https://github.com/user-attachments/assets/52f71954-9ab6-403b-8b12-5e9ef18868e3" />


>>>>>>> 778efaaf8ba719a87aa7dd2d9e57a0dd3483ec57
