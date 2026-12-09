@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe

echo Building GravitySound.exe...
"%CSC%" /nologo /target:winexe /out:GravitySound.exe /win32icon:assets\app.ico /win32manifest:app.manifest /resource:assets\lquid8_logo.png,lquid8_logo.png /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll AssemblyInfo.cs NativeAudioInterop.cs AudioEngine.cs AppSettings.cs GravityTheme.cs DragOverlayForm.cs FlyoutForm.cs MediaPopupForm.cs SettingsAndAboutForm.cs TrayApplicationContext.cs Program.cs
if errorlevel 1 exit /b 1

echo Building GravitySoundSetup.exe...
"%CSC%" /nologo /target:winexe /out:GravitySoundSetup.exe /win32icon:assets\app.ico /win32manifest:app.manifest /resource:GravitySound.exe,GravitySound.exe /resource:assets\lquid8_logo.png,lquid8_logo.png /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll SetupProgram.cs
if errorlevel 1 exit /b 1

echo Built GravitySound.exe and GravitySoundSetup.exe successfully!
