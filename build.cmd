@echo off
setlocal
cd /d "%~dp0"
set "NET=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%NET%\csc.exe" /nologo /target:winexe /win32icon:ArcPad.ico /resource:THIRD-PARTY.txt,THIRD-PARTY.txt /platform:x64 /optimize+ /out:ArcPad.exe /r:"%NET%\WPF\PresentationCore.dll" /r:"%NET%\WPF\PresentationFramework.dll" /r:"%NET%\WPF\WindowsBase.dll" /r:"%NET%\System.Xaml.dll" /resource:ViGEmClient.dll,ViGEmClient.dll /resource:Window.xaml,Window.xaml /resource:ViGEmBus-LICENSE.txt,ViGEmBus-LICENSE.txt /resource:ViGEmBus_1.22.0_x64_x86_arm64.exe,ViGEmBus_1.22.0_x64_x86_arm64.exe Core.cs Output.cs Drawing.cs App.cs Health.cs
if errorlevel 1 exit /b 1
if /I "%~1"=="test" (
 "%NET%\csc.exe" /nologo /platform:x64 /out:Tests.exe /resource:ViGEmClient.dll,ViGEmClient.dll Core.cs Output.cs Tests.cs
 if errorlevel 1 exit /b 1
 Tests.exe
 if errorlevel 1 exit /b 1
)
