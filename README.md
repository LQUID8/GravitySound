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

<img width="498" height="838" alt="image" src="https://github.com/user-attachments/assets/2e8dc665-5103-4591-aec6-e8dc97badfcc" />
<img width="458" height="271" alt="image" src="https://github.com/user-attachments/assets/ebbee130-5bcd-4a81-ac70-0b3253bec688" />

