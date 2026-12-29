@echo off
setlocal
cd /d "%~dp0"
echo Run the documented build script on Windows using PowerShell 7:
echo   pwsh -File src\Build-Release.ps1
echo The build verifies the official NuGet package before compilation.
echo The finished executable and all dependencies are in build\release-VERSION.
echo This command does not change your PowerShell execution policy.
