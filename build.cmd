@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 2
if not exist build mkdir build
"%CSC%" /nologo /optimize+ /warnaserror+ /out:build\MakeIcon.exe tools\MakeIcon.cs src\WheelLogo.cs || exit /b 1
build\MakeIcon.exe || exit /b 1
"%CSC%" /nologo /optimize+ /warnaserror+ /target:winexe /platform:anycpu /codepage:65001 /win32manifest:src\app.manifest /win32icon:build\Wheel.ico /out:build\WindowWheel.exe src\*.cs || exit /b 1
if /i "%~1"=="--stage" exit /b 0
copy /y build\WindowWheel.exe WindowWheel.exe >nul || exit /b 1
echo Built %CD%\WindowWheel.exe
