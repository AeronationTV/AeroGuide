@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo Windows .NET Framework compiler not found.
 pause
 exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /out:AeroGuide.Core.exe src\AeroGuide.cs
if errorlevel 1 (
 echo Build failed. Please preserve the compiler messages.
 pause
 exit /b 1
)
echo AeroGuide.Core.exe built successfully.
pause
