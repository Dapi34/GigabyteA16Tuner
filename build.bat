@echo off
rem Builds FanSwitch.exe with the Roslyn compiler from the latest installed .NET SDK.
set SDKVER=
for /f "tokens=1" %%v in ('dotnet --list-sdks') do set SDKVER=%%v
if not defined SDKVER (
  echo .NET SDK was not found. Install the .NET SDK and try again.
  pause
  exit /b 1
)
set CSC=%ProgramFiles%\dotnet\sdk\%SDKVER%\Roslyn\bincore\csc.dll
set REF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%CSC%" (
  echo Roslyn compiler was not found: %CSC%
  pause
  exit /b 1
)
dotnet "%CSC%" /noconfig /nostdlib /langversion:6 /target:winexe /out:GigabyteA16Tuner.exe /win32icon:app.ico /resource:app.ico,app.ico /resource:ico.png,ico.png /resource:github-light.png,github-light.png /resource:gb-wmiacpi-get.mof,gb-wmiacpi-get.mof /resource:gb-wmiacpi-set.mof,gb-wmiacpi-set.mof /reference:"%REF%\mscorlib.dll","%REF%\System.dll","%REF%\System.Core.dll","%REF%\System.Management.dll","%REF%\System.Drawing.dll","%REF%\System.Windows.Forms.dll" FanSwitch.cs AssemblyInfo.cs
if errorlevel 1 (echo Build failed.) else (echo Done: GigabyteA16Tuner.exe)
pause
