@echo off
setlocal
cd /d "%~dp0" || exit /b 1

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%~dp0out"
set "UPDATER_OUT=%OUT%\Updater"

if not exist "%CSC%" (
    echo ERROR: .NET Framework 4.x x64 compiler was not found:
    echo "%CSC%"
    exit /b 1
)

if not exist "%OUT%" mkdir "%OUT%" || exit /b 1
if not exist "%UPDATER_OUT%" mkdir "%UPDATER_OUT%" || exit /b 1

rem Build the helper beside GoldDesignLauncher.exe so the installed layout is preserved.
"%CSC%" /nologo /platform:x64 /target:winexe /r:System.Web.Extensions.dll /out:"%UPDATER_OUT%\UpdateHelper.exe" src\UpdateHelper\*.cs || exit /b 1

rem Build the Windows 7 compatibility probe and tests as build-only tools.
"%CSC%" /nologo /platform:x64 /out:"%OUT%\Win7Probe.exe" tools\Win7Probe.cs || exit /b 1
"%CSC%" /nologo /platform:x64 /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /out:"%OUT%\Tests.exe" src\Core\*.cs tests\*.cs src\UpdateHelper\Swap.cs || exit /b 1

rem Settings belong inside GoldDesign\Updater, next to the updater executables.
copy /y src\Updater\updater.settings.json "%UPDATER_OUT%\updater.settings.json" >nul || exit /b 1

"%OUT%\Tests.exe" || exit /b 1

"%CSC%" /nologo /platform:x64 /win32manifest:src\Updater\app.manifest /r:System.Web.Extensions.dll /target:winexe /lib:%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /resource:src\Updater\MainWindow.xaml,ui.xaml /resource:src\Updater\GoldDesignLogo.png,GoldDesignLogo.png /r:System.IO.Compression.dll /out:"%UPDATER_OUT%\GoldDesignLauncher.exe" src\Core\*.cs src\Updater\*.cs || exit /b 1

if not exist "%UPDATER_OUT%\GoldDesignLauncher.exe" exit /b 1
if not exist "%UPDATER_OUT%\UpdateHelper.exe" exit /b 1
if not exist "%UPDATER_OUT%\updater.settings.json" exit /b 1

echo.
echo Build completed.
echo Updater package: "%UPDATER_OUT%"
echo Copy the complete Updater folder into the GoldDesign installation root.
echo The GoldDesign root must retain GoldDesign.exe and WebView2Runtime beside this folder.
exit /b 0
