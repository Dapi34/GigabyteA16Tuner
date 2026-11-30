@echo off
rem Builds FanSwitch.exe with the .NET Framework compiler that ships with Windows.
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /target:winexe /win32icon:app.ico /resource:app.ico,app.ico /resource:ico.png,ico.png /resource:github-light.png,github-light.png /r:System.Management.dll,System.Drawing.dll,System.Windows.Forms.dll FanSwitch.cs
if errorlevel 1 (echo Build failed.) else (echo Done: FanSwitch.exe)
pause
