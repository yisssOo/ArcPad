@echo off
setlocal
cd /d "%~dp0"
if not defined VCToolsInstallDir call "%ProgramFiles%\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
cl /nologo /O2 /MT /utf-8 /W4 Check.cpp /Fe:ArcPadCheck.exe /link /SUBSYSTEM:WINDOWS
if errorlevel 1 exit /b 1
ArcPadCheck.exe --check
exit /b %ERRORLEVEL%
