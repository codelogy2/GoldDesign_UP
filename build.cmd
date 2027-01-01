@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist out mkdir out
"%CSC%" /nologo /platform:x64 /target:winexe /r:System.Web.Extensions.dll /out:out\UpdateHelper.exe src\UpdateHelper\*.cs || exit /b 1
"%CSC%" /nologo /platform:x64 /out:out\Win7Probe.exe tools\Win7Probe.cs || exit /b 1
"%CSC%" /nologo /platform:x64 /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /out:out\Tests.exe src\Core\*.cs tests\*.cs src\UpdateHelper\Swap.cs || exit /b 1
copy /y src\Updater\updater.settings.json out >nul
out\Tests.exe || exit /b 1
"%CSC%" /nologo /platform:x64 /win32manifest:src\Updater\app.manifest /r:System.Web.Extensions.dll /target:winexe /lib:%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /resource:src\Updater\MainWindow.xaml,ui.xaml /resource:src\Updater\GoldDesignLogo.png,GoldDesignLogo.png /r:System.IO.Compression.dll /out:out\Updater.exe src\Core\*.cs src\Updater\*.cs || exit /b 1
