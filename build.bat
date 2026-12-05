@echo off
setlocal
rem Builds a portable single-file executable with the latest installed .NET SDK.
set SDKVER=
for /f "tokens=1" %%v in ('dotnet --list-sdks') do set SDKVER=%%v
if not defined SDKVER (
  echo .NET SDK was not found. Install the .NET SDK and try again.
  exit /b 1
)
set CSC=%ProgramFiles%\dotnet\sdk\%SDKVER%\Roslyn\bincore\csc.dll
set REF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%CSC%" (
  echo Roslyn compiler was not found: %CSC%
  exit /b 1
)
for %%f in (app.ico ico.png github-light.png cpu-tower.png gpu.png gb-wmiacpi-get.mof gb-wmiacpi-set.mof FanSwitch.cs AssemblyInfo.cs) do (
  if not exist "%%f" (
    echo Required build file is missing: %%f
    exit /b 1
  )
)
if not exist "portable" mkdir "portable"
dotnet "%CSC%" /noconfig /nostdlib /langversion:6 /target:winexe /out:portable\GigabyteA16Tuner.exe /win32icon:app.ico /resource:app.ico,app.ico /resource:ico.png,ico.png /resource:github-light.png,github-light.png /resource:cpu-tower.png,cpu-tower.png /resource:gpu.png,gpu.png /resource:gb-wmiacpi-get.mof,gb-wmiacpi-get.mof /resource:gb-wmiacpi-set.mof,gb-wmiacpi-set.mof /reference:"%REF%\mscorlib.dll","%REF%\System.dll","%REF%\System.Core.dll","%REF%\System.Management.dll","%REF%\System.Drawing.dll","%REF%\System.Windows.Forms.dll" FanSwitch.cs AssemblyInfo.cs
if errorlevel 1 exit /b 1
copy /Y "portable\GigabyteA16Tuner.exe" "GigabyteA16Tuner.exe" >nul
if errorlevel 1 exit /b 1
echo Done: portable\GigabyteA16Tuner.exe (root copy updated)
exit /b 0
