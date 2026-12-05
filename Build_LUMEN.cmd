@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /out:"%~dp0LUMEN.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Web.Extensions.dll "%~dp0Lumen.cs" "%~dp0Updater.cs" "%~dp0SelfTest.cs" "%~dp0Performance.cs"
exit /b %errorlevel%
