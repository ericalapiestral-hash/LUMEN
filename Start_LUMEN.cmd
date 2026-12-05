@echo off
setlocal
cd /d "%~dp0"
if not exist LUMEN.exe call Build_LUMEN.cmd
if errorlevel 1 (
 echo Build failed. Close running LUMEN and check .NET Framework 4.8.
 pause
 exit /b 1
)
if not exist LUMEN.exe exit /b 1
start "" "%~dp0LUMEN.exe"
