@echo off
setlocal
cd /d "%~dp0.."
call build.cmd || exit /b 1
"%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /optimize+ /warnaserror+ /codepage:65001 /win32manifest:src\app.manifest /r:build\WindowWheel.exe /out:build\Checks.exe tests\Checks.cs || exit /b 1
build\Checks.exe %*
exit /b %errorlevel%
