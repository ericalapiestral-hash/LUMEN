@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
set "NATIVE="
if exist "%~dp0LumenNative.exe" set NATIVE=/resource:"%~dp0LumenNative.exe",Lumen.NativeDriver.exe
"%CSC%" %NATIVE% /nologo /target:winexe /optimize+ /codepage:65001 /out:"%~dp0LUMEN.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Web.Extensions.dll "%~dp0Lumen.cs" "%~dp0Updater.cs" "%~dp0SelfTest.cs" "%~dp0Performance.cs" "%~dp0DriverPanel.cs" "%~dp0SystemSuite.cs" "%~dp0WorkspaceUi.cs"
exit /b %errorlevel%
