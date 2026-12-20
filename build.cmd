@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo .NET Framework compiler not found.
  exit /b 1
)
if not exist bin mkdir bin
set "ART="
if exist assets\Sit.png if exist assets\Sleep.png set "ART=/resource:assets\Sit.png,Sit.png /resource:assets\Sleep.png,Sleep.png"
if exist assets\App.ico set "ART=%ART% /win32icon:assets\App.ico"
"%CSC%" /nologo /optimize+ /target:winexe /platform:anycpu /codepage:65001 ^
 /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
 %ART% ^
 /out:bin\PocketDeskPet.exe src\*.cs
exit /b %errorlevel%
