@echo off
setlocal
cd /d "%~dp0"
if not defined MAKENSIS set "MAKENSIS=makensis.exe"
if exist "build\nsis-3.13\Bin\makensis.exe" if "%MAKENSIS%"=="makensis.exe" set "MAKENSIS=%CD%\build\nsis-3.13\Bin\makensis.exe"
if not exist dist mkdir dist
call build.cmd --stage || exit /b 1
set "PAYLOAD=%CD%\build\WindowWheel.exe"
if /i "%~1"=="--portable" set "PAYLOAD=%CD%\WindowWheel.exe"
if not exist "%PAYLOAD%" exit /b 2
"%MAKENSIS%" /V3 /WX /INPUTCHARSET UTF8 "/DPAYLOAD=%PAYLOAD%" installer\WindowWheel.nsi || exit /b 1
echo Built %CD%\dist\WindowWheel-Setup.exe
